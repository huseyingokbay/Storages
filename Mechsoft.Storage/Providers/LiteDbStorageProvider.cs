using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

using LiteDB;

using Mechsoft.Storage.Attributes;

using Mechsoft.Storage.Models;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// LiteDB NoSQL veritabanı için storage provider implementasyonu.
    /// LiteDB kütüphanesini kullanır.
    /// LiteDB doküman tabanlı bir veritabanıdır ve schema-less çalışır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class LiteDbStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private LiteDatabase _database;
        private bool _isConnected;

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "LiteDB";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _isConnected && _database != null;

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">LiteDB bağlantı string'i (örn: "database.db" veya "Filename=database.db;Mode=Exclusive")</param>
        public LiteDbStorageProvider(string connectionString) : base(connectionString)
        {
        }

        /// <summary>
        /// Veritabanına bağlantı açar
        /// </summary>
        public override void Connect()
        {
            EnsureNotDisposed();

            if (IsConnected)
                return;

            // Connection string'e Shared mode ekle (çoklu bağlantı desteği için)
            var connectionString = ConnectionString;
            if (connectionString.IndexOf("Connection=", StringComparison.OrdinalIgnoreCase) < 0)
            {
                // Sadece dosya yolu verilmişse (Filename= olmadan)
                if (!connectionString.Contains("="))
                {
                    connectionString = $"Filename={connectionString};Connection=Shared";
                }
                else
                {
                    connectionString = $"{connectionString};Connection=Shared";
                }
            }

            _database = new LiteDatabase(connectionString);
            _isConnected = true;

            // BsonMapper ayarları
            ConfigureMapper();
        }

        /// <summary>
        /// BsonMapper'ı yapılandırır
        /// </summary>
        private void ConfigureMapper()
        {
            var mapper = BsonMapper.Global;

            // Entity için özel mapping ayarları
            var entityMap = mapper.Entity<T>();

            // Primary key'i belirle
            var pkProperty = typeof(T).GetProperties()
                .FirstOrDefault(p => p.GetCustomAttribute<PrimaryKeyAttribute>() != null);

            if (pkProperty == null)
            {
                // Id veya {TypeName}Id ara
                pkProperty = typeof(T).GetProperties()
                    .FirstOrDefault(p =>
                        p.Name.Equals("Id", StringComparison.OrdinalIgnoreCase) ||
                        p.Name.Equals(typeof(T).Name + "Id", StringComparison.OrdinalIgnoreCase));
            }

            if (pkProperty != null)
            {
                // LiteDB'de _id field'ı otomatik olarak primary key olarak kullanılır
                entityMap.Id(GetPropertyExpression(pkProperty));
            }

            // Ignore edilecek property'leri işle
            foreach (var prop in typeof(T).GetProperties())
            {
                if (prop.GetCustomAttribute<IgnoreAttribute>() != null)
                {
                    // LiteDB'de ignore için Ignore metodu yok, field mapping ile yapılır
                    // BsonMapper bu property'leri otomatik olarak serialize etmeyecek
                }
            }
        }

        /// <summary>
        /// Property için expression oluşturur
        /// </summary>
        private Expression<Func<T, object>> GetPropertyExpression(PropertyInfo property)
        {
            var parameter = Expression.Parameter(typeof(T), "x");
            var propertyAccess = Expression.Property(parameter, property);
            var convert = Expression.Convert(propertyAccess, typeof(object));
            return Expression.Lambda<Func<T, object>>(convert, parameter);
        }

        /// <summary>
        /// Veritabanı bağlantısını kapatır
        /// </summary>
        public override void Disconnect()
        {
            if (_database != null)
            {
                _database.Dispose();
                _database = null;
            }
            _isConnected = false;
        }

        /// <summary>
        /// Tablonun (collection) var olup olmadığını kontrol eder
        /// </summary>
        public override bool TableExists(string tableName)
        {
            EnsureConnected();

            return _database.CollectionExists(tableName);
        }

        /// <summary>
        /// Verilen class yapısına göre tablo (collection) oluşturur
        /// LiteDB schema-less olduğu için aslında collection otomatik oluşur
        /// Bu metot index'leri oluşturmak için kullanılır
        /// </summary>
        public override void CreateTable(string tableName)
        {
            EnsureConnected();

            var collection = _database.GetCollection<T>(tableName);
            var schema = EntitySchema;

            // Index'leri oluştur
            foreach (var column in schema.Columns.Where(c => c.IsIndexed || c.IsUnique))
            {
                var prop = typeof(T).GetProperty(column.ColumnName);
                if (prop != null)
                {
                    collection.EnsureIndex(column.ColumnName, column.IsUnique);
                }
            }
        }

        /// <summary>
        /// Class'taki değişikliklere göre tabloyu günceller
        /// LiteDB schema-less olduğu için sadece index'ler güncellenir
        /// </summary>
        public override void AlterTable(string tableName)
        {
            EnsureConnected();

            // LiteDB schema-less olduğu için sadece index'leri güncelle
            var collection = _database.GetCollection<T>(tableName);
            var schema = EntitySchema;

            foreach (var column in schema.Columns.Where(c => c.IsIndexed || c.IsUnique))
            {
                collection.EnsureIndex(column.ColumnName, column.IsUnique);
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

            var collection = _database.GetCollection<T>(tableName);
            var result = collection.Insert(entity);

            // BsonValue'dan gerçek değeri çıkar
            return GetValueFromBsonValue(result);
        }

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        public override void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            var collection = _database.GetCollection<T>(tableName);
            collection.InsertBulk(entities);
        }

        /// <summary>
        /// Mevcut kaydı günceller
        /// </summary>
        public override bool Update(string tableName, T entity)
        {
            EnsureConnected();

            // Entity'yi update için hazırla (UpdatedDate otomatik set edilir)
            PrepareEntityForUpdate(entity);

            var collection = _database.GetCollection<T>(tableName);
            return collection.Update(entity);
        }

        /// <summary>
        /// Kaydı siler
        /// </summary>
        public override bool Delete(string tableName, object id)
        {
            EnsureConnected();

            var collection = _database.GetCollection<T>(tableName);
            var bsonId = ConvertToBsonValue(id);
            return collection.Delete(bsonId);
        }

        /// <summary>
        /// Koşula göre kayıtları siler
        /// </summary>
        public override int DeleteWhere(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var collection = _database.GetCollection<T>(tableName);
            return collection.DeleteMany(predicate);
        }

        /// <summary>
        /// ID'ye göre tek kayıt getirir
        /// </summary>
        public override T GetById(string tableName, object id)
        {
            EnsureConnected();

            var collection = _database.GetCollection<T>(tableName);
            var bsonId = ConvertToBsonValue(id);
            return collection.FindById(bsonId);
        }

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        public override IEnumerable<T> GetAll(string tableName)
        {
            EnsureConnected();

            var collection = _database.GetCollection<T>(tableName);
            return collection.FindAll().ToList();
        }

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        public override IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var collection = _database.GetCollection<T>(tableName);
            return collection.Find(predicate).ToList();
        }

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName)
        {
            EnsureConnected();

            var collection = _database.GetCollection<T>(tableName);
            return collection.Count();
        }

        /// <summary>
        /// Koşula göre kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var collection = _database.GetCollection<T>(tableName);
            return collection.Count(predicate);
        }

        /// <summary>
        /// Ham sorgu çalıştırır (LiteDB Query API)
        /// Not: LiteDB SQL benzeri sorgu desteklemez, bu metot desteklenmiyor
        /// </summary>
        public override IEnumerable<T> ExecuteQuery(string query, object parameters = null)
        {
            throw new NotSupportedException("LiteDB ham SQL sorgusu desteklemiyor. Find metodunu kullanın.");
        }

        /// <summary>
        /// Ham komut çalıştırır
        /// Not: LiteDB SQL benzeri komut desteklemez, bu metot desteklenmiyor
        /// </summary>
        public override int ExecuteNonQuery(string command, object parameters = null)
        {
            throw new NotSupportedException("LiteDB ham SQL komutu desteklemiyor.");
        }

        #region Helper Methods

        /// <summary>
        /// .NET değerini BsonValue'a dönüştürür
        /// </summary>
        private BsonValue ConvertToBsonValue(object value)
        {
            if (value == null)
                return BsonValue.Null;

            if (value is int intVal)
                return new BsonValue(intVal);

            if (value is long longVal)
                return new BsonValue(longVal);

            if (value is string strVal)
                return new BsonValue(strVal);

            if (value is Guid guidVal)
                return new BsonValue(guidVal);

            if (value is ObjectId oidVal)
                return new BsonValue(oidVal);

            if (value is bool boolVal)
                return new BsonValue(boolVal);

            if (value is DateTime dtVal)
                return new BsonValue(dtVal);

            if (value is double doubleVal)
                return new BsonValue(doubleVal);

            if (value is decimal decVal)
                return new BsonValue(decVal);

            return new BsonValue(value.ToString());
        }

        /// <summary>
        /// BsonValue'dan .NET değerine dönüştürür
        /// </summary>
        private object GetValueFromBsonValue(BsonValue bsonValue)
        {
            if (bsonValue == null || bsonValue.IsNull)
                return null;

            if (bsonValue.IsInt32)
                return bsonValue.AsInt32;

            if (bsonValue.IsInt64)
                return bsonValue.AsInt64;

            if (bsonValue.IsString)
                return bsonValue.AsString;

            if (bsonValue.IsGuid)
                return bsonValue.AsGuid;

            if (bsonValue.IsObjectId)
                return bsonValue.AsObjectId;

            if (bsonValue.IsBoolean)
                return bsonValue.AsBoolean;

            if (bsonValue.IsDateTime)
                return bsonValue.AsDateTime;

            if (bsonValue.IsDouble)
                return bsonValue.AsDouble;

            if (bsonValue.IsDecimal)
                return bsonValue.AsDecimal;

            return bsonValue.RawValue;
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
