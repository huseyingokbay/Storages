using System;
using System.Collections.Concurrent;
using System.Data;
using System.Threading;

namespace Mechsoft.Storage.Performance
{
    /// <summary>
    /// Generic connection pool implementasyonu.
    /// Veritabanı bağlantılarını yeniden kullanarak performansı artırır.
    /// </summary>
    /// <typeparam name="TConnection">Bağlantı tipi (IDbConnection implement etmeli)</typeparam>
    public class ConnectionPool<TConnection> : IDisposable where TConnection : class, IDbConnection
    {
        private readonly ConcurrentBag<TConnection> _connections;
        private readonly Func<TConnection> _connectionFactory;
        private readonly int _maxPoolSize;
        private readonly int _minPoolSize;
        private readonly TimeSpan _connectionTimeout;
        private int _currentPoolSize;
        private bool _isDisposed;
        private readonly object _lockObj = new object();
        private readonly SemaphoreSlim _semaphore;

        /// <summary>
        /// Havuzdaki mevcut bağlantı sayısı
        /// </summary>
        public int CurrentPoolSize => _currentPoolSize;

        /// <summary>
        /// Havuzda kullanılabilir bağlantı sayısı
        /// </summary>
        public int AvailableConnections => _connections.Count;

        /// <summary>
        /// Connection pool oluşturur
        /// </summary>
        /// <param name="connectionFactory">Yeni bağlantı oluşturan factory fonksiyonu</param>
        /// <param name="minPoolSize">Minimum havuz boyutu (varsayılan: 2)</param>
        /// <param name="maxPoolSize">Maximum havuz boyutu (varsayılan: 20)</param>
        /// <param name="connectionTimeoutSeconds">Bağlantı bekleme süresi (varsayılan: 30 saniye)</param>
        public ConnectionPool(
            Func<TConnection> connectionFactory,
            int minPoolSize = 2,
            int maxPoolSize = 20,
            int connectionTimeoutSeconds = 30)
        {
            _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
            _minPoolSize = Math.Max(0, minPoolSize);
            _maxPoolSize = Math.Max(_minPoolSize, maxPoolSize);
            _connectionTimeout = TimeSpan.FromSeconds(connectionTimeoutSeconds);
            _connections = new ConcurrentBag<TConnection>();
            _semaphore = new SemaphoreSlim(_maxPoolSize, _maxPoolSize);

            // Minimum bağlantıları oluştur
            InitializePool();
        }

        /// <summary>
        /// Havuzu minimum boyutla başlatır
        /// </summary>
        private void InitializePool()
        {
            for (int i = 0; i < _minPoolSize; i++)
            {
                var connection = CreateNewConnection();
                if (connection != null)
                {
                    _connections.Add(connection);
                }
            }
        }

        /// <summary>
        /// Yeni bağlantı oluşturur ve açar
        /// </summary>
        private TConnection CreateNewConnection()
        {
            lock (_lockObj)
            {
                if (_currentPoolSize >= _maxPoolSize)
                    return null;

                var connection = _connectionFactory();
                if (connection != null)
                {
                    if (connection.State != ConnectionState.Open)
                    {
                        connection.Open();
                    }
                    Interlocked.Increment(ref _currentPoolSize);
                }
                return connection;
            }
        }

        /// <summary>
        /// Havuzdan bir bağlantı alır
        /// </summary>
        /// <returns>Kullanılabilir bağlantı</returns>
        public TConnection GetConnection()
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(ConnectionPool<TConnection>));

            // Semaphore ile bekleme
            if (!_semaphore.Wait(_connectionTimeout))
            {
                throw new TimeoutException($"Bağlantı havuzundan bağlantı alınamadı. Timeout: {_connectionTimeout.TotalSeconds} saniye");
            }

            // Havuzdan bağlantı almayı dene
            if (_connections.TryTake(out var connection))
            {
                // Bağlantının geçerli olup olmadığını kontrol et
                if (IsConnectionValid(connection))
                {
                    return connection;
                }
                else
                {
                    // Geçersiz bağlantıyı kapat ve yeni oluştur
                    CloseConnection(connection);
                    Interlocked.Decrement(ref _currentPoolSize);
                }
            }

            // Yeni bağlantı oluştur
            var newConnection = CreateNewConnection();
            if (newConnection == null)
            {
                _semaphore.Release();
                throw new InvalidOperationException("Yeni bağlantı oluşturulamadı.");
            }

            return newConnection;
        }

        /// <summary>
        /// Bağlantının geçerli olup olmadığını kontrol eder
        /// </summary>
        private bool IsConnectionValid(TConnection connection)
        {
            if (connection == null)
                return false;

            try
            {
                if (connection.State == ConnectionState.Closed ||
                    connection.State == ConnectionState.Broken)
                {
                    // Yeniden açmayı dene
                    connection.Open();
                }
                return connection.State == ConnectionState.Open;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Bağlantıyı havuza geri verir
        /// </summary>
        /// <param name="connection">Geri verilecek bağlantı</param>
        public void ReturnConnection(TConnection connection)
        {
            if (_isDisposed)
            {
                CloseConnection(connection);
                return;
            }

            if (connection == null)
            {
                _semaphore.Release();
                return;
            }

            // Bağlantı geçerliyse havuza ekle
            if (IsConnectionValid(connection))
            {
                _connections.Add(connection);
            }
            else
            {
                CloseConnection(connection);
                Interlocked.Decrement(ref _currentPoolSize);
            }

            _semaphore.Release();
        }

        /// <summary>
        /// Bağlantıyı kapatır
        /// </summary>
        private void CloseConnection(TConnection connection)
        {
            try
            {
                if (connection?.State != ConnectionState.Closed)
                {
                    connection?.Close();
                }
                (connection as IDisposable)?.Dispose();
            }
            catch
            {
                // Kapatma hatalarını yoksay
            }
        }

        /// <summary>
        /// Havuzu temizler ve tüm bağlantıları kapatır
        /// </summary>
        public void Clear()
        {
            while (_connections.TryTake(out var connection))
            {
                CloseConnection(connection);
                Interlocked.Decrement(ref _currentPoolSize);
            }
        }

        /// <summary>
        /// Kaynakları serbest bırakır
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            Clear();
            _semaphore?.Dispose();
        }
    }

    /// <summary>
    /// Connection pool'dan alınan bağlantıyı otomatik geri veren wrapper
    /// </summary>
    /// <typeparam name="TConnection">Bağlantı tipi</typeparam>
    public class PooledConnection<TConnection> : IDisposable where TConnection : class, IDbConnection
    {
        private readonly ConnectionPool<TConnection> _pool;
        private TConnection _connection;
        private bool _isDisposed;

        /// <summary>
        /// Gerçek bağlantı
        /// </summary>
        public TConnection Connection => _connection;

        /// <summary>
        /// Pooled connection oluşturur
        /// </summary>
        public PooledConnection(ConnectionPool<TConnection> pool)
        {
            _pool = pool ?? throw new ArgumentNullException(nameof(pool));
            _connection = _pool.GetConnection();
        }

        /// <summary>
        /// Bağlantıyı havuza geri verir
        /// </summary>
        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _pool.ReturnConnection(_connection);
            _connection = null;
        }
    }
}
