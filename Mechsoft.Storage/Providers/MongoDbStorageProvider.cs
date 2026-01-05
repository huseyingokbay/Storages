using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// MongoDB veritabanı için storage provider implementasyonu.
    /// MongoDB.Driver kütüphanesini kullanır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class MongoDbStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private MongoClient _client;
        private IMongoDatabase _database;
        private bool _isConnected;
        private static bool _conventionsRegistered;
        private static readonly object _lockObject = new object();

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "MongoDB";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _isConnected;

        /// <summary>
        /// Veritabanı adı
        /// </summary>
        public string DatabaseName { get; private set; }

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">MongoDB bağlantı string'i (örn: "mongodb://localhost:27017/mydb")</param>
        public MongoDbStorageProvider(string connectionString) : base(connectionString)
        {
            // Connection string'den database adını çıkar
            var mongoUrl = new MongoUrl(connectionString);
            DatabaseName = mongoUrl.DatabaseName ?? "default";

            RegisterConventions();
        }

        /// <summary>
        /// MongoDB konvansiyonlarını kaydet
        /// </summary>
        private void RegisterConventions()
        {
            lock (_lockObject)
            {
                if (!_conventionsRegistered)
                {
                    var conventionPack = new ConventionPack
                    {
                        new IgnoreExtraElementsConvention(true),
                        new CamelCaseElementNameConvention()
                    };

                    ConventionRegistry.Register("MechsoftStorageConventions", conventionPack, t => true);

                    // Guid serializer
                    BsonSerializer.RegisterSerializer(new GuidSerializer(GuidRepresentation.Standard));

                    _conventionsRegistered = true;
                }
            }
        }

        /// <summary>
        /// Veritabanına bağlantı açar
        /// </summary>
        public override void Connect()
        {
            EnsureNotDisposed();

            if (IsConnected)
                return;

            _client = new MongoClient(ConnectionString);
            _database = _client.GetDatabase(DatabaseName);
            _isConnected = true;
        }

        /// <summary>
        /// Veritabanı bağlantısını kapatır
        /// </summary>
        public override void Disconnect()
        {
            _client = null;
            _database = null;
            _isConnected = false;
        }

        /// <summary>
        /// Collection referansını döndürür
        /// </summary>
        private IMongoCollection<T> GetCollection(string collectionName)
        {
            return _database.GetCollection<T>(collectionName);
        }

        /// <summary>
        /// Tablonun (collection) var olup olmadığını kontrol eder
        /// </summary>
        public override bool TableExists(string tableName)
        {
            EnsureConnected();

            var filter = new BsonDocument("name", tableName);
            var collections = _database.ListCollectionNames(new ListCollectionNamesOptions { Filter = filter });
            return collections.Any();
        }

        /// <summary>
        /// Verilen class yapısına göre collection oluşturur
        /// MongoDB'de collection otomatik oluşturulur, bu metot index'leri oluşturur
        /// </summary>
        public override void CreateTable(string tableName)
        {
            EnsureConnected();

            var collection = GetCollection(tableName);
            var schema = EntitySchema;

            // Index'leri oluştur
            foreach (var column in schema.Columns.Where(c => c.IsIndexed || c.IsUnique))
            {
                var indexOptions = new CreateIndexOptions
                {
                    Unique = column.IsUnique,
                    Name = $"IX_{tableName}_{column.ColumnName}"
                };

                var indexKeys = Builders<T>.IndexKeys.Ascending(column.ColumnName);
                var indexModel = new CreateIndexModel<T>(indexKeys, indexOptions);

                try
                {
                    collection.Indexes.CreateOne(indexModel);
                }
                catch (MongoCommandException)
                {
                    // Index zaten varsa atla
                }
            }
        }

        /// <summary>
        /// MongoDB'de şema değişikliği gerekmez (schema-less)
        /// </summary>
        public override void AlterTable(string tableName)
        {
            // MongoDB schema-less olduğu için alter gerekli değil
            // Sadece yeni index'leri oluştur
            CreateTable(tableName);
        }

        /// <summary>
        /// Yeni kayıt ekler
        /// </summary>
        public override object Insert(string tableName, T entity)
        {
            EnsureConnected();

            PrepareEntityForInsert(entity);

            var collection = GetCollection(tableName);
            var pkValue = GetPrimaryKeyValue(entity);

            // Primary key yoksa veya 0 ise, MongoDB ObjectId oluştur
            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
            if (pkColumn != null && pkColumn.IsAutoIncrement)
            {
                // Auto increment için son ID'yi bul ve artır
                var maxId = GetMaxId(tableName, pkColumn.ColumnName);
                var newId = maxId + 1;
                SetPrimaryKeyValue(entity, newId);
                pkValue = newId;
            }

            collection.InsertOne(entity);
            return pkValue ?? GetPrimaryKeyValue(entity);
        }

        /// <summary>
        /// Koleksiyondaki maksimum ID değerini döndürür
        /// </summary>
        private long GetMaxId(string tableName, string idColumn)
        {
            var collection = GetCollection(tableName);
            var sort = Builders<T>.Sort.Descending(idColumn);
            var result = collection.Find(FilterDefinition<T>.Empty)
                                   .Sort(sort)
                                   .Limit(1)
                                   .FirstOrDefault();

            if (result == null)
                return 0;

            var prop = typeof(T).GetProperty(idColumn);
            var value = prop?.GetValue(result);

            if (value == null)
                return 0;

            return Convert.ToInt64(value);
        }

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        public override void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            var collection = GetCollection(tableName);
            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
            var entityList = entities.ToList();

            if (pkColumn != null && pkColumn.IsAutoIncrement)
            {
                var maxId = GetMaxId(tableName, pkColumn.ColumnName);
                foreach (var entity in entityList)
                {
                    PrepareEntityForInsert(entity);
                    maxId++;
                    SetPrimaryKeyValue(entity, maxId);
                }
            }
            else
            {
                foreach (var entity in entityList)
                {
                    PrepareEntityForInsert(entity);
                }
            }

            collection.InsertMany(entityList);
        }

        /// <summary>
        /// Mevcut kaydı günceller
        /// </summary>
        public override bool Update(string tableName, T entity)
        {
            EnsureConnected();

            PrepareEntityForUpdate(entity);

            var collection = GetCollection(tableName);
            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);

            if (pkColumn == null)
                throw new InvalidOperationException("Primary key tanımlı değil.");

            var pkValue = GetPrimaryKeyValue(entity);
            if (pkValue == null)
                throw new InvalidOperationException("Primary key değeri null.");

            var filter = Builders<T>.Filter.Eq(pkColumn.ColumnName, pkValue);
            var result = collection.ReplaceOne(filter, entity);

            return result.ModifiedCount > 0;
        }

        /// <summary>
        /// Kaydı siler
        /// </summary>
        public override bool Delete(string tableName, object id)
        {
            EnsureConnected();

            var collection = GetCollection(tableName);
            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);

            if (pkColumn == null)
                throw new InvalidOperationException("Primary key tanımlı değil.");

            var filter = Builders<T>.Filter.Eq(pkColumn.ColumnName, id);
            var result = collection.DeleteOne(filter);

            return result.DeletedCount > 0;
        }

        /// <summary>
        /// Koşula göre kayıtları siler
        /// </summary>
        public override int DeleteWhere(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var collection = GetCollection(tableName);
            var result = collection.DeleteMany(predicate);

            return (int)result.DeletedCount;
        }

        /// <summary>
        /// ID'ye göre tek kayıt getirir
        /// </summary>
        public override T GetById(string tableName, object id)
        {
            EnsureConnected();

            var collection = GetCollection(tableName);
            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);

            if (pkColumn == null)
                throw new InvalidOperationException("Primary key tanımlı değil.");

            var filter = Builders<T>.Filter.Eq(pkColumn.ColumnName, id);
            return collection.Find(filter).FirstOrDefault();
        }

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        public override IEnumerable<T> GetAll(string tableName)
        {
            EnsureConnected();

            var collection = GetCollection(tableName);
            return collection.Find(FilterDefinition<T>.Empty).ToList();
        }

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        public override IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var collection = GetCollection(tableName);
            return collection.Find(predicate).ToList();
        }

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName)
        {
            EnsureConnected();

            var collection = GetCollection(tableName);
            return collection.CountDocuments(FilterDefinition<T>.Empty);
        }

        /// <summary>
        /// Koşula göre kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var collection = GetCollection(tableName);
            return collection.CountDocuments(predicate);
        }

        /// <summary>
        /// Ham sorgu çalıştırır (MongoDB için BsonDocument sorgusu)
        /// </summary>
        public override IEnumerable<T> ExecuteQuery(string query, object parameters = null)
        {
            EnsureConnected();

            // Query'yi BsonDocument olarak parse et
            var bsonQuery = BsonDocument.Parse(query);

            // Collection adını belirle (varsayılan olarak entity tipinin adını kullan)
            var collectionName = EntitySchema.TableName;
            var collection = GetCollection(collectionName);

            return collection.Find(bsonQuery).ToList();
        }

        /// <summary>
        /// Ham komut çalıştırır (MongoDB için desteklenmiyor)
        /// </summary>
        public override int ExecuteNonQuery(string command, object parameters = null)
        {
            throw new NotSupportedException("MongoDB ham komut çalıştırmayı desteklemiyor. CRUD metodlarını kullanın.");
        }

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
