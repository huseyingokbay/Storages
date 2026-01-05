using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using Mechsoft.Storage.Interfaces;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Schema;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// Tüm storage provider'ların türediği abstract base sınıf.
    /// Ortak işlevselliği ve temel yapıyı sağlar.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public abstract class BaseStorageProvider<T> : IStorageProvider<T> where T : class, new()
    {
        /// <summary>
        /// Bağlantı string'i
        /// </summary>
        protected string ConnectionString { get; private set; }

        /// <summary>
        /// Schema yöneticisi
        /// </summary>
        protected SchemaManager SchemaManager { get; private set; }

        /// <summary>
        /// Entity şeması (lazy loaded)
        /// </summary>
        private TableSchema _entitySchema;
        protected TableSchema EntitySchema
        {
            get
            {
                if (_entitySchema == null)
                    _entitySchema = SchemaManager.GetSchema<T>();
                return _entitySchema;
            }
        }

        /// <summary>
        /// Dispose edildi mi?
        /// </summary>
        protected bool IsDisposed { get; private set; }

        /// <summary>
        /// Provider'ın benzersiz adı
        /// </summary>
        public abstract string ProviderName { get; }

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public abstract bool IsConnected { get; }

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">Bağlantı string'i</param>
        protected BaseStorageProvider(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentNullException(nameof(connectionString));

            ConnectionString = connectionString;
            SchemaManager = new SchemaManager();
        }

        /// <summary>
        /// Dispose edilmediğini doğrular
        /// </summary>
        protected void EnsureNotDisposed()
        {
            if (IsDisposed)
                throw new ObjectDisposedException(GetType().Name);
        }

        /// <summary>
        /// Bağlı olunduğunu doğrular
        /// </summary>
        protected void EnsureConnected()
        {
            EnsureNotDisposed();
            if (!IsConnected)
                throw new InvalidOperationException($"{ProviderName} bağlantısı açık değil. Önce Connect() metodunu çağırın.");
        }

        #region Abstract Methods - Alt sınıflar tarafından implement edilmeli

        /// <summary>
        /// Veritabanına bağlantı açar
        /// </summary>
        public abstract void Connect();

        /// <summary>
        /// Veritabanı bağlantısını kapatır
        /// </summary>
        public abstract void Disconnect();

        /// <summary>
        /// Tablonun var olup olmadığını kontrol eder
        /// </summary>
        public abstract bool TableExists(string tableName);

        /// <summary>
        /// Verilen class yapısına göre tablo oluşturur
        /// </summary>
        public abstract void CreateTable(string tableName);

        /// <summary>
        /// Class'taki değişikliklere göre tabloyu günceller
        /// </summary>
        public abstract void AlterTable(string tableName);

        /// <summary>
        /// Yeni kayıt ekler
        /// </summary>
        public abstract object Insert(string tableName, T entity);

        /// <summary>
        /// Mevcut kaydı günceller
        /// </summary>
        public abstract bool Update(string tableName, T entity);

        /// <summary>
        /// Kaydı siler
        /// </summary>
        public abstract bool Delete(string tableName, object id);

        /// <summary>
        /// ID'ye göre tek kayıt getirir
        /// </summary>
        public abstract T GetById(string tableName, object id);

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        public abstract IEnumerable<T> GetAll(string tableName);

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        public abstract IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate);

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        public abstract long Count(string tableName);

        #endregion

        #region Virtual Methods - İsteğe bağlı override

        /// <summary>
        /// Tablo yapısını senkronize eder (yoksa oluşturur, değiştiyse alter yapar)
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        public virtual void EnsureTable(string tableName)
        {
            EnsureConnected();

            if (!TableExists(tableName))
            {
                CreateTable(tableName);
            }
            else
            {
                // Şema değişikliği kontrolü
                var currentSchema = GetCurrentTableSchema(tableName);
                if (currentSchema != null)
                {
                    var targetSchema = EntitySchema;
                    targetSchema.TableName = tableName;

                    var changes = SchemaManager.CompareSchemas(currentSchema, targetSchema);
                    foreach (var change in changes)
                    {
                        if (change.ChangeType == SchemaChangeType.AddColumn ||
                            change.ChangeType == SchemaChangeType.AlterColumnType ||
                            change.ChangeType == SchemaChangeType.AlterColumnNullable)
                        {
                            AlterTable(tableName);
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Mevcut tablo şemasını okur
        /// </summary>
        protected virtual TableSchema GetCurrentTableSchema(string tableName)
        {
            return null;
        }

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        public virtual void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            foreach (var entity in entities)
            {
                Insert(tableName, entity);
            }
        }

        /// <summary>
        /// Koşula göre kayıtları siler
        /// </summary>
        public virtual int DeleteWhere(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var itemsToDelete = Find(tableName, predicate);
            int count = 0;

            foreach (var item in itemsToDelete)
            {
                var idValue = GetPrimaryKeyValue(item);
                if (idValue != null && Delete(tableName, idValue))
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Koşula göre kayıt sayısını döndürür
        /// </summary>
        public virtual long Count(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var items = Find(tableName, predicate);
            long count = 0;

            foreach (var item in items)
            {
                count++;
            }

            return count;
        }

        /// <summary>
        /// Ham SQL sorgusu çalıştırır
        /// Not: Tüm provider'lar tarafından desteklenmeyebilir
        /// </summary>
        public virtual IEnumerable<T> ExecuteQuery(string query, object parameters = null)
        {
            throw new NotSupportedException($"{ProviderName} ham SQL sorgusu desteklemiyor.");
        }

        /// <summary>
        /// Ham SQL komutu çalıştırır
        /// Not: Tüm provider'lar tarafından desteklenmeyebilir
        /// </summary>
        public virtual int ExecuteNonQuery(string command, object parameters = null)
        {
            throw new NotSupportedException($"{ProviderName} ham SQL komutu desteklemiyor.");
        }

        #endregion

        #region Transaction Support

        public virtual void BeginTransaction()
        {
            // Default: Do nothing or throw
        }

        public virtual void Commit()
        {
            // Default: Do nothing
        }

        public virtual void Rollback()
        {
            // Default: Do nothing
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Entity'den primary key değerini alır
        /// </summary>
        protected object GetPrimaryKeyValue(T entity)
        {
            if (entity == null)
                return null;

            var pkColumnName = EntitySchema.PrimaryKeyColumn;
            if (string.IsNullOrEmpty(pkColumnName))
                return null;

            var property = typeof(T).GetProperty(pkColumnName);
            return property?.GetValue(entity);
        }

        /// <summary>
        /// Entity'ye primary key değerini set eder
        /// </summary>
        protected void SetPrimaryKeyValue(T entity, object value)
        {
            if (entity == null)
                return;

            var pkColumnName = EntitySchema.PrimaryKeyColumn;
            if (string.IsNullOrEmpty(pkColumnName))
                return;

            var property = typeof(T).GetProperty(pkColumnName);
            if (property != null && property.CanWrite)
            {
                var convertedValue = Convert.ChangeType(value, property.PropertyType);
                property.SetValue(entity, convertedValue);
            }
        }

        /// <summary>
        /// Insert işlemi öncesi entity'yi hazırlar (CreatedDate otomatik set edilir)
        /// </summary>
        protected void PrepareEntityForInsert(T entity)
        {
            if (entity == null)
                return;

            var now = DateTime.Now;
            var entityType = typeof(T);

            // CreatedDate alanını set et
            var createdDateProp = entityType.GetProperty("CreatedDate");
            if (createdDateProp != null && createdDateProp.CanWrite)
            {
                var currentValue = createdDateProp.GetValue(entity);
                // Eğer değer set edilmemişse (default DateTime) veya null ise, şimdiki zamanı set et
                if (currentValue == null || (currentValue is DateTime dt && dt == default(DateTime)))
                {
                    createdDateProp.SetValue(entity, now);
                }
            }

            // Status alanını set et (eğer varsa ve set edilmemişse)
            var statusProp = entityType.GetProperty("Status");
            if (statusProp != null && statusProp.CanWrite)
            {
                // Bool tipi Status için varsayılan true
                if (statusProp.PropertyType == typeof(bool))
                {
                    // Bool için set edilmemiş ise default false'dur, biz true yapmak istiyoruz
                    // Ancak kullanıcı açıkça false set etmişse o değeri koruyoruz
                    // Burada sadece entity oluşturulduğunda set edilir
                }
                // Int tipi Status için geriye uyumluluk
                else if (statusProp.PropertyType == typeof(int))
                {
                    var currentValue = statusProp.GetValue(entity);
                    if (currentValue == null || Convert.ToInt32(currentValue) == 0)
                    {
                        statusProp.SetValue(entity, 1);
                    }
                }
            }
        }

        /// <summary>
        /// Update işlemi öncesi entity'yi hazırlar (UpdatedDate otomatik set edilir)
        /// </summary>
        protected void PrepareEntityForUpdate(T entity)
        {
            if (entity == null)
                return;

            var now = DateTime.Now;
            var entityType = typeof(T);

            // UpdatedDate alanını set et
            var updatedDateProp = entityType.GetProperty("UpdatedDate");
            if (updatedDateProp != null && updatedDateProp.CanWrite)
            {
                updatedDateProp.SetValue(entity, now);
            }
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
            if (!IsDisposed)
            {
                if (disposing)
                {
                    if (IsConnected)
                    {
                        Disconnect();
                    }
                }

                IsDisposed = true;
            }
        }

        /// <summary>
        /// Finalizer
        /// </summary>
        ~BaseStorageProvider()
        {
            Dispose(false);
        }

        #endregion
    }
}
