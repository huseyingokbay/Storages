using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Models;
using Newtonsoft.Json;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// Redis için storage provider implementasyonu.
    /// StackExchange.Redis kütüphanesini kullanır.
    /// Key-Value store olarak çalışır, entity'ler JSON olarak saklanır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class RedisStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private ConnectionMultiplexer _connection;
        private IDatabase _database;
        private int _databaseIndex;

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Include,
            DateFormatHandling = DateFormatHandling.IsoDateFormat,
            Formatting = Formatting.None
        };

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "Redis";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _connection != null && _connection.IsConnected;

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">Redis bağlantı string'i (örn: "localhost:6379,password=secret,defaultDatabase=0")</param>
        public RedisStorageProvider(string connectionString) : base(connectionString)
        {
            // Database index'i connection string'den çıkar
            _databaseIndex = 0;
            var parts = connectionString.Split(',');
            foreach (var part in parts)
            {
                if (part.Trim().StartsWith("defaultDatabase=", StringComparison.OrdinalIgnoreCase))
                {
                    var value = part.Split('=')[1].Trim();
                    int.TryParse(value, out _databaseIndex);
                    break;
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

            _connection = ConnectionMultiplexer.Connect(ConnectionString);
            _database = _connection.GetDatabase(_databaseIndex);
        }

        /// <summary>
        /// Veritabanı bağlantısını kapatır
        /// </summary>
        public override void Disconnect()
        {
            if (_connection != null)
            {
                _connection.Close();
                _connection.Dispose();
                _connection = null;
                _database = null;
            }
        }

        /// <summary>
        /// Key prefix'ini oluşturur
        /// </summary>
        private string GetKeyPrefix(string tableName)
        {
            return $"{tableName}:";
        }

        /// <summary>
        /// Entity için tam key oluşturur
        /// </summary>
        private string GetEntityKey(string tableName, object id)
        {
            return $"{GetKeyPrefix(tableName)}{id}";
        }

        /// <summary>
        /// ID counter key'i
        /// </summary>
        private string GetIdCounterKey(string tableName)
        {
            return $"{tableName}:__id_counter__";
        }

        /// <summary>
        /// Tablonun (key pattern) var olup olmadığını kontrol eder
        /// </summary>
        public override bool TableExists(string tableName)
        {
            EnsureConnected();

            var server = _connection.GetServer(_connection.GetEndPoints().First());
            var pattern = $"{GetKeyPrefix(tableName)}*";
            var keys = server.Keys(_databaseIndex, pattern, 1);

            return keys.Any();
        }

        /// <summary>
        /// Redis'te tablo oluşturmaya gerek yok, sadece ID counter'ı başlat
        /// </summary>
        public override void CreateTable(string tableName)
        {
            EnsureConnected();

            var counterKey = GetIdCounterKey(tableName);
            if (!_database.KeyExists(counterKey))
            {
                _database.StringSet(counterKey, 0);
            }
        }

        /// <summary>
        /// Redis'te şema değişikliği gerekmez
        /// </summary>
        public override void AlterTable(string tableName)
        {
            // Redis schema-less olduğu için alter gerekli değil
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
                var counterKey = GetIdCounterKey(tableName);
                var newId = _database.StringIncrement(counterKey);

                if (pkColumn.ClrType == typeof(int))
                    SetPrimaryKeyValue(entity, (int)newId);
                else
                    SetPrimaryKeyValue(entity, newId);

                pkValue = newId;
            }

            if (pkValue == null)
                throw new InvalidOperationException("Primary key değeri null.");

            var key = GetEntityKey(tableName, pkValue);
            var json = JsonConvert.SerializeObject(entity, JsonSettings);

            _database.StringSet(key, json);

            // Index için set'e ekle
            var indexSetKey = $"{tableName}:__index__";
            _database.SetAdd(indexSetKey, pkValue.ToString());

            return pkValue;
        }

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        public override void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            var batch = _database.CreateBatch();
            var indexSetKey = $"{tableName}:__index__";
            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);

            foreach (var entity in entities)
            {
                PrepareEntityForInsert(entity);

                object pkValue = GetPrimaryKeyValue(entity);

                if (pkColumn != null && pkColumn.IsAutoIncrement)
                {
                    var counterKey = GetIdCounterKey(tableName);
                    var newId = _database.StringIncrement(counterKey);

                    if (pkColumn.ClrType == typeof(int))
                        SetPrimaryKeyValue(entity, (int)newId);
                    else
                        SetPrimaryKeyValue(entity, newId);

                    pkValue = newId;
                }

                var key = GetEntityKey(tableName, pkValue);
                var json = JsonConvert.SerializeObject(entity, JsonSettings);

                batch.StringSetAsync(key, json);
                batch.SetAddAsync(indexSetKey, pkValue.ToString());
            }

            batch.Execute();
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

            var key = GetEntityKey(tableName, pkValue);

            if (!_database.KeyExists(key))
                return false;

            var json = JsonConvert.SerializeObject(entity, JsonSettings);
            _database.StringSet(key, json);

            return true;
        }

        /// <summary>
        /// Kaydı siler
        /// </summary>
        public override bool Delete(string tableName, object id)
        {
            EnsureConnected();

            var key = GetEntityKey(tableName, id);
            var indexSetKey = $"{tableName}:__index__";

            var result = _database.KeyDelete(key);
            _database.SetRemove(indexSetKey, id.ToString());

            return result;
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

            var key = GetEntityKey(tableName, id);
            var json = _database.StringGet(key);

            if (json.IsNullOrEmpty)
                return null;

            return JsonConvert.DeserializeObject<T>(json, JsonSettings);
        }

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        public override IEnumerable<T> GetAll(string tableName)
        {
            EnsureConnected();

            var results = new List<T>();
            var indexSetKey = $"{tableName}:__index__";
            var ids = _database.SetMembers(indexSetKey);

            foreach (var id in ids)
            {
                var key = GetEntityKey(tableName, id);
                var json = _database.StringGet(key);

                if (!json.IsNullOrEmpty)
                {
                    var entity = JsonConvert.DeserializeObject<T>(json, JsonSettings);
                    results.Add(entity);
                }
            }

            return results;
        }

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        public override IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var allData = GetAll(tableName);
            var compiled = predicate.Compile();

            return allData.Where(compiled);
        }

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName)
        {
            EnsureConnected();

            var indexSetKey = $"{tableName}:__index__";
            return _database.SetLength(indexSetKey);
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
        /// Ham sorgu çalıştırır (Redis komutları için)
        /// </summary>
        public override IEnumerable<T> ExecuteQuery(string query, object parameters = null)
        {
            throw new NotSupportedException("Redis ham sorgu desteklemiyor. CRUD metodlarını veya Lua scriptleri kullanın.");
        }

        /// <summary>
        /// Ham komut çalıştırır (Redis komutları için)
        /// </summary>
        public override int ExecuteNonQuery(string command, object parameters = null)
        {
            throw new NotSupportedException("Redis ham komut desteklemiyor. CRUD metodlarını veya Lua scriptleri kullanın.");
        }

        #region Redis Specific Methods

        /// <summary>
        /// Lua script çalıştırır
        /// </summary>
        /// <param name="script">Lua script</param>
        /// <param name="keys">Key'ler</param>
        /// <param name="values">Değerler</param>
        /// <returns>Script sonucu</returns>
        public RedisResult ExecuteLuaScript(string script, RedisKey[] keys = null, RedisValue[] values = null)
        {
            EnsureConnected();

            return _database.ScriptEvaluate(script, keys, values);
        }

        /// <summary>
        /// Key'in TTL (Time To Live) değerini ayarlar
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="id">Entity ID</param>
        /// <param name="expiry">Süre</param>
        public bool SetExpiry(string tableName, object id, TimeSpan expiry)
        {
            EnsureConnected();

            var key = GetEntityKey(tableName, id);
            return _database.KeyExpire(key, expiry);
        }

        /// <summary>
        /// Key'in TTL (Time To Live) değerini alır
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="id">Entity ID</param>
        /// <returns>Kalan süre veya null</returns>
        public TimeSpan? GetTimeToLive(string tableName, object id)
        {
            EnsureConnected();

            var key = GetEntityKey(tableName, id);
            return _database.KeyTimeToLive(key);
        }

        /// <summary>
        /// Tüm tabloyu siler
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        public void DropTable(string tableName)
        {
            EnsureConnected();

            var server = _connection.GetServer(_connection.GetEndPoints().First());
            var pattern = $"{GetKeyPrefix(tableName)}*";
            var keys = server.Keys(_databaseIndex, pattern).ToArray();

            if (keys.Any())
            {
                _database.KeyDelete(keys);
            }

            // Counter ve index'i de sil
            _database.KeyDelete(GetIdCounterKey(tableName));
            _database.KeyDelete($"{tableName}:__index__");
        }

        /// <summary>
        /// Pub/Sub ile mesaj yayınlar
        /// </summary>
        /// <param name="channel">Kanal adı</param>
        /// <param name="message">Mesaj</param>
        public long Publish(string channel, string message)
        {
            EnsureConnected();

            var subscriber = _connection.GetSubscriber();
            return subscriber.Publish(RedisChannel.Literal(channel), message);
        }

        /// <summary>
        /// Pub/Sub ile kanala abone olur
        /// </summary>
        /// <param name="channel">Kanal adı</param>
        /// <param name="handler">Mesaj handler'ı</param>
        public void Subscribe(string channel, Action<string, string> handler)
        {
            EnsureConnected();

            var subscriber = _connection.GetSubscriber();
            subscriber.Subscribe(RedisChannel.Literal(channel), (ch, msg) => handler(ch, msg));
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
