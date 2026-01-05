using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Models;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// Dosya sistemi tabanlı JSON storage provider implementasyonu.
    /// Verileri JSON dosyalarında saklar.
    /// Her tablo için ayrı bir JSON dosyası oluşturulur.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class FileStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private string _basePath;
        private bool _isConnected;
        private readonly object _lockObject = new object();

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "FileStorage";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _isConnected;

        /// <summary>
        /// JSON serialization ayarları
        /// </summary>
        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Include,
            DateFormatString = "yyyy-MM-ddTHH:mm:ss.fffZ",
            TypeNameHandling = TypeNameHandling.None
        };

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">Dosyaların saklanacağı klasör yolu</param>
        public FileStorageProvider(string connectionString) : base(connectionString)
        {
            _basePath = connectionString;
        }

        /// <summary>
        /// Storage'a bağlanır (klasörü oluşturur)
        /// </summary>
        public override void Connect()
        {
            EnsureNotDisposed();

            if (IsConnected)
                return;

            // Klasör yoksa oluştur
            if (!Directory.Exists(_basePath))
            {
                Directory.CreateDirectory(_basePath);
            }

            _isConnected = true;
        }

        /// <summary>
        /// Storage bağlantısını kapatır
        /// </summary>
        public override void Disconnect()
        {
            _isConnected = false;
        }

        /// <summary>
        /// Tablonun (dosyanın) var olup olmadığını kontrol eder
        /// </summary>
        public override bool TableExists(string tableName)
        {
            EnsureConnected();
            var filePath = GetFilePath(tableName);
            return File.Exists(filePath);
        }

        /// <summary>
        /// Verilen class yapısına göre tablo (dosya) oluşturur
        /// </summary>
        public override void CreateTable(string tableName)
        {
            EnsureConnected();

            var filePath = GetFilePath(tableName);
            if (!File.Exists(filePath))
            {
                // Boş bir collection oluştur
                var wrapper = new FileStorageWrapper<T>
                {
                    Metadata = new FileStorageMetadata
                    {
                        TableName = tableName,
                        CreatedAt = DateTime.UtcNow,
                        LastModified = DateTime.UtcNow,
                        NextId = 1,
                        SchemaVersion = 1
                    },
                    Data = new List<T>()
                };

                SaveToFile(filePath, wrapper);
            }
        }

        /// <summary>
        /// Class'taki değişikliklere göre tabloyu günceller
        /// FileStorage için şema değişikliği otomatik olarak JSON yapısına yansır
        /// </summary>
        public override void AlterTable(string tableName)
        {
            EnsureConnected();

            // JSON schema-less olduğu için özel bir işlem gerekmiyor
            // Sadece metadata güncelle
            var filePath = GetFilePath(tableName);
            if (File.Exists(filePath))
            {
                var wrapper = LoadFromFile(filePath);
                wrapper.Metadata.LastModified = DateTime.UtcNow;
                wrapper.Metadata.SchemaVersion++;
                SaveToFile(filePath, wrapper);
            }
            else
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

            // Entity'yi insert için hazırla (CreatedDate otomatik set edilir)
            PrepareEntityForInsert(entity);

            lock (_lockObject)
            {
                var filePath = GetFilePath(tableName);
                var wrapper = LoadOrCreateWrapper(filePath, tableName);

                // Auto increment ID ata
                var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey && c.IsAutoIncrement);
                if (pkColumn != null)
                {
                    SetPrimaryKeyValue(entity, wrapper.Metadata.NextId);
                    wrapper.Metadata.NextId++;
                }

                wrapper.Data.Add(entity);
                wrapper.Metadata.LastModified = DateTime.UtcNow;

                SaveToFile(filePath, wrapper);

                return GetPrimaryKeyValue(entity);
            }
        }

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        public override void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            lock (_lockObject)
            {
                var filePath = GetFilePath(tableName);
                var wrapper = LoadOrCreateWrapper(filePath, tableName);

                var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey && c.IsAutoIncrement);

                foreach (var entity in entities)
                {
                    if (pkColumn != null)
                    {
                        SetPrimaryKeyValue(entity, wrapper.Metadata.NextId);
                        wrapper.Metadata.NextId++;
                    }
                    wrapper.Data.Add(entity);
                }

                wrapper.Metadata.LastModified = DateTime.UtcNow;
                SaveToFile(filePath, wrapper);
            }
        }

        /// <summary>
        /// Mevcut kaydı günceller
        /// </summary>
        public override bool Update(string tableName, T entity)
        {
            EnsureConnected();

            // Entity'yi update için hazırla (UpdatedDate otomatik set edilir)
            PrepareEntityForUpdate(entity);

            lock (_lockObject)
            {
                var filePath = GetFilePath(tableName);
                if (!File.Exists(filePath))
                    return false;

                var wrapper = LoadFromFile(filePath);
                var pkValue = GetPrimaryKeyValue(entity);

                if (pkValue == null)
                    throw new InvalidOperationException("Primary key değeri null.");

                // Kaydı bul ve güncelle
                var index = FindIndexByPrimaryKey(wrapper.Data, pkValue);
                if (index < 0)
                    return false;

                wrapper.Data[index] = entity;
                wrapper.Metadata.LastModified = DateTime.UtcNow;

                SaveToFile(filePath, wrapper);
                return true;
            }
        }

        /// <summary>
        /// Kaydı siler
        /// </summary>
        public override bool Delete(string tableName, object id)
        {
            EnsureConnected();

            lock (_lockObject)
            {
                var filePath = GetFilePath(tableName);
                if (!File.Exists(filePath))
                    return false;

                var wrapper = LoadFromFile(filePath);
                var index = FindIndexByPrimaryKey(wrapper.Data, id);

                if (index < 0)
                    return false;

                wrapper.Data.RemoveAt(index);
                wrapper.Metadata.LastModified = DateTime.UtcNow;

                SaveToFile(filePath, wrapper);
                return true;
            }
        }

        /// <summary>
        /// Koşula göre kayıtları siler
        /// </summary>
        public override int DeleteWhere(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            lock (_lockObject)
            {
                var filePath = GetFilePath(tableName);
                if (!File.Exists(filePath))
                    return 0;

                var wrapper = LoadFromFile(filePath);
                var compiled = predicate.Compile();

                var toRemove = wrapper.Data.Where(compiled).ToList();
                var count = toRemove.Count;

                foreach (var item in toRemove)
                {
                    wrapper.Data.Remove(item);
                }

                if (count > 0)
                {
                    wrapper.Metadata.LastModified = DateTime.UtcNow;
                    SaveToFile(filePath, wrapper);
                }

                return count;
            }
        }

        /// <summary>
        /// ID'ye göre tek kayıt getirir
        /// </summary>
        public override T GetById(string tableName, object id)
        {
            EnsureConnected();

            var filePath = GetFilePath(tableName);
            if (!File.Exists(filePath))
                return null;

            var wrapper = LoadFromFile(filePath);
            var index = FindIndexByPrimaryKey(wrapper.Data, id);

            return index >= 0 ? wrapper.Data[index] : null;
        }

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        public override IEnumerable<T> GetAll(string tableName)
        {
            EnsureConnected();

            var filePath = GetFilePath(tableName);
            if (!File.Exists(filePath))
                return Enumerable.Empty<T>();

            var wrapper = LoadFromFile(filePath);
            return wrapper.Data.ToList();
        }

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        public override IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var filePath = GetFilePath(tableName);
            if (!File.Exists(filePath))
                return Enumerable.Empty<T>();

            var wrapper = LoadFromFile(filePath);
            var compiled = predicate.Compile();

            return wrapper.Data.Where(compiled).ToList();
        }

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName)
        {
            EnsureConnected();

            var filePath = GetFilePath(tableName);
            if (!File.Exists(filePath))
                return 0;

            var wrapper = LoadFromFile(filePath);
            return wrapper.Data.Count;
        }

        /// <summary>
        /// Koşula göre kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var filePath = GetFilePath(tableName);
            if (!File.Exists(filePath))
                return 0;

            var wrapper = LoadFromFile(filePath);
            var compiled = predicate.Compile();

            return wrapper.Data.Count(compiled);
        }

        /// <summary>
        /// Ham sorgu çalıştırır (desteklenmiyor)
        /// </summary>
        public override IEnumerable<T> ExecuteQuery(string query, object parameters = null)
        {
            throw new NotSupportedException("FileStorage ham sorgu desteklemiyor. Find metodunu kullanın.");
        }

        /// <summary>
        /// Ham komut çalıştırır (desteklenmiyor)
        /// </summary>
        public override int ExecuteNonQuery(string command, object parameters = null)
        {
            throw new NotSupportedException("FileStorage ham komut desteklemiyor.");
        }

        #region Private Helper Methods

        /// <summary>
        /// Tablo için dosya yolunu döndürür
        /// </summary>
        private string GetFilePath(string tableName)
        {
            var safeFileName = string.Join("_", tableName.Split(Path.GetInvalidFileNameChars()));
            return Path.Combine(_basePath, $"{safeFileName}.json");
        }

        /// <summary>
        /// Dosyadan veri yükler
        /// </summary>
        private FileStorageWrapper<T> LoadFromFile(string filePath)
        {
            var json = File.ReadAllText(filePath, Encoding.UTF8);
            return JsonConvert.DeserializeObject<FileStorageWrapper<T>>(json, JsonSettings);
        }

        /// <summary>
        /// Dosyaya veri kaydeder
        /// </summary>
        private void SaveToFile(string filePath, FileStorageWrapper<T> wrapper)
        {
            var json = JsonConvert.SerializeObject(wrapper, JsonSettings);
            File.WriteAllText(filePath, json, Encoding.UTF8);
        }

        /// <summary>
        /// Dosyadan yükler veya yeni oluşturur
        /// </summary>
        private FileStorageWrapper<T> LoadOrCreateWrapper(string filePath, string tableName)
        {
            if (File.Exists(filePath))
            {
                return LoadFromFile(filePath);
            }

            return new FileStorageWrapper<T>
            {
                Metadata = new FileStorageMetadata
                {
                    TableName = tableName,
                    CreatedAt = DateTime.UtcNow,
                    LastModified = DateTime.UtcNow,
                    NextId = 1,
                    SchemaVersion = 1
                },
                Data = new List<T>()
            };
        }

        /// <summary>
        /// Primary key'e göre index bulur
        /// </summary>
        private int FindIndexByPrimaryKey(List<T> data, object pkValue)
        {
            var pkColumnName = EntitySchema.PrimaryKeyColumn;
            if (string.IsNullOrEmpty(pkColumnName))
                return -1;

            var property = typeof(T).GetProperty(pkColumnName);
            if (property == null)
                return -1;

            for (int i = 0; i < data.Count; i++)
            {
                var itemPkValue = property.GetValue(data[i]);
                if (AreValuesEqual(itemPkValue, pkValue))
                    return i;
            }

            return -1;
        }

        /// <summary>
        /// İki değerin eşit olup olmadığını kontrol eder
        /// </summary>
        private bool AreValuesEqual(object value1, object value2)
        {
            if (value1 == null && value2 == null)
                return true;

            if (value1 == null || value2 == null)
                return false;

            // Farklı tiplerdeki sayıları karşılaştır
            if (IsNumericType(value1.GetType()) && IsNumericType(value2.GetType()))
            {
                return Convert.ToDecimal(value1) == Convert.ToDecimal(value2);
            }

            return value1.Equals(value2);
        }

        /// <summary>
        /// Tipin sayısal olup olmadığını kontrol eder
        /// </summary>
        private bool IsNumericType(Type type)
        {
            return type == typeof(int) || type == typeof(long) ||
                   type == typeof(short) || type == typeof(byte) ||
                   type == typeof(decimal) || type == typeof(double) ||
                   type == typeof(float);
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

    /// <summary>
    /// Dosya storage için wrapper sınıf
    /// </summary>
    /// <typeparam name="T">Entity tipi</typeparam>
    internal class FileStorageWrapper<T>
    {
        /// <summary>
        /// Metadata bilgileri
        /// </summary>
        public FileStorageMetadata Metadata { get; set; }

        /// <summary>
        /// Veri listesi
        /// </summary>
        public List<T> Data { get; set; }
    }

    /// <summary>
    /// Dosya storage metadata bilgileri
    /// </summary>
    internal class FileStorageMetadata
    {
        /// <summary>
        /// Tablo adı
        /// </summary>
        public string TableName { get; set; }

        /// <summary>
        /// Oluşturulma tarihi
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// Son değişiklik tarihi
        /// </summary>
        public DateTime LastModified { get; set; }

        /// <summary>
        /// Sonraki auto increment ID
        /// </summary>
        public long NextId { get; set; }

        /// <summary>
        /// Şema versiyonu
        /// </summary>
        public int SchemaVersion { get; set; }
    }
}
