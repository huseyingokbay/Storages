using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Mechsoft.Storage.Interfaces;
using Mechsoft.Storage.Models;

namespace Mechsoft.Storage.Performance
{
    /// <summary>
    /// StorageManager için performans extension metotları
    /// </summary>
    public static class PerformanceExtensions
    {
        #region Async Extensions for StorageManager

        /// <summary>
        /// Async olarak bağlantı açar
        /// </summary>
        public static Task ConnectAsync<T>(this StorageManager<T> manager, CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.Connect(), cancellationToken);
        }

        /// <summary>
        /// Async olarak kayıt ekler
        /// </summary>
        public static Task<object> InsertAsync<T>(this StorageManager<T> manager, T entity, CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.Insert(entity), cancellationToken);
        }

        /// <summary>
        /// Async olarak toplu kayıt ekler
        /// </summary>
        public static Task InsertBulkAsync<T>(this StorageManager<T> manager, IEnumerable<T> entities, CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.InsertBulk(entities), cancellationToken);
        }

        /// <summary>
        /// Async olarak kaydı günceller
        /// </summary>
        public static Task<bool> UpdateAsync<T>(this StorageManager<T> manager, T entity, CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.Update(entity), cancellationToken);
        }

        /// <summary>
        /// Async olarak kaydı siler
        /// </summary>
        public static Task<bool> DeleteAsync<T>(this StorageManager<T> manager, object id, CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.Delete(id), cancellationToken);
        }

        /// <summary>
        /// Async olarak ID'ye göre kayıt getirir
        /// </summary>
        public static Task<T> GetByIdAsync<T>(this StorageManager<T> manager, object id, CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.GetById(id), cancellationToken);
        }

        /// <summary>
        /// Async olarak tüm kayıtları getirir
        /// </summary>
        public static Task<IEnumerable<T>> GetAllAsync<T>(this StorageManager<T> manager, CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.GetAll(), cancellationToken);
        }

        /// <summary>
        /// Async olarak koşula göre kayıtları getirir
        /// </summary>
        public static Task<IEnumerable<T>> FindAsync<T>(this StorageManager<T> manager, Expression<Func<T, bool>> predicate, CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.Find(predicate), cancellationToken);
        }

        /// <summary>
        /// Async olarak kayıt sayısını döndürür
        /// </summary>
        public static Task<long> CountAsync<T>(this StorageManager<T> manager, CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.Count(), cancellationToken);
        }

        #endregion

        #region Bulk Operations with Options

        /// <summary>
        /// Gelişmiş seçeneklerle toplu kayıt ekler
        /// </summary>
        public static BulkOperationResult InsertBulkWithOptions<T>(
            this StorageManager<T> manager,
            IEnumerable<T> entities,
            BulkOptions options = null) where T : BaseEntity, new()
        {
            options = options ?? new BulkOptions();
            var result = new BulkOperationResult();
            var sw = Stopwatch.StartNew();

            try
            {
                var batches = entities.Batch(options.BatchSize).ToList();
                result.BatchCount = batches.Count;

                int batchIndex = 0;
                foreach (var batch in batches)
                {
                    try
                    {
                        manager.InsertBulk(batch);
                        result.AffectedRows += batch.Count;
                    }
                    catch (Exception ex)
                    {
                        if (!options.ContinueOnError)
                        {
                            result.Success = false;
                            result.ErrorMessage = ex.Message;
                            throw;
                        }
                    }

                    batchIndex++;
                    options.ProgressCallback?.Invoke(batchIndex, result.BatchCount);
                }

                result.Success = true;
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
        /// Gelişmiş seçeneklerle async toplu kayıt ekler
        /// </summary>
        public static Task<BulkOperationResult> InsertBulkWithOptionsAsync<T>(
            this StorageManager<T> manager,
            IEnumerable<T> entities,
            BulkOptions options = null,
            CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.InsertBulkWithOptions(entities, options), cancellationToken);
        }

        #endregion

        #region Parallel Operations

        /// <summary>
        /// Paralel olarak kayıtları işler
        /// </summary>
        public static ParallelOperationResult ProcessInParallel<T>(
            this StorageManager<T> manager,
            IEnumerable<T> entities,
            Action<T, StorageManager<T>> operation,
            int maxDegreeOfParallelism = 4) where T : BaseEntity, new()
        {
            var result = new ParallelOperationResult();
            var sw = Stopwatch.StartNew();

            var options = new ParallelOptions
            {
                MaxDegreeOfParallelism = maxDegreeOfParallelism
            };

            try
            {
                Parallel.ForEach(entities, options, entity =>
                {
                    try
                    {
                        operation(entity, manager);
                        Interlocked.Increment(ref result._successCount);
                    }
                    catch
                    {
                        Interlocked.Increment(ref result._failureCount);
                    }
                });

                result.Success = result.FailureCount == 0;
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

        #endregion

        #region Query Performance

        /// <summary>
        /// Sayfalama ile kayıtları getirir
        /// </summary>
        public static PagedResult<T> GetPaged<T>(
            this StorageManager<T> manager,
            int pageNumber,
            int pageSize,
            Expression<Func<T, bool>> predicate = null) where T : BaseEntity, new()
        {
            var allData = predicate != null
                ? manager.Find(predicate)
                : manager.GetAll();

            var totalCount = allData.Count();
            var items = allData
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            return new PagedResult<T>
            {
                Items = items,
                PageNumber = pageNumber,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
            };
        }

        /// <summary>
        /// Async sayfalama ile kayıtları getirir
        /// </summary>
        public static Task<PagedResult<T>> GetPagedAsync<T>(
            this StorageManager<T> manager,
            int pageNumber,
            int pageSize,
            Expression<Func<T, bool>> predicate = null,
            CancellationToken cancellationToken = default) where T : BaseEntity, new()
        {
            return Task.Run(() => manager.GetPaged(pageNumber, pageSize, predicate), cancellationToken);
        }

        #endregion

        #region Batch Operations

        /// <summary>
        /// Batch işlem başlatır
        /// </summary>
        public static BatchOperation<T> BeginBatch<T>(this StorageManager<T> manager, string tableName = null) where T : BaseEntity, new()
        {
            return new BatchOperation<T>(manager.Provider, tableName ?? typeof(T).Name);
        }

        #endregion
    }

    /// <summary>
    /// Paralel işlem sonucu
    /// </summary>
    public class ParallelOperationResult
    {
        internal int _successCount;
        internal int _failureCount;

        public bool Success { get; set; }
        public int SuccessCount => _successCount;
        public int FailureCount => _failureCount;
        public int TotalCount => _successCount + _failureCount;
        public long ElapsedMilliseconds { get; set; }
        public string ErrorMessage { get; set; }
    }

    /// <summary>
    /// Sayfalanmış sonuç
    /// </summary>
    /// <typeparam name="T">Entity tipi</typeparam>
    public class PagedResult<T>
    {
        /// <summary>
        /// Sayfa içeriği
        /// </summary>
        public IList<T> Items { get; set; }

        /// <summary>
        /// Sayfa numarası (1'den başlar)
        /// </summary>
        public int PageNumber { get; set; }

        /// <summary>
        /// Sayfa boyutu
        /// </summary>
        public int PageSize { get; set; }

        /// <summary>
        /// Toplam kayıt sayısı
        /// </summary>
        public int TotalCount { get; set; }

        /// <summary>
        /// Toplam sayfa sayısı
        /// </summary>
        public int TotalPages { get; set; }

        /// <summary>
        /// Önceki sayfa var mı?
        /// </summary>
        public bool HasPreviousPage => PageNumber > 1;

        /// <summary>
        /// Sonraki sayfa var mı?
        /// </summary>
        public bool HasNextPage => PageNumber < TotalPages;
    }
}
