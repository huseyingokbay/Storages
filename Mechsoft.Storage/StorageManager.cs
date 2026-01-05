using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Mechsoft.Storage.Interfaces;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Providers;

namespace Mechsoft.Storage
{
    /// <summary>
    /// Desteklenen storage provider türleri
    /// </summary>
    public enum StorageProviderType
    {
        /// <summary>
        /// SQLite veritabanı
        /// </summary>
        SQLite,

        /// <summary>
        /// Microsoft SQL Server
        /// </summary>
        MsSql,

        /// <summary>
        /// LiteDB NoSQL veritabanı
        /// </summary>
        LiteDb,

        /// <summary>
        /// DuckDB analitik veritabanı
        /// </summary>
        DuckDb,

        /// <summary>
        /// JSON dosya tabanlı storage
        /// </summary>
        FileStorage,

        /// <summary>
        /// PostgreSQL veritabanı
        /// </summary>
        PostgreSql,

        /// <summary>
        /// MySQL/MariaDB veritabanı
        /// </summary>
        MySql,

        /// <summary>
        /// MongoDB NoSQL veritabanı
        /// </summary>
        MongoDB,

        /// <summary>
        /// Oracle veritabanı
        /// </summary>
        Oracle,

        /// <summary>
        /// Redis key-value store
        /// </summary>
        Redis,

        /// <summary>
        /// Azure Cosmos DB
        /// </summary>
        CosmosDb,

        /// <summary>
        /// Firebird veritabanı
        /// </summary>
        Firebird,

        /// <summary>
        /// Bellek içi storage (test amaçlı)
        /// </summary>
        InMemory
    }

    /// <summary>
    /// Tüm storage provider'ları yöneten merkezi sınıf.
    /// Factory pattern ile istenen provider'ı oluşturur ve CRUD operasyonlarını yönetir.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class StorageManager<T> : IDisposable where T : BaseEntity, new() 
    {
        private IStorageProvider<T> _provider;
        private bool _isDisposed;
        private readonly string _defaultTableName;

        /// <summary>
        /// Aktif provider
        /// </summary>
        public IStorageProvider<T> Provider => _provider;

        /// <summary>
        /// Provider türü
        /// </summary>
        public StorageProviderType ProviderType { get; private set; }

        /// <summary>
        /// Bağlantı string'i
        /// </summary>
        public string ConnectionString { get; private set; }

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public bool IsConnected => _provider?.IsConnected ?? false;

        /// <summary>
        /// Dispose durumu
        /// </summary>
        public bool IsDisposed => _isDisposed;

        /// <summary>
        /// Cache provider
        /// </summary>
        public Mechsoft.Storage.Caching.ICacheProvider CacheProvider { get; private set; }

        /// <summary>
        /// Cache süresi (varsayılan 5 dakika)
        /// </summary>
        public TimeSpan DefaultCacheDuration { get; set; } = TimeSpan.FromMinutes(5);

        private string GetCacheKey(string tableName, object id) => $"{tableName}:{id}";

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="providerType">Kullanılacak provider türü</param>
        /// <param name="connectionString">Bağlantı string'i</param>
        /// <param name="tableName">Varsayılan tablo adı (null ise class adı kullanılır)</param>
        public StorageManager(StorageProviderType providerType, string connectionString, string tableName = null)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentNullException(nameof(connectionString));

            ProviderType = providerType;
            ConnectionString = connectionString;
            _defaultTableName = tableName ?? typeof(T).Name;

            _provider = CreateProvider(providerType, connectionString);
        }

