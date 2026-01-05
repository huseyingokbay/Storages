using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Mechsoft.Storage.Interfaces
{
    /// <summary>
    /// Asenkron storage operasyonları için interface.
    /// Yüksek performanslı I/O işlemleri için async/await desteği sağlar.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public interface IAsyncStorageProvider<T> where T : class, new()
    {
        #region Connection

        /// <summary>
        /// Veritabanına asenkron bağlantı açar
        /// </summary>
        Task ConnectAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Veritabanı bağlantısını asenkron kapatır
        /// </summary>
        Task DisconnectAsync(CancellationToken cancellationToken = default);

        #endregion

        #region Schema Operations

        /// <summary>
        /// Tablonun var olup olmadığını asenkron kontrol eder
        /// </summary>
        Task<bool> TableExistsAsync(string tableName, CancellationToken cancellationToken = default);

        /// <summary>
        /// Tablo oluşturur (asenkron)
        /// </summary>
        Task CreateTableAsync(string tableName, CancellationToken cancellationToken = default);

        /// <summary>
        /// Tablo yapısını günceller (asenkron)
        /// </summary>
        Task AlterTableAsync(string tableName, CancellationToken cancellationToken = default);

        /// <summary>
        /// Tablo yapısını senkronize eder (asenkron)
        /// </summary>
        Task EnsureTableAsync(string tableName, CancellationToken cancellationToken = default);

        #endregion

        #region CRUD Operations

        /// <summary>
        /// Yeni kayıt ekler (asenkron)
        /// </summary>
        Task<object> InsertAsync(string tableName, T entity, CancellationToken cancellationToken = default);

        /// <summary>
        /// Toplu kayıt ekler (asenkron)
        /// </summary>
        Task InsertBulkAsync(string tableName, IEnumerable<T> entities, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kaydı günceller (asenkron)
        /// </summary>
        Task<bool> UpdateAsync(string tableName, T entity, CancellationToken cancellationToken = default);

        /// <summary>
        /// Toplu güncelleme yapar (asenkron)
        /// </summary>
        Task<int> UpdateBulkAsync(string tableName, IEnumerable<T> entities, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kaydı siler (asenkron)
        /// </summary>
        Task<bool> DeleteAsync(string tableName, object id, CancellationToken cancellationToken = default);

        /// <summary>
        /// Koşula göre kayıtları siler (asenkron)
        /// </summary>
        Task<int> DeleteWhereAsync(string tableName, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

        #endregion

        #region Query Operations

        /// <summary>
        /// ID'ye göre kayıt getirir (asenkron)
        /// </summary>
        Task<T> GetByIdAsync(string tableName, object id, CancellationToken cancellationToken = default);

        /// <summary>
        /// Tüm kayıtları getirir (asenkron)
        /// </summary>
        Task<IEnumerable<T>> GetAllAsync(string tableName, CancellationToken cancellationToken = default);

        /// <summary>
        /// Koşula göre kayıtları getirir (asenkron)
        /// </summary>
        Task<IEnumerable<T>> FindAsync(string tableName, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

        /// <summary>
        /// İlk kaydı getirir (asenkron)
        /// </summary>
        Task<T> FirstOrDefaultAsync(string tableName, Expression<Func<T, bool>> predicate = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Kayıt sayısını döndürür (asenkron)
        /// </summary>
        Task<long> CountAsync(string tableName, CancellationToken cancellationToken = default);

        /// <summary>
        /// Koşula göre kayıt sayısını döndürür (asenkron)
        /// </summary>
        Task<long> CountAsync(string tableName, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default);

        /// <summary>
        /// Koşula uyan kayıt var mı kontrol eder (asenkron)
        /// </summary>
        Task<bool> AnyAsync(string tableName, Expression<Func<T, bool>> predicate = null, CancellationToken cancellationToken = default);

        #endregion

        #region Raw Query Operations

        /// <summary>
        /// Ham SQL sorgusu çalıştırır (asenkron)
        /// </summary>
        Task<IEnumerable<T>> ExecuteQueryAsync(string query, object parameters = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Ham SQL komutu çalıştırır (asenkron)
        /// </summary>
        Task<int> ExecuteNonQueryAsync(string command, object parameters = null, CancellationToken cancellationToken = default);

        #endregion
    }

    /// <summary>
    /// Transaction desteği için interface
    /// </summary>
    public interface ITransactionSupport
    {
        /// <summary>
        /// Transaction başlatır
        /// </summary>
        void BeginTransaction();

        /// <summary>
        /// Transaction'ı onaylar
        /// </summary>
        void CommitTransaction();

        /// <summary>
        /// Transaction'ı geri alır
        /// </summary>
        void RollbackTransaction();

        /// <summary>
        /// Transaction başlatır (asenkron)
        /// </summary>
        Task BeginTransactionAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Transaction'ı onaylar (asenkron)
        /// </summary>
        Task CommitTransactionAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Transaction'ı geri alır (asenkron)
        /// </summary>
        Task RollbackTransactionAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Batch işlem desteği için interface
    /// </summary>
    /// <typeparam name="T">Entity tipi</typeparam>
    public interface IBatchSupport<T> where T : class, new()
    {
        /// <summary>
        /// Batch işlem başlatır
        /// </summary>
        IBatchOperation<T> BeginBatch();
    }

    /// <summary>
    /// Batch işlem interface'i
    /// </summary>
    /// <typeparam name="T">Entity tipi</typeparam>
    public interface IBatchOperation<T> : IDisposable where T : class, new()
    {
        /// <summary>
        /// Batch'e insert ekler
        /// </summary>
        IBatchOperation<T> Insert(T entity);

        /// <summary>
        /// Batch'e update ekler
        /// </summary>
        IBatchOperation<T> Update(T entity);

        /// <summary>
        /// Batch'e delete ekler
        /// </summary>
        IBatchOperation<T> Delete(object id);

        /// <summary>
        /// Batch'i çalıştırır
        /// </summary>
        int Execute();

        /// <summary>
        /// Batch'i asenkron çalıştırır
        /// </summary>
        Task<int> ExecuteAsync(CancellationToken cancellationToken = default);
    }
}
