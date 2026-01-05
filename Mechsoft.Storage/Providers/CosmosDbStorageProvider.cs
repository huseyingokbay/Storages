using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Models;
using Microsoft.Azure.Cosmos;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// Azure Cosmos DB için storage provider implementasyonu.
    /// Microsoft.Azure.Cosmos kütüphanesini kullanır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class CosmosDbStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private CosmosClient _client;
        private Database _database;
        private bool _isConnected;

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "CosmosDB";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _isConnected;

        /// <summary>
        /// Veritabanı adı
        /// </summary>
        public string DatabaseName { get; private set; }

        /// <summary>
        /// Partition key property adı
        /// </summary>
        public string PartitionKeyPath { get; set; } = "/id";

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">Cosmos DB bağlantı string'i (örn: "AccountEndpoint=https://xxx.documents.azure.com:443/;AccountKey=xxx;Database=mydb")</param>
        public CosmosDbStorageProvider(string connectionString) : base(connectionString)
        {
            // Connection string'den database adını çıkar
            var parts = connectionString.Split(';');
            foreach (var part in parts)
            {
                if (part.Trim().StartsWith("Database=", StringComparison.OrdinalIgnoreCase))
                {
                    DatabaseName = part.Split('=')[1].Trim();
                    break;
                }
            }

            if (string.IsNullOrEmpty(DatabaseName))
                DatabaseName = "default";
        }

        /// <summary>
        /// Cosmos DB'ye bağlantı açar
        /// </summary>
        public override void Connect()
        {
            EnsureNotDisposed();

            if (IsConnected)
                return;

            var options = new CosmosClientOptions
            {
                SerializerOptions = new CosmosSerializationOptions
                {
                    PropertyNamingPolicy = CosmosPropertyNamingPolicy.CamelCase
                }
            };

            _client = new CosmosClient(ConnectionString, options);

            // Database'i oluştur veya al
            var response = _client.CreateDatabaseIfNotExistsAsync(DatabaseName).GetAwaiter().GetResult();
            _database = response.Database;

            _isConnected = true;
        }

        /// <summary>
        /// Veritabanı bağlantısını kapatır
        /// </summary>
        public override void Disconnect()
        {
            if (_client != null)
            {
                _client.Dispose();
                _client = null;
                _database = null;
            }
            _isConnected = false;
        }

        /// <summary>
        /// Container referansını döndürür
        /// </summary>
        private Container GetContainer(string containerName)
        {
            return _database.GetContainer(containerName);
        }

        /// <summary>
        /// Container'ın var olup olmadığını kontrol eder
        /// </summary>
        public override bool TableExists(string tableName)
        {
            EnsureConnected();

            try
            {
                var container = GetContainer(tableName);
                var response = container.ReadContainerAsync().GetAwaiter().GetResult();
                return response.StatusCode == HttpStatusCode.OK;
            }
            catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                return false;
            }
        }

        /// <summary>
        /// Container oluşturur
        /// </summary>
        public override void CreateTable(string tableName)
        {
            EnsureConnected();

            var containerProperties = new ContainerProperties(tableName, PartitionKeyPath);

            // Unique key'leri ekle
            var schema = EntitySchema;
            var uniqueColumns = schema.Columns.Where(c => c.IsUnique && !c.IsPrimaryKey).ToList();

            if (uniqueColumns.Any())
            {
                containerProperties.UniqueKeyPolicy = new UniqueKeyPolicy();
                foreach (var column in uniqueColumns)
                {
                    var uniqueKey = new UniqueKey();
                    uniqueKey.Paths.Add($"/{char.ToLower(column.ColumnName[0])}{column.ColumnName.Substring(1)}");
                    containerProperties.UniqueKeyPolicy.UniqueKeys.Add(uniqueKey);
                }
            }

            // Index policy
            containerProperties.IndexingPolicy = new IndexingPolicy
            {
                IndexingMode = IndexingMode.Consistent,
                Automatic = true
            };

            // Index'li kolonları ekle
            foreach (var column in schema.Columns.Where(c => c.IsIndexed))
            {
                var path = $"/{char.ToLower(column.ColumnName[0])}{column.ColumnName.Substring(1)}/?";
                containerProperties.IndexingPolicy.IncludedPaths.Add(new IncludedPath { Path = path });
            }

            _database.CreateContainerIfNotExistsAsync(containerProperties).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Cosmos DB'de container değişikliği sınırlı
        /// </summary>
        public override void AlterTable(string tableName)
        {
            // Cosmos DB'de container şeması çalışma zamanında değiştirilemez
            // Yeni container oluşturup veri taşıma gerekir
            if (!TableExists(tableName))
            {
                CreateTable(tableName);
            }
        }

        /// <summary>
        /// Yeni kayıt ekler
        /// </summary>
        public override object Insert(string tableName, T entity)
        {
            EnsureConnected();

            PrepareEntityForInsert(entity);

            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
            object pkValue = GetPrimaryKeyValue(entity);

            // Auto increment için yeni ID oluştur
            if (pkColumn != null && pkColumn.IsAutoIncrement)
            {
                var newId = GetNextId(tableName);

                if (pkColumn.ClrType == typeof(int))
                    SetPrimaryKeyValue(entity, (int)newId);
                else
                    SetPrimaryKeyValue(entity, newId);

                pkValue = newId;
            }

            // Guid primary key için yeni değer oluştur
            if (pkColumn != null && pkColumn.ClrType == typeof(Guid))
            {
                var guidValue = (Guid)pkValue;
                if (guidValue == Guid.Empty)
                {
                    pkValue = Guid.NewGuid();
                    SetPrimaryKeyValue(entity, pkValue);
                }
            }

            if (pkValue == null)
                throw new InvalidOperationException("Primary key değeri null.");

            var container = GetContainer(tableName);

            // Partition key değerini belirle (varsayılan olarak id kullan)
            var partitionKey = new PartitionKey(pkValue.ToString());

            container.CreateItemAsync(entity, partitionKey).GetAwaiter().GetResult();

            return pkValue;
        }

        /// <summary>
        /// Sonraki ID değerini alır (auto increment simülasyonu)
        /// </summary>
        private long GetNextId(string tableName)
        {
            var container = GetContainer(tableName);

            // Son ID'yi bul
            var query = new QueryDefinition("SELECT VALUE MAX(c.id) FROM c");
            var iterator = container.GetItemQueryIterator<long?>(query);

            long maxId = 0;
            while (iterator.HasMoreResults)
            {
                var response = iterator.ReadNextAsync().GetAwaiter().GetResult();
                foreach (var id in response)
                {
                    if (id.HasValue && id.Value > maxId)
                    {
                        maxId = id.Value;
                    }
                }
            }

            return maxId + 1;
        }

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        public override void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            var container = GetContainer(tableName);
            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
            var tasks = new List<Task>();

            foreach (var entity in entities)
            {
                PrepareEntityForInsert(entity);

                object pkValue = GetPrimaryKeyValue(entity);

                if (pkColumn != null && pkColumn.IsAutoIncrement)
                {
                    var newId = GetNextId(tableName);

                    if (pkColumn.ClrType == typeof(int))
                        SetPrimaryKeyValue(entity, (int)newId);
                    else
                        SetPrimaryKeyValue(entity, newId);

                    pkValue = newId;
                }
                else if (pkColumn != null && pkColumn.ClrType == typeof(Guid))
                {
                    var guidValue = (Guid)pkValue;
                    if (guidValue == Guid.Empty)
                    {
                        pkValue = Guid.NewGuid();
                        SetPrimaryKeyValue(entity, pkValue);
                    }
                }

                var partitionKey = new PartitionKey(pkValue.ToString());
                tasks.Add(container.CreateItemAsync(entity, partitionKey));
            }

            Task.WhenAll(tasks).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Mevcut kaydı günceller
        /// </summary>
        public override bool Update(string tableName, T entity)
        {
            EnsureConnected();

            PrepareEntityForUpdate(entity);

            var pkValue = GetPrimaryKeyValue(entity);
            if (pkValue == null)
                throw new InvalidOperationException("Primary key değeri null.");

            var container = GetContainer(tableName);
            var partitionKey = new PartitionKey(pkValue.ToString());

            try
            {
                container.ReplaceItemAsync(entity, pkValue.ToString(), partitionKey).GetAwaiter().GetResult();
                return true;
            }
            catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                return false;
            }
        }

        /// <summary>
        /// Kaydı siler
        /// </summary>
        public override bool Delete(string tableName, object id)
        {
            EnsureConnected();

            var container = GetContainer(tableName);
            var partitionKey = new PartitionKey(id.ToString());

            try
            {
                container.DeleteItemAsync<T>(id.ToString(), partitionKey).GetAwaiter().GetResult();
                return true;
            }
            catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                return false;
            }
        }

        /// <summary>
        /// Koşula göre kayıtları siler
        /// </summary>
        public override int DeleteWhere(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var itemsToDelete = Find(tableName, predicate).ToList();
            int count = 0;

            foreach (var item in itemsToDelete)
            {
                var pkValue = GetPrimaryKeyValue(item);
                if (pkValue != null && Delete(tableName, pkValue))
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// ID'ye göre tek kayıt getirir
        /// </summary>
        public override T GetById(string tableName, object id)
        {
            EnsureConnected();

            var container = GetContainer(tableName);
            var partitionKey = new PartitionKey(id.ToString());

            try
            {
                var response = container.ReadItemAsync<T>(id.ToString(), partitionKey).GetAwaiter().GetResult();
                return response.Resource;
            }
            catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        public override IEnumerable<T> GetAll(string tableName)
        {
            EnsureConnected();

            var container = GetContainer(tableName);
            var query = new QueryDefinition("SELECT * FROM c");
            var results = new List<T>();

            var iterator = container.GetItemQueryIterator<T>(query);

            while (iterator.HasMoreResults)
            {
                var response = iterator.ReadNextAsync().GetAwaiter().GetResult();
                results.AddRange(response);
            }

            return results;
        }

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        public override IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var container = GetContainer(tableName);

            // LINQ kullanarak sorgu oluştur
            var queryable = container.GetItemLinqQueryable<T>(true);
            var results = queryable.Where(predicate).ToList();

            return results;
        }

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName)
        {
            EnsureConnected();

            var container = GetContainer(tableName);
            var query = new QueryDefinition("SELECT VALUE COUNT(1) FROM c");

            var iterator = container.GetItemQueryIterator<long>(query);
            long count = 0;

            while (iterator.HasMoreResults)
            {
                var response = iterator.ReadNextAsync().GetAwaiter().GetResult();
                count += response.FirstOrDefault();
            }

            return count;
        }

        /// <summary>
        /// Koşula göre kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var items = Find(tableName, predicate);
            return items.Count();
        }

        /// <summary>
        /// SQL sorgusu çalıştırır
        /// </summary>
        public override IEnumerable<T> ExecuteQuery(string query, object parameters = null)
        {
            EnsureConnected();

            var containerName = EntitySchema.TableName;
            var container = GetContainer(containerName);

            var queryDefinition = new QueryDefinition(query);

            // Parametreleri ekle
            if (parameters != null)
            {
                var props = parameters.GetType().GetProperties();
                foreach (var prop in props)
                {
                    var value = prop.GetValue(parameters);
                    queryDefinition = queryDefinition.WithParameter($"@{prop.Name}", value);
                }
            }

            var results = new List<T>();
            var iterator = container.GetItemQueryIterator<T>(queryDefinition);

            while (iterator.HasMoreResults)
            {
                var response = iterator.ReadNextAsync().GetAwaiter().GetResult();
                results.AddRange(response);
            }

            return results;
        }

        /// <summary>
        /// Ham komut çalıştırır (Cosmos DB için desteklenmiyor)
        /// </summary>
        public override int ExecuteNonQuery(string command, object parameters = null)
        {
            throw new NotSupportedException("Cosmos DB ham komut çalıştırmayı desteklemiyor. CRUD metodlarını kullanın.");
        }

        #region Cosmos DB Specific Methods

        /// <summary>
        /// Stored procedure çalıştırır
        /// </summary>
        /// <param name="containerName">Container adı</param>
        /// <param name="procedureId">Stored procedure ID</param>
        /// <param name="partitionKey">Partition key</param>
        /// <param name="parameters">Parametreler</param>
        /// <returns>Stored procedure sonucu</returns>
        public object ExecuteStoredProcedure(string containerName, string procedureId, string partitionKey, params dynamic[] parameters)
        {
            EnsureConnected();

            var container = GetContainer(containerName);
            var pk = new PartitionKey(partitionKey);

            var response = container.Scripts.ExecuteStoredProcedureAsync<object>(procedureId, pk, parameters).GetAwaiter().GetResult();
            return response.Resource;
        }

        /// <summary>
        /// Container'ın throughput değerini ayarlar
        /// </summary>
        /// <param name="containerName">Container adı</param>
        /// <param name="throughput">RU/s değeri</param>
        public void SetContainerThroughput(string containerName, int throughput)
        {
            EnsureConnected();

            var container = GetContainer(containerName);
            container.ReplaceThroughputAsync(throughput).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Container'ı siler
        /// </summary>
        /// <param name="containerName">Container adı</param>
        public void DropContainer(string containerName)
        {
            EnsureConnected();

            var container = GetContainer(containerName);
            container.DeleteContainerAsync().GetAwaiter().GetResult();
        }

        #endregion

        /// <summary>
        /// Kaynakları serbest bırakır
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Disconnect();
            }
            base.Dispose(disposing);
        }
    }
}
