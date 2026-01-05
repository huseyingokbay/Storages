using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Mechsoft.Storage.Interfaces;

namespace Mechsoft.Storage.Performance
{
    /// <summary>
    /// Batch işlem türleri
    /// </summary>
    public enum BatchOperationType
    {
        Insert,
        Update,
        Delete
    }

    /// <summary>
    /// Batch işlem öğesi
    /// </summary>
    /// <typeparam name="T">Entity tipi</typeparam>
    public class BatchItem<T> where T : class, new()
    {
        public BatchOperationType OperationType { get; set; }
        public T Entity { get; set; }
        public object Id { get; set; }
    }

    /// <summary>
    /// Generic batch işlem implementasyonu
    /// </summary>
    /// <typeparam name="T">Entity tipi</typeparam>
    public class BatchOperation<T> : IBatchOperation<T> where T : class, new()
    {
        private readonly List<BatchItem<T>> _items;
        private readonly IStorageProvider<T> _provider;
        private readonly string _tableName;
        private bool _isDisposed;

        /// <summary>
        /// Batch'teki işlem sayısı
        /// </summary>
        public int Count => _items.Count;

        /// <summary>
        /// Batch operation oluşturur
        /// </summary>
        public BatchOperation(IStorageProvider<T> provider, string tableName)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            _tableName = tableName ?? throw new ArgumentNullException(nameof(tableName));
            _items = new List<BatchItem<T>>();
        }

        /// <summary>
        /// Batch'e insert ekler
        /// </summary>
        public IBatchOperation<T> Insert(T entity)
        {
            if (entity == null)
                throw new ArgumentNullException(nameof(entity));

            _items.Add(new BatchItem<T>
            {
                OperationType = BatchOperationType.Insert,
                Entity = entity
            });

            return this;
        }

        /// <summary>
        /// Batch'e update ekler
        /// </summary>
        public IBatchOperation<T> Update(T entity)
        {
            if (entity == null)
                throw new ArgumentNullException(nameof(entity));

            _items.Add(new BatchItem<T>
            {
                OperationType = BatchOperationType.Update,
                Entity = entity
            });

            return this;
        }

        /// <summary>
        /// Batch'e delete ekler
        /// </summary>
        public IBatchOperation<T> Delete(object id)
        {
            if (id == null)
                throw new ArgumentNullException(nameof(id));

            _items.Add(new BatchItem<T>
            {
                OperationType = BatchOperationType.Delete,
                Id = id
            });

            return this;
        }

        /// <summary>
        /// Batch'i çalıştırır
        /// </summary>
        public int Execute()
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(BatchOperation<T>));

            int affectedRows = 0;

            // İşlemleri grupla
            var inserts = new List<T>();
            var updates = new List<T>();
            var deletes = new List<object>();

            foreach (var item in _items)
            {
                switch (item.OperationType)
                {
                    case BatchOperationType.Insert:
                        inserts.Add(item.Entity);
                        break;
                    case BatchOperationType.Update:
                        updates.Add(item.Entity);
                        break;
                    case BatchOperationType.Delete:
                        deletes.Add(item.Id);
                        break;
                }
            }

            // Bulk insert
            if (inserts.Count > 0)
            {
                _provider.InsertBulk(_tableName, inserts);
                affectedRows += inserts.Count;
            }

            // Updates
            foreach (var entity in updates)
            {
                if (_provider.Update(_tableName, entity))
                    affectedRows++;
            }

            // Deletes
            foreach (var id in deletes)
            {
                if (_provider.Delete(_tableName, id))
                    affectedRows++;
            }

            return affectedRows;
        }

        /// <summary>
        /// Batch'i asenkron çalıştırır
        /// </summary>
        public Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
        {
            // Async provider varsa kullan, yoksa sync çalıştır
            return Task.Run(() => Execute(), cancellationToken);
        }

        /// <summary>
        /// Kaynakları serbest bırakır
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _items.Clear();
        }
    }

    /// <summary>
    /// Transaction destekli batch işlem
    /// </summary>
    /// <typeparam name="T">Entity tipi</typeparam>
    /// <typeparam name="TConnection">Bağlantı tipi</typeparam>
    public class TransactionalBatchOperation<T, TConnection> : IBatchOperation<T>
        where T : class, new()
        where TConnection : class, IDbConnection
    {
        private readonly List<BatchItem<T>> _items;
        private readonly Func<TConnection> _connectionFactory;
        private readonly Func<TConnection, string, T, object> _insertFunc;
        private readonly Func<TConnection, string, T, bool> _updateFunc;
        private readonly Func<TConnection, string, object, bool> _deleteFunc;
        private readonly string _tableName;
        private bool _isDisposed;

        public int Count => _items.Count;

        public TransactionalBatchOperation(
            Func<TConnection> connectionFactory,
            string tableName,
            Func<TConnection, string, T, object> insertFunc,
            Func<TConnection, string, T, bool> updateFunc,
            Func<TConnection, string, object, bool> deleteFunc)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
            _tableName = tableName ?? throw new ArgumentNullException(nameof(tableName));
            _insertFunc = insertFunc ?? throw new ArgumentNullException(nameof(insertFunc));
            _updateFunc = updateFunc ?? throw new ArgumentNullException(nameof(updateFunc));
            _deleteFunc = deleteFunc ?? throw new ArgumentNullException(nameof(deleteFunc));
            _items = new List<BatchItem<T>>();
        }

        public IBatchOperation<T> Insert(T entity)
        {
            if (entity == null)
                throw new ArgumentNullException(nameof(entity));

            _items.Add(new BatchItem<T>
            {
                OperationType = BatchOperationType.Insert,
                Entity = entity
            });

            return this;
        }

        public IBatchOperation<T> Update(T entity)
        {
            if (entity == null)
                throw new ArgumentNullException(nameof(entity));

            _items.Add(new BatchItem<T>
            {
                OperationType = BatchOperationType.Update,
                Entity = entity
            });

            return this;
        }

        public IBatchOperation<T> Delete(object id)
        {
            if (id == null)
                throw new ArgumentNullException(nameof(id));

            _items.Add(new BatchItem<T>
            {
                OperationType = BatchOperationType.Delete,
                Id = id
            });

            return this;
        }

        public int Execute()
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(TransactionalBatchOperation<T, TConnection>));

            int affectedRows = 0;

            using (var connection = _connectionFactory())
            {
                if (connection.State != ConnectionState.Open)
                    connection.Open();

                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        foreach (var item in _items)
                        {
                            switch (item.OperationType)
                            {
                                case BatchOperationType.Insert:
                                    _insertFunc(connection, _tableName, item.Entity);
                                    affectedRows++;
                                    break;

                                case BatchOperationType.Update:
                                    if (_updateFunc(connection, _tableName, item.Entity))
                                        affectedRows++;
                                    break;

                                case BatchOperationType.Delete:
                                    if (_deleteFunc(connection, _tableName, item.Id))
                                        affectedRows++;
                                    break;
                            }
                        }

                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }

            return affectedRows;
        }

        public Task<int> ExecuteAsync(CancellationToken cancellationToken = default)
        {
            return Task.Run(() => Execute(), cancellationToken);
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _items.Clear();
        }
    }
}