        /// <summary>
        /// Provider factory metodu
        /// </summary>
        /// <param name="providerType">Provider türü</param>
        /// <param name="connectionString">Bağlantı string'i</param>
        /// <returns>Oluşturulan provider instance</returns>
        private IStorageProvider<T> CreateProvider(StorageProviderType providerType, string connectionString)
        {
            switch (providerType)
            {
                case StorageProviderType.SQLite:
                    return new SqliteStorageProvider<T>(connectionString);

                case StorageProviderType.MsSql:
                    return new MsSqlStorageProvider<T>(connectionString);

                case StorageProviderType.LiteDb:
                    return new LiteDbStorageProvider<T>(connectionString);

                case StorageProviderType.DuckDb:
                    return new DuckDbStorageProvider<T>(connectionString);

                case StorageProviderType.FileStorage:
                    return new FileStorageProvider<T>(connectionString);

                case StorageProviderType.PostgreSql:
                    return new PostgreSqlStorageProvider<T>(connectionString);

                case StorageProviderType.MySql:
                    return new MySqlStorageProvider<T>(connectionString);

                case StorageProviderType.MongoDB:
                    return new MongoDbStorageProvider<T>(connectionString);

                case StorageProviderType.Oracle:
                    return new OracleStorageProvider<T>(connectionString);

                case StorageProviderType.Redis:
                    return new RedisStorageProvider<T>(connectionString);

                case StorageProviderType.CosmosDb:
                    return new CosmosDbStorageProvider<T>(connectionString);

                case StorageProviderType.Firebird:
                    return new FirebirdStorageProvider<T>(connectionString);

                case StorageProviderType.InMemory:
                    return new InMemoryStorageProvider<T>(connectionString);

                default:
                    throw new NotSupportedException($"Provider türü desteklenmiyor: {providerType}");
            }
        }

        /// <summary>
        /// Cache provider'ı ayarlar
        /// </summary>
        public void SetCacheProvider(Mechsoft.Storage.Caching.ICacheProvider cacheProvider)
        {
            CacheProvider = cacheProvider;
        }

        /// <summary>
        /// Veritabanına bağlanır
        /// </summary>
        public void Connect()
        {
            EnsureNotDisposed();
            _provider.Connect();
        }

        /// <summary>
        /// Veritabanı bağlantısını kapatır
        /// </summary>
        public void Disconnect()
        {
            _provider?.Disconnect();
        }

