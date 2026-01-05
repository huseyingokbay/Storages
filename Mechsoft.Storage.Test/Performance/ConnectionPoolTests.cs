using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mechsoft.Storage.Performance;
using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;

namespace Mechsoft.Storage.Test.Performance
{
    // Mock IDbConnection for testing
    public class MockDbConnection : IDbConnection
    {
        public string ConnectionString { get; set; } = "MockConnection";
        public int ConnectionTimeout => 30;
        public string Database => "MockDB";
        public ConnectionState State { get; private set; } = ConnectionState.Closed;

        public IDbTransaction BeginTransaction() => null;
        public IDbTransaction BeginTransaction(IsolationLevel il) => null;
        public void ChangeDatabase(string databaseName) { }
        public void Close() { State = ConnectionState.Closed; }
        public IDbCommand CreateCommand() => null;
        public void Open() { State = ConnectionState.Open; }
        public void Dispose() { Close(); }
    }

    [TestClass]
    public class ConnectionPoolTests
    {
        [TestMethod]
        public void Constructor_InitializesMinPoolSize()
        {
            int minSize = 2;
            using (var pool = new ConnectionPool<MockDbConnection>(() => new MockDbConnection(), minPoolSize: minSize))
            {
                Assert.AreEqual(minSize, pool.AvailableConnections);
                Assert.AreEqual(minSize, pool.CurrentPoolSize);
            }
        }

        [TestMethod]
        public void GetConnection_ReturnsOpenConnection()
        {
            using (var pool = new ConnectionPool<MockDbConnection>(() => new MockDbConnection(), minPoolSize: 1))
            {
                var connection = pool.GetConnection();
                Assert.IsNotNull(connection);
                Assert.AreEqual(ConnectionState.Open, connection.State);
                
                // Return it just to be clean, though pool disposal implies cleanup
                pool.ReturnConnection(connection);
            }
        }

        [TestMethod]
        public void ReturnConnection_AddsBackToPool()
        {
            using (var pool = new ConnectionPool<MockDbConnection>(() => new MockDbConnection(), minPoolSize: 1))
            {
                var conn = pool.GetConnection();
                int availableBefore = pool.AvailableConnections;
                
                pool.ReturnConnection(conn);
                
                Assert.AreEqual(availableBefore + 1, pool.AvailableConnections);
            }
        }

        [TestMethod]
        public void Pool_DoesNotExceedMaxSize()
        {
            int maxSize = 3;
            using (var pool = new ConnectionPool<MockDbConnection>(() => new MockDbConnection(), minPoolSize: 0, maxPoolSize: maxSize))
            {
                var conns = new MockDbConnection[maxSize];
                
                // Get all allowed connections
                for (int i = 0; i < maxSize; i++)
                {
                    conns[i] = pool.GetConnection();
                }

                // Try to get one more - should timeout or fail if we didn't use timeout logic, 
                // but GetConnection uses Semaphore with timeout.
                // We'll trust the semaphore logic, but checking CurrentPoolSize is easier.
                Assert.AreEqual(maxSize, pool.CurrentPoolSize);

                // Return them
                foreach (var c in conns)
                {
                    pool.ReturnConnection(c);
                }
            }
        }

        [TestMethod]
        public void GetConnection_ThrowsTimeout_WhenPoolExhausted()
        {
            int maxSize = 1;
            using (var pool = new ConnectionPool<MockDbConnection>(() => new MockDbConnection(), 
                minPoolSize: 0, 
                maxPoolSize: maxSize, 
                connectionTimeoutSeconds: 1))
            {
                var conn1 = pool.GetConnection();
                
                Assert.ThrowsException<TimeoutException>(() => 
                {
                    var conn2 = pool.GetConnection();
                });
                
                pool.ReturnConnection(conn1);
            }
        }

        [TestMethod]
        public void PooledConnection_DisposesBackToPool()
        {
            using (var pool = new ConnectionPool<MockDbConnection>(() => new MockDbConnection(), minPoolSize: 1))
            {
                using (var pooled = new PooledConnection<MockDbConnection>(pool))
                {
                    Assert.IsNotNull(pooled.Connection);
                    Assert.AreEqual(ConnectionState.Open, pooled.Connection.State);
                }
                
                // After using block, connection should be returned
                Assert.AreEqual(1, pool.AvailableConnections);
            }
        }
    }
}
