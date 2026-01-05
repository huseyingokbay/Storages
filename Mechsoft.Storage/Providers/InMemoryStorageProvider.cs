using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// Bellek içi (In-Memory) storage provider implementasyonu.
    /// Test senaryoları ve geçici veri depolama için idealdir.
    /// Thread-safe ConcurrentDictionary kullanır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class InMemoryStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        // Tablo adı -> (ID -> Entity) dictionary
        private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, T>> _tables =
            new ConcurrentDictionary<string, ConcurrentDictionary<string, T>>();

        // Tablo adı -> ID counter
        private static readonly ConcurrentDictionary<string, long> _idCounters =
            new ConcurrentDictionary<string, long>();

        private bool _isConnected;
        private readonly object _lockObject = new object();

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "InMemory";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _isConnected;

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">Bağlantı string'i (isteğe bağlı, varsayılan: "InMemory")</param>
        public InMemoryStorageProvider(string connectionString = "InMemory") : base(connectionString)
        {
        }

        /// <summary>
        /// Bağlantı açar (InMemory için sadece flag set eder)
        /// </summary>
        public override void Connect()
        {
            EnsureNotDisposed();
            _isConnected = true;
        }

        /// <summary>
        /// Bağlantı kapatır
        /// </summary>
        public override void Disconnect()
        {
            _isConnected = false;
        }

        /// <summary>
        /// Tablo dictionary'sini döndürür
        /// </summary>
        private ConcurrentDictionary<string, T> GetTable(string tableName)
        {
            return _tables.GetOrAdd(tableName, _ => new ConcurrentDictionary<string, T>());
        }

        /// <summary>
        /// Tablonun var olup olmadığını kontrol eder
        /// </summary>
        public override bool TableExists(string tableName)
        {
            EnsureConnected();
            return _tables.ContainsKey(tableName);
        }

        /// <summary>
        /// Tablo oluşturur (InMemory için dictionary oluşturur)
        /// </summary>
        public override void CreateTable(string tableName)
        {
            EnsureConnected();
            _tables.GetOrAdd(tableName, _ => new ConcurrentDictionary<string, T>());
            _idCounters.GetOrAdd(tableName, 0);
        }

        /// <summary>
        /// InMemory'de şema değişikliği gerekmez
        /// </summary>
        public override void AlterTable(string tableName)
        {
            // InMemory için alter gerekli değil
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

            var table = GetTable(tableName);
            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
            object pkValue = GetPrimaryKeyValue(entity);

            // Auto increment için yeni ID oluştur
            if (pkColumn != null && pkColumn.IsAutoIncrement)
            {
                lock (_lockObject)
                {
                    var newId = _idCounters.AddOrUpdate(tableName, 1, (_, current) => current + 1);

                    if (pkColumn.ClrType == typeof(int))
                        SetPrimaryKeyValue(entity, (int)newId);
                    else
                        SetPrimaryKeyValue(entity, newId);

                    pkValue = newId;
                }
            }
            // Guid primary key için yeni değer oluştur
            else if (pkColumn != null && pkColumn.ClrType == typeof(Guid))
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

            var key = pkValue.ToString();

            // Deep copy oluştur (referans sorunlarını önlemek için)
            var copy = DeepCopy(entity);
            table[key] = copy;

            return pkValue;
        }

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        public override void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            foreach (var entity in entities)
            {
                Insert(tableName, entity);
            }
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

            var table = GetTable(tableName);
            var key = pkValue.ToString();

            if (!table.ContainsKey(key))
                return false;

            // Deep copy oluştur
            var copy = DeepCopy(entity);
            table[key] = copy;

            return true;
        }

        /// <summary>
        /// Kaydı siler
        /// </summary>
        public override bool Delete(string tableName, object id)
        {
            EnsureConnected();

            var table = GetTable(tableName);
            var key = id.ToString();

            return table.TryRemove(key, out _);
        }

        /// <summary>
        /// Koşula göre kayıtları siler
        /// </summary>
        public override int DeleteWhere(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var table = GetTable(tableName);
            var compiled = predicate.Compile();
            var keysToRemove = new List<string>();

            foreach (var kvp in table)
            {
                if (compiled(kvp.Value))
                {
                    keysToRemove.Add(kvp.Key);
                }
            }

            int count = 0;
            foreach (var key in keysToRemove)
            {
                if (table.TryRemove(key, out _))
                    count++;
            }

            return count;
        }

        /// <summary>
        /// ID'ye göre tek kayıt getirir
        /// </summary>
        public override T GetById(string tableName, object id)
        {
            EnsureConnected();

            var table = GetTable(tableName);
            var key = id.ToString();

            if (table.TryGetValue(key, out var entity))
            {
                // Deep copy döndür
                return DeepCopy(entity);
            }

            return null;
        }

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        public override IEnumerable<T> GetAll(string tableName)
        {
            EnsureConnected();

            var table = GetTable(tableName);

            // Deep copy döndür
            return table.Values.Select(DeepCopy).ToList();
        }

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        public override IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var table = GetTable(tableName);
            var compiled = predicate.Compile();

            return table.Values.Where(compiled).Select(DeepCopy).ToList();
        }

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName)
        {
            EnsureConnected();

            var table = GetTable(tableName);
            return table.Count;
        }

        /// <summary>
        /// Koşula göre kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var table = GetTable(tableName);
            var compiled = predicate.Compile();

            return table.Values.Count(compiled);
        }

        /// <summary>
        /// Ham sorgu çalıştırır (InMemory için desteklenmiyor)
        /// </summary>
        public override IEnumerable<T> ExecuteQuery(string query, object parameters = null)
        {
            throw new NotSupportedException("InMemory provider ham sorgu desteklemiyor. LINQ metodlarını kullanın.");
        }

        /// <summary>
        /// Ham komut çalıştırır (InMemory için desteklenmiyor)
        /// </summary>
        public override int ExecuteNonQuery(string command, object parameters = null)
        {
            throw new NotSupportedException("InMemory provider ham komut desteklemiyor. CRUD metodlarını kullanın.");
        }

        #region InMemory Specific Methods

        /// <summary>
        /// Tüm tabloları temizler
        /// </summary>
        public static void ClearAll()
        {
            _tables.Clear();
            _idCounters.Clear();
        }

        /// <summary>
        /// Belirli bir tabloyu temizler
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        public void ClearTable(string tableName)
        {
            EnsureConnected();

            if (_tables.TryGetValue(tableName, out var table))
            {
                table.Clear();
            }

            _idCounters.TryUpdate(tableName, 0, _idCounters.GetOrAdd(tableName, 0));
        }

        /// <summary>
        /// Tabloyu siler
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        public void DropTable(string tableName)
        {
            EnsureConnected();

            _tables.TryRemove(tableName, out _);
            _idCounters.TryRemove(tableName, out _);
        }

        /// <summary>
        /// Tüm tablo adlarını döndürür
        /// </summary>
        /// <returns>Tablo adları</returns>
        public IEnumerable<string> GetTableNames()
        {
            return _tables.Keys.ToList();
        }

        /// <summary>
        /// Bellek kullanım bilgisini döndürür
        /// </summary>
        /// <returns>Tablo adı -> kayıt sayısı</returns>
        public Dictionary<string, int> GetMemoryStats()
        {
            return _tables.ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value.Count
            );
        }

        /// <summary>
        /// LINQ sorgusu çalıştırır
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>IQueryable interface</returns>
        public IQueryable<T> AsQueryable(string tableName)
        {
            EnsureConnected();

            var table = GetTable(tableName);
            return table.Values.AsQueryable();
        }

        #endregion

        #region Private Helper Methods

        /// <summary>
        /// Entity'nin derin kopyasını oluşturur
        /// </summary>
        private T DeepCopy(T source)
        {
            if (source == null)
                return null;

            var copy = new T();
            var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite);

            foreach (var prop in properties)
            {
                if (prop.GetCustomAttribute<IgnoreAttribute>() != null)
                    continue;

                var value = prop.GetValue(source);

                // Değer tipleri ve string doğrudan kopyalanır
                if (value == null || prop.PropertyType.IsValueType || prop.PropertyType == typeof(string))
                {
                    prop.SetValue(copy, value);
                }
                // Array ve koleksiyonlar için shallow copy
                else if (prop.PropertyType.IsArray)
                {
                    var array = (Array)value;
                    var arrayCopy = Array.CreateInstance(prop.PropertyType.GetElementType(), array.Length);
                    Array.Copy(array, arrayCopy, array.Length);
                    prop.SetValue(copy, arrayCopy);
                }
                else
                {
                    // Diğer referans tipleri için basit atama
                    prop.SetValue(copy, value);
                }
            }

            return copy;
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