        /// <summary>
        /// Tabloyu senkronize eder (yoksa oluşturur, değiştiyse alter yapar)
        /// </summary>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        public void EnsureTable(string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            _provider.EnsureTable(tableName ?? _defaultTableName);
        }

        /// <summary>
        /// Tablonun var olup olmadığını kontrol eder
        /// </summary>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Tablo varsa true</returns>
        public bool TableExists(string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            return _provider.TableExists(tableName ?? _defaultTableName);
        }

        /// <summary>
        /// Tabloyu oluşturur
        /// </summary>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        public void CreateTable(string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            _provider.CreateTable(tableName ?? _defaultTableName);
        }

        /// <summary>
        /// Tabloyu günceller (ALTER)
        /// </summary>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        public void AlterTable(string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            _provider.AlterTable(tableName ?? _defaultTableName);
        }

        #region CRUD Operations

        /// <summary>
        /// Yeni kayıt ekler
        /// </summary>
        /// <param name="entity">Eklenecek entity</param>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Eklenen kaydın ID'si</returns>
        public object Insert(T entity, string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            if (string.IsNullOrWhiteSpace(entity.Name)) entity.Name = Guid.NewGuid().ToString("N");
            
            var table = tableName ?? _defaultTableName;
			var id = _provider.Insert(table, entity);

            // Cache'e ekle (yeni olduğu için update değil set)
            if (CacheProvider != null && id != null)
            {
                var cacheKey = GetCacheKey(table, id);
                // ID property'sini set etmemiz gerekebilir ama entity referansı zaten güncel olabilir
                // Burada sadece key-value set ediyoruz
                // Eğer provider entity ID'sini set ediyorsa (ki ediyor), entity'de ID vardır.
                CacheProvider.Set(cacheKey, entity, DefaultCacheDuration);
            }

            return id;
        }

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        /// <param name="entities">Eklenecek entity listesi</param>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        public void InsertBulk(IEnumerable<T> entities, string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
			foreach (var c in entities.Where(x => string.IsNullOrWhiteSpace(x.Name))) c.Name = Guid.NewGuid().ToString("N");
			_provider.InsertBulk(tableName ?? _defaultTableName, entities);
        }

        /// <summary>
        /// Mevcut kaydı günceller
        /// </summary>
        /// <param name="entity">Güncellenecek entity</param>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Güncelleme başarılıysa true</returns>
        public bool Update(T entity, string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            
            var table = tableName ?? _defaultTableName;
            var result = _provider.Update(table, entity);

            // Cache'i güncelle
            if (result && CacheProvider != null)
            {
                // Entity ID'sini bulmak için reflection kullanabiliriz veya EntitySchema'ya erişmemiz gerekir
                // Şimdilik StorageManager generic olduğu için T'nin BaseEntity oldugunu biliyoruz
                // BaseEntity Id property'sine sahip olmayabilir (derived class'ta olabilir)
                // Ama genelde Id veya guid olur. 
                // Biz en güvenli yol olarak provider'dan ID alma logic'ini kullanamayız burada kolayca.
                // Ancak GetById cache key yapımız varsa, update edilen entity'nin ID'sini bilmemiz lazım.
                // T: BaseEntity, new() constraint'imiz var.
                
                // Reflection ile ID bulmaya çalışalım (Convention: Id veya ID)
                var prop = typeof(T).GetProperty("Id") ?? typeof(T).GetProperty("ID");
                if (prop != null)
                {
                    var id = prop.GetValue(entity);
                    if (id != null)
                    {
                        var cacheKey = GetCacheKey(table, id);
                        CacheProvider.Remove(cacheKey); // Invalidate preferred over Set to avoid stale data race
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Kaydı siler
        /// </summary>
        /// <param name="id">Silinecek kaydın ID'si</param>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Silme başarılıysa true</returns>
        public bool Delete(object id, string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            
            var table = tableName ?? _defaultTableName;
            var result = _provider.Delete(table, id);

            // Cache'den sil
            if (result && CacheProvider != null)
            {
                var cacheKey = GetCacheKey(table, id);
                CacheProvider.Remove(cacheKey);
            }

            return result;
        }

        /// <summary>
        /// Kaydı soft delete yapar (Status=false, DeletedDate=Now)
        /// </summary>
        /// <param name="id">Kayıt ID'si</param>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>İşlem başarılıysa true</returns>
        public bool SoftDelete(object id, string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();

            var entity = GetById(id, tableName);
            if (entity == null) return false;

            // BaseEntity'den gelen alanları güncelle
            entity.Status = false;
            entity.DeletedDate = DateTime.Now;

            return Update(entity, tableName);
        }

        /// <summary>
        /// Koşula göre kayıtları siler
        /// </summary>
        /// <param name="predicate">Silme koşulu</param>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Silinen kayıt sayısı</returns>
        public int DeleteWhere(Expression<Func<T, bool>> predicate, string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            return _provider.DeleteWhere(tableName ?? _defaultTableName, predicate);
        }

        /// <summary>
        /// ID'ye göre tek kayıt getirir
        /// </summary>
        /// <param name="id">Kayıt ID'si</param>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Bulunan entity veya null</returns>
        public T GetById(object id, string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            
            var table = tableName ?? _defaultTableName;
            
            // Cache kontrolü
            if (CacheProvider != null)
            {
                var cacheKey = GetCacheKey(table, id);
                var cachedItem = CacheProvider.Get<T>(cacheKey);
                if (cachedItem != null)
                    return cachedItem;
            }

            var item = _provider.GetById(table, id);

            // Cache'e ekle
            if (item != null && CacheProvider != null)
            {
                var cacheKey = GetCacheKey(table, id);
                CacheProvider.Set(cacheKey, item, DefaultCacheDuration);
            }

            return item;
        }

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Tüm kayıtların listesi</returns>
        public IEnumerable<T> GetAll(string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            return _provider.GetAll(tableName ?? _defaultTableName);
        }

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        /// <param name="predicate">Filtreleme koşulu</param>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Koşula uyan kayıtların listesi</returns>
        public IEnumerable<T> Find(Expression<Func<T, bool>> predicate, string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            return _provider.Find(tableName ?? _defaultTableName, predicate);
        }

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Toplam kayıt sayısı</returns>
        public long Count(string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            return _provider.Count(tableName ?? _defaultTableName);
        }

        /// <summary>
        /// Koşula göre kayıt sayısını döndürür
        /// </summary>
        /// <param name="predicate">Sayım koşulu</param>
        /// <param name="tableName">Tablo adı (null ise varsayılan kullanılır)</param>
        /// <returns>Koşula uyan kayıt sayısı</returns>
        public long Count(Expression<Func<T, bool>> predicate, string tableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            return _provider.Count(tableName ?? _defaultTableName, predicate);
        }

        #endregion

        #region Raw Query Support

        /// <summary>
        /// Ham SQL sorgusu çalıştırır (destekleyen provider'lar için)
        /// </summary>
        /// <param name="query">SQL sorgusu</param>
        /// <param name="parameters">Sorgu parametreleri</param>
        /// <returns>Sorgu sonuçları</returns>
        public IEnumerable<T> ExecuteQuery(string query, object parameters = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            return _provider.ExecuteQuery(query, parameters);
        }

        /// <summary>
        /// Ham SQL komutu çalıştırır (destekleyen provider'lar için)
        /// </summary>
        /// <param name="command">SQL komutu</param>
        /// <param name="parameters">Komut parametreleri</param>
        /// <returns>Etkilenen satır sayısı</returns>
        public int ExecuteNonQuery(string command, object parameters = null)
        {
            EnsureNotDisposed();
            EnsureConnected();
            return _provider.ExecuteNonQuery(command, parameters);
        }

        #endregion

        #region Transaction Support

        /// <summary>
        /// Transaction başlatır.
        /// Not: Transaction kapsamındaki işlemler aynı thread üzerinde yapılmalıdır.
        /// </summary>
        public void BeginTransaction()
        {
            EnsureNotDisposed();
            EnsureConnected();
            _provider.BeginTransaction();
        }

        /// <summary>
        /// Transaction'ı commit eder.
        /// </summary>
        public void Commit()
        {
            EnsureNotDisposed();
            EnsureConnected();
            _provider.Commit();
        }

        /// <summary>
        /// Transaction'ı rollback eder.
        /// </summary>
        public void Rollback()
        {
            try
            {
                if (!IsDisposed && IsConnected)
                {
                    _provider.Rollback();
                }
            }
            catch
            {
                // Rollback hatalarını yut (genelde zaten hata durumunda çağrılır)
            }
        }

        #endregion

        #region Relationship Loading

        /// <summary>
        /// Loads a related entity for the given property.
        /// Warning: This is a synchronous operation and opens a new provider connection if not sharing session logic carefully.
        /// It uses a temporary StorageManager to fetch the related entity.
        /// </summary>
        /// <typeparam name="TRelated">Type of the related entity</typeparam>
        /// <param name="entity">The source entity instance</param>
        /// <param name="propertyExpression">Expression selecting the property to load (e.g. x => x.Customer)</param>
        /// <returns>The loaded related entity</returns>
        public TRelated LoadRelated<TRelated>(T entity, Expression<Func<T, TRelated>> propertyExpression) where TRelated : BaseEntity, new()
        {
            if (entity == null) throw new ArgumentNullException(nameof(entity));

            var memberExpression = propertyExpression.Body as MemberExpression;
            if (memberExpression == null) throw new ArgumentException("Expression must be a member access", nameof(propertyExpression));

            var propertyInfo = memberExpression.Member as System.Reflection.PropertyInfo;
            if (propertyInfo == null) throw new ArgumentException("Expression must refer to a property");

            var attr = propertyInfo.GetCustomAttributes(typeof(Mechsoft.Storage.Attributes.ForeignTableAttribute), true)
                .FirstOrDefault() as Mechsoft.Storage.Attributes.ForeignTableAttribute;

            if (attr == null) throw new InvalidOperationException($"Property {propertyInfo.Name} does not have [ForeignTable] attribute");

            // Get FK value
            var fkPropName = attr.ForeignKeyColumn;
            var fkProp = typeof(T).GetProperty(fkPropName);
            if (fkProp == null) throw new InvalidOperationException($"Foreign key property {fkPropName} not found on {typeof(T).Name}");

            var fkValue = fkProp.GetValue(entity);
            if (fkValue == null) return null;

            // Fetch related entity
            // We need a StorageManager for the related type.
            // Ideally we should reuse the connection, but StorageManager<T> is typed.
            // We can create a new StorageManager<TRelated> sharing the connection string.
            
            using (var relatedManager = new StorageManager<TRelated>(this.ProviderType, this.ConnectionString, attr.TableName))
            {
                relatedManager.Connect();
                // Reuse cache provider if available
                if (CacheProvider != null)
                {
                    relatedManager.SetCacheProvider(CacheProvider);
                }
                
                var related = relatedManager.GetById(fkValue);
                
                // Set the value back to the entity property
                if (related != null)
                {
                    propertyInfo.SetValue(entity, related);
                }
                
                return related;
            }
        }

        #endregion

        #region Provider Switching

        /// <summary>
        /// Farklı bir provider'a geçiş yapar
        /// </summary>
        /// <param name="newProviderType">Yeni provider türü</param>
        /// <param name="newConnectionString">Yeni bağlantı string'i</param>
        public void SwitchProvider(StorageProviderType newProviderType, string newConnectionString)
        {
            EnsureNotDisposed();

            // Eski provider'ı kapat
            if (_provider != null)
            {
                _provider.Disconnect();
                _provider.Dispose();
            }

            // Yeni provider oluştur
            ProviderType = newProviderType;
            ConnectionString = newConnectionString;
            _provider = CreateProvider(newProviderType, newConnectionString);
        }

        /// <summary>
        /// Verileri bir provider'dan diğerine taşır
        /// </summary>
        /// <param name="targetManager">Hedef storage manager</param>
        /// <param name="sourceTableName">Kaynak tablo adı</param>
        /// <param name="targetTableName">Hedef tablo adı</param>
        public void MigrateData(StorageManager<T> targetManager, string sourceTableName = null, string targetTableName = null)
        {
            EnsureNotDisposed();
            EnsureConnected();

            if (targetManager == null)
                throw new ArgumentNullException(nameof(targetManager));

            var srcTable = sourceTableName ?? _defaultTableName;
            var tgtTable = targetTableName ?? srcTable;

            // Hedef tabloyu oluştur
            targetManager.EnsureTable(tgtTable);

            // Verileri aktar
            var allData = GetAll(srcTable);
            targetManager.InsertBulk(allData, tgtTable);
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Dispose edilmediğini doğrular
        /// </summary>
        private void EnsureNotDisposed()
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(StorageManager<T>));
        }

        /// <summary>
        /// Bağlı olunduğunu doğrular
        /// </summary>
        private void EnsureConnected()
        {
            if (!IsConnected)
                throw new InvalidOperationException("Veritabanı bağlantısı açık değil. Önce Connect() metodunu çağırın.");
        }

        #endregion

        #region IDisposable

        /// <summary>
        /// Kaynakları serbest bırakır
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Kaynakları serbest bırakır (protected)
        /// </summary>
        protected virtual void Dispose(bool disposing)
        {
            if (!_isDisposed)
            {
                if (disposing)
                {
                    if (_provider != null)
                    {
                        _provider.Dispose();
                        _provider = null;
                    }
                }

                _isDisposed = true;
            }
        }

        /// <summary>
        /// Finalizer
        /// </summary>
        ~StorageManager()
        {
            Dispose(false);
        }

        #endregion
    }

    /// <summary>
    /// StorageManager için static factory helper
    /// </summary>
    public static class StorageManagerFactory
    {
        /// <summary>
        /// SQLite storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="databasePath">Veritabanı dosya yolu</param>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateSqlite<T>(string databasePath, string tableName = null) where T : BaseEntity, new()
        {
            var connectionString = $"Data Source={databasePath};Version=3;Journal Mode=WAL;";
            return new StorageManager<T>(StorageProviderType.SQLite, connectionString, tableName);
        }

        /// <summary>
        /// MS SQL storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="connectionString">Bağlantı string'i</param>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateMsSql<T>(string connectionString, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.MsSql, connectionString, tableName);
        }

        /// <summary>
        /// LiteDB storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="databasePath">Veritabanı dosya yolu</param>
        /// <param name="tableName">Tablo (collection) adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateLiteDb<T>(string databasePath, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.LiteDb, databasePath, tableName);
        }

        /// <summary>
        /// DuckDB storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="databasePath">Veritabanı dosya yolu (":memory:" için in-memory)</param>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateDuckDb<T>(string databasePath, string tableName = null) where T : BaseEntity, new()
        {
            var connectionString = databasePath == ":memory:" ? "DataSource=:memory:" : $"DataSource={databasePath}";
            return new StorageManager<T>(StorageProviderType.DuckDb, connectionString, tableName);
        }

        /// <summary>
        /// File storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="folderPath">Dosyaların saklanacağı klasör</param>
        /// <param name="tableName">Tablo (dosya) adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateFileStorage<T>(string folderPath, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.FileStorage, folderPath, tableName);
        }

        /// <summary>
        /// PostgreSQL storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="connectionString">Bağlantı string'i (örn: "Host=localhost;Database=mydb;Username=user;Password=pass")</param>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreatePostgreSql<T>(string connectionString, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.PostgreSql, connectionString, tableName);
        }

        /// <summary>
        /// MySQL storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="connectionString">Bağlantı string'i (örn: "Server=localhost;Database=mydb;Uid=user;Pwd=pass")</param>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateMySql<T>(string connectionString, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.MySql, connectionString, tableName);
        }

        /// <summary>
        /// MongoDB storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="connectionString">Bağlantı string'i (örn: "mongodb://localhost:27017/mydb")</param>
        /// <param name="tableName">Collection adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateMongoDB<T>(string connectionString, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.MongoDB, connectionString, tableName);
        }

        /// <summary>
        /// Oracle storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="connectionString">Bağlantı string'i (örn: "Data Source=localhost:1521/XE;User Id=user;Password=pass")</param>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateOracle<T>(string connectionString, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.Oracle, connectionString, tableName);
        }

        /// <summary>
        /// Redis storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="connectionString">Bağlantı string'i (örn: "localhost:6379,password=secret")</param>
        /// <param name="tableName">Key prefix adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateRedis<T>(string connectionString, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.Redis, connectionString, tableName);
        }

        /// <summary>
        /// Azure Cosmos DB storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="connectionString">Bağlantı string'i (örn: "AccountEndpoint=https://xxx.documents.azure.com:443/;AccountKey=xxx;Database=mydb")</param>
        /// <param name="tableName">Container adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateCosmosDb<T>(string connectionString, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.CosmosDb, connectionString, tableName);
        }

        /// <summary>
        /// Firebird storage manager oluşturur
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="connectionString">Bağlantı string'i (örn: "Database=localhost:C:\\data\\mydb.fdb;User=SYSDBA;Password=masterkey")</param>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateFirebird<T>(string connectionString, string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.Firebird, connectionString, tableName);
        }

        /// <summary>
        /// InMemory storage manager oluşturur (test amaçlı)
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>StorageManager instance</returns>
        public static StorageManager<T> CreateInMemory<T>(string tableName = null) where T : BaseEntity, new()
        {
            return new StorageManager<T>(StorageProviderType.InMemory, "InMemory", tableName);
        }
    }
}
