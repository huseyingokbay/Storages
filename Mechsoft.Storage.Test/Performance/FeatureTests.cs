using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mechsoft.Storage.Caching;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Attributes;
using System;
using System.IO;

namespace Mechsoft.Storage.Test.Features
{
    // Test Models
    public class Order : BaseEntity
    {
        public int Id { get; set; }
        public DateTime OrderDate { get; set; }
        public int CustomerId { get; set; }
        
        [ForeignTable("Customer", "CustomerId")]
        public Customer Customer { get; set; }
    }

    public class Customer : BaseEntity
    {
        public int Id { get; set; }
        public string Email { get; set; }
    }

    [TestClass]
    public class FeatureTests
    {
        private string _dbPath;

        [TestInitialize]
        public void Setup()
        {
            _dbPath = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid()}.db");
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (File.Exists(_dbPath))
                File.Delete(_dbPath);
        }

        [TestMethod]
        public void Transaction_Rollback_Works()
        {
            using (var manager = StorageManagerFactory.CreateSqlite<Customer>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();

                manager.BeginTransaction();
                
                manager.Insert(new Customer { Name = "Customer 1", Email = "c1@test.com" });
                
                // Rollback happens here
                manager.Rollback();

                var count = manager.Count();
                Assert.AreEqual(0, count);
            }
        }

        [TestMethod]
        public void Transaction_Commit_Works()
        {
            using (var manager = StorageManagerFactory.CreateSqlite<Customer>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();

                manager.BeginTransaction();
                
                manager.Insert(new Customer { Name = "Customer 1", Email = "c1@test.com" });
                
                manager.Commit();

                var count = manager.Count();
                Assert.AreEqual(1, count);
            }
        }

        [TestMethod]
        public void Caching_Works()
        {
            using (var manager = StorageManagerFactory.CreateSqlite<Customer>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();
                manager.SetCacheProvider(new MemoryCacheProvider());

                // Insert
                var c = new Customer { Name = "Cached Customer", Email = "cache@test.com" };
                object id = manager.Insert(c);
                int idInt = Convert.ToInt32(id);

                // GetById - should come from cache (set during insert) or DB
                var retrieved1 = manager.GetById(idInt);
                Assert.AreEqual("Cached Customer", retrieved1.Name);

                // Simulate DB change behind the scenes (bypass manager)
                // Note: since SQLite is file based and we have one connection, 
                // we can't easily change it without manager knowing if we use same connection.
                // But we are testing cache hit. We can inspect cache manually if we cast provider, 
                // but let's trust behaviors.
                
                // Let's modify directly via SQL command to bypass cache invalidation
                manager.ExecuteNonQuery($"UPDATE Customer SET Name = 'Changed DB' WHERE Id = {idInt}");
                
                // GetById should return OLD value from cache because we bypassed Update method
                var retrieved2 = manager.GetById(idInt);
                Assert.AreEqual("Cached Customer", retrieved2.Name); // Proves it came from cache

                // Now update via manager -> should invalidate cache
                retrieved2.Name = "Updated Manager";
                manager.Update(retrieved2);

                // Remove from cache explicitly just in case to force reload? 
                // No, Update should have removed it. Next GetById should fetch fresh.
                // Or if Update logic clears cache, GetById fetches fresh.
                
                // Let's check if Update worked on DB
                var retrieved3 = manager.GetById(idInt);
                Assert.AreEqual("Updated Manager", retrieved3.Name);
            }
        }

        [TestMethod]
        public void LazyLoading_Works()
        {
            // Setup related data
            int custId;
            using (var custManager = StorageManagerFactory.CreateSqlite<Customer>(_dbPath))
            {
                custManager.Connect();
                custManager.CreateTable();
                var c = new Customer { Name = "Linked Customer", Email = "link@test.com" };
                custId = Convert.ToInt32(custManager.Insert(c));
            }

            // Test loading
            using (var orderManager = StorageManagerFactory.CreateSqlite<Order>(_dbPath))
            {
                orderManager.Connect();
                orderManager.CreateTable();

                var o = new Order { Name = "Order 1", OrderDate = DateTime.Now, CustomerId = custId };
                orderManager.Insert(o);

                var loadedOrder = orderManager.GetById(1); // Assuming ID 1
                Assert.IsNotNull(loadedOrder);
                Assert.IsNull(loadedOrder.Customer); // Not loaded yet

                // Explicit load
                var customer = orderManager.LoadRelated(loadedOrder, x => x.Customer);
                
                Assert.IsNotNull(customer);
                Assert.AreEqual("Linked Customer", customer.Name);
                Assert.IsNotNull(loadedOrder.Customer); // Should be set on entity
                Assert.AreEqual("Linked Customer", loadedOrder.Customer.Name);
            }
        }
    }
}
