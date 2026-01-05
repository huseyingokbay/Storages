using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Interfaces;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Performance;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// SQLite provider için async extension metotları
    /// </summary>
    public static class SqliteStorageProviderAsyncExtensions
    {
        /// <summary>
        /// Async olarak bağlantı açar
        /// </summary>
        public static async Task ConnectAsync<T>(this SqliteStorageProvider<T> provider, CancellationToken cancellationToken = default) where T : class, new()
        {
            await Task.Run(() => provider.Connect(), cancellationToken);
        }

        /// <summary>
        /// Async olarak bağlantı kapatır
        /// </summary>
        public static async Task DisconnectAsync<T>(this SqliteStorageProvider<T> provider, CancellationToken cancellationToken = default) where T : class, new()
        {
            await Task.Run(() => provider.Disconnect(), cancellationToken);
        }

        /// <summary>
        /// Async olarak kayıt ekler
        /// </summary>
        public static async Task<object> InsertAsync<T>(this SqliteStorageProvider<T> provider, string tableName, T entity, CancellationToken cancellationToken = default) where T : class, new()
        {
            return await Task.Run(() => provider.Insert(tableName, entity), cancellationToken);
        }

        /// <summary>
        /// Async olarak toplu kayıt ekler
        /// </summary>
        public static async Task InsertBulkAsync<T>(this SqliteStorageProvider<T> provider, string tableName, IEnumerable<T> entities, CancellationToken cancellationToken = default) where T : class, new()
        {
            await Task.Run(() => provider.InsertBulk(tableName, entities), cancellationToken);
        }

        /// <summary>
        /// Async olarak kaydı günceller
        /// </summary>
        public static async Task<bool> UpdateAsync<T>(this SqliteStorageProvider<T> provider, string tableName, T entity, CancellationToken cancellationToken = default) where T : class, new()
        {
            return await Task.Run(() => provider.Update(tableName, entity), cancellationToken);
        }

        /// <summary>
        /// Async olarak kaydı siler
        /// </summary>
        public static async Task<bool> DeleteAsync<T>(this SqliteStorageProvider<T> provider, string tableName, object id, CancellationToken cancellationToken = default) where T : class, new()
        {
            return await Task.Run(() => provider.Delete(tableName, id), cancellationToken);
        }

        /// <summary>
        /// Async olarak ID'ye göre kayıt getirir
        /// </summary>
        public static async Task<T> GetByIdAsync<T>(this SqliteStorageProvider<T> provider, string tableName, object id, CancellationToken cancellationToken = default) where T : class, new()
        {
            return await Task.Run(() => provider.GetById(tableName, id), cancellationToken);
        }

        /// <summary>
        /// Async olarak tüm kayıtları getirir
        /// </summary>
        public static async Task<IEnumerable<T>> GetAllAsync<T>(this SqliteStorageProvider<T> provider, string tableName, CancellationToken cancellationToken = default) where T : class, new()
        {
            return await Task.Run(() => provider.GetAll(tableName), cancellationToken);
        }

        /// <summary>
        /// Async olarak koşula göre kayıtları getirir
        /// </summary>
        public static async Task<IEnumerable<T>> FindAsync<T>(this SqliteStorageProvider<T> provider, string tableName, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) where T : class, new()
        {
            return await Task.Run(() => provider.Find(tableName, predicate), cancellationToken);
        }

        /// <summary>
        /// Async olarak kayıt sayısını döndürür
        /// </summary>
        public static async Task<long> CountAsync<T>(this SqliteStorageProvider<T> provider, string tableName, CancellationToken cancellationToken = default) where T : class, new()
        {
            return await Task.Run(() => provider.Count(tableName), cancellationToken);
        }
    }

    /// <summary>
    /// SQLite için optimize edilmiş bulk insert implementasyonu
    /// </summary>
    /// <typeparam name="T">Entity tipi</typeparam>
    public class SqliteBulkInsert<T> where T : class, new()
    {
        private readonly SQLiteConnection _connection;
        private readonly string _tableName;
        private readonly TableSchema _schema;
        private readonly int _batchSize;

        /// <summary>
        /// SQLite bulk insert oluşturur
        /// </summary>
        public SqliteBulkInsert(SQLiteConnection connection, string tableName, TableSchema schema, int batchSize = 1000)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
            _tableName = tableName ?? throw new ArgumentNullException(nameof(tableName));
            _schema = schema ?? throw new ArgumentNullException(nameof(schema));
            _batchSize = batchSize;
        }

        /// <summary>
        /// Optimized bulk insert yapar
        /// </summary>
        public BulkOperationResult Execute(IEnumerable<T> entities, BulkOptions options = null)
        {
            options = options ?? new BulkOptions { BatchSize = _batchSize };
            var result = new BulkOperationResult();
            var sw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                var columns = _schema.Columns
                    .Where(c => !c.IsAutoIncrement)
                    .ToList();

                var columnNames = string.Join(", ", columns.Select(c => $"[{c.ColumnName}]"));
                var paramNames = string.Join(", ", columns.Select(c => $"@{c.ColumnName}"));
                var insertSql = $"INSERT INTO [{_tableName}] ({columnNames}) VALUES ({paramNames})";

                var batches = entities.Batch(options.BatchSize).ToList();
                result.BatchCount = batches.Count;

                using (var transaction = options.UseTransaction ? _connection.BeginTransaction() : null)
                {
                    try
                    {
                        using (var cmd = new SQLiteCommand(insertSql, _connection, transaction))
                        {
                            // Parametreleri önceden oluştur
                            foreach (var column in columns)
                            {
                                cmd.Parameters.Add($"@{column.ColumnName}", DbType.Object);
                            }

                            int batchIndex = 0;
                            foreach (var batch in batches)
                            {
                                foreach (var entity in batch)
                                {
                                    foreach (var column in columns)
                                    {
                                        var prop = typeof(T).GetProperty(column.ColumnName);
                                        var value = prop?.GetValue(entity);

                                        if (value is Guid guidValue)
                                            value = guidValue.ToString();
                                        else if (value != null && value.GetType().IsEnum)
                                            value = Convert.ToInt32(value);

                                        cmd.Parameters[$"@{column.ColumnName}"].Value = value ?? DBNull.Value;
                                    }

                                    cmd.ExecuteNonQuery();
                                    result.AffectedRows++;
                                }

                                batchIndex++;
                                options.ProgressCallback?.Invoke(batchIndex, result.BatchCount);
                            }
                        }

                        transaction?.Commit();
                        result.Success = true;
                    }
                    catch (Exception ex)
                    {
                        transaction?.Rollback();
                        result.Success = false;
                        result.ErrorMessage = ex.Message;

                        if (!options.ContinueOnError)
                            throw;
                    }
                }
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }
            finally
            {
                sw.Stop();
                result.ElapsedMilliseconds = sw.ElapsedMilliseconds;
            }

            return result;
        }

        /// <summary>
        /// Async bulk insert yapar
        /// </summary>
        public async Task<BulkOperationResult> ExecuteAsync(IEnumerable<T> entities, BulkOptions options = null, CancellationToken cancellationToken = default)
        {
            return await Task.Run(() => Execute(entities, options), cancellationToken);
        }
    }

    /// <summary>
    /// SQLite için connection pool desteği
    /// </summary>
    public class SqliteConnectionPool : IDisposable
    {
        private readonly ConnectionPool<SQLiteConnection> _pool;
        private readonly string _connectionString;

        public SqliteConnectionPool(string connectionString, int minPoolSize = 2, int maxPoolSize = 20)
        {
            _connectionString = connectionString;
            _pool = new ConnectionPool<SQLiteConnection>(
                () => new SQLiteConnection(connectionString),
                minPoolSize,
                maxPoolSize
            );
        }

        /// <summary>
        /// Havuzdan bağlantı alır
        /// </summary>
        public PooledConnection<SQLiteConnection> GetConnection()
        {
            return new PooledConnection<SQLiteConnection>(_pool);
        }

        /// <summary>
        /// Havuzdaki mevcut bağlantı sayısı
        /// </summary>
        public int CurrentPoolSize => _pool.CurrentPoolSize;

        /// <summary>
        /// Havuzda kullanılabilir bağlantı sayısı
        /// </summary>
        public int AvailableConnections => _pool.AvailableConnections;

        public void Dispose()
        {
            _pool?.Dispose();
        }
    }
}
