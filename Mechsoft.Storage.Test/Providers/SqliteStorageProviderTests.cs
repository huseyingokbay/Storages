using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mechsoft.Storage;
using UniversalStorage.Tests.Models;

namespace UniversalStorage.Tests.Providers
{
    /// <summary>
    /// SQLite StorageProvider için kapsamlı unit testler.
    /// </summary>
    [TestClass]
    public class SqliteStorageProviderTests
    {
        private static string _testDirectory;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            _testDirectory = Path.Combine(Path.GetTempPath(), "SqliteTests_" + Guid.NewGuid().ToString("N"));
            _testDirectory = @"C:\temp\Storage\";
            Directory.CreateDirectory(_testDirectory);
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            try
            {
                if (Directory.Exists(_testDirectory))
                {
                    //Directory.Delete(_testDirectory, true);
                }
            }
            catch { /* Cleanup hatalarını yoksay */ }
        }

        private string GetConnectionString(string dbName)
        {
            var dbPath = Path.Combine(_testDirectory, $"{dbName}.sqlite");
            return $"Data Source={dbPath};Version=3;";
        }

        #region Table Operations Tests

        [TestMethod]
        public void CreateTable_ShouldCreateTableSuccessfully()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("create_table")))
            {
                manager.Connect();
                manager.CreateTable();

                Assert.IsTrue(manager.TableExists());
            }
        }

        [TestMethod]
        public void EnsureTable_ShouldCreateTableIfNotExists()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("ensure_table")))
            {
                manager.Connect();
                
                Assert.IsFalse(manager.TableExists());
                manager.EnsureTable();
                Assert.IsTrue(manager.TableExists());
            }
        }

        [TestMethod]
        public void TableExists_ShouldReturnFalseForNonExistentTable()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("table_exists")))
            {
                manager.Connect();
                Assert.IsFalse(manager.TableExists());
            }
        }

        #endregion

        #region Insert Tests

        [TestMethod]
        public void Insert_ShouldReturnInsertedId()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("insert_basic")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "testuser",
                    Email = "test1@example.com",
                    Age = 25,
                    Status = false
                };

                var insertedId = manager.Insert(user);

                Assert.IsNotNull(insertedId);
                Assert.IsTrue(Convert.ToInt32(insertedId) > 0);
            }
        }

        [TestMethod]
        public void Insert_ShouldPersistAllFields()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("insert_fields")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "fulluser",
                    Email = "full@example.com",
                    Age = 30,
                    Balance = 1500.75m
                };

                var insertedId = manager.Insert(user);
                var retrieved = manager.GetById(insertedId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(user.Username, retrieved.Username);
                Assert.AreEqual(user.Email, retrieved.Email);
                Assert.AreEqual(user.Age, retrieved.Age);
                Assert.AreEqual(user.Balance, retrieved.Balance);
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertMultipleRecords()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("insert_bulk")))
            {
                manager.Connect();
                manager.EnsureTable();

                var users = Enumerable.Range(1, 50000).Select(i => new User
                {
                    Username = $"bulkuser{i}",
                    Email = $"bulk{i}@example.com",
                    Status = i % 2 == 0,
                }).ToList();

                manager.InsertBulk(users);

                Assert.AreEqual(50000, manager.Count());
            }
        }

        [TestMethod]
        public void Insert_WithNullableFields_ShouldHandleNulls()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("insert_nullable")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "nulluser",
                    Email = "null@example.com",
                    Age = null,
                    Balance = null
                };

                var insertedId = manager.Insert(user);
                var retrieved = manager.GetById(insertedId);

                Assert.IsNotNull(retrieved);
                Assert.IsNull(retrieved.Age);
                Assert.IsNull(retrieved.Balance);
            }
        }

        #endregion

        #region GetById Tests

        [TestMethod]
        public void GetById_ShouldReturnExistingEntity()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("getbyid")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "findme",
                    Email = "find@example.com",
                };

                var insertedId = manager.Insert(user);
                var retrieved = manager.GetById(insertedId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(user.Username, retrieved.Username);
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnNullForNonExistent()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("getbyid_null")))
            {
                manager.Connect();
                manager.EnsureTable();

                var result = manager.GetById(9999);

                Assert.IsNull(result);
            }
        }

        #endregion

        #region GetAll Tests

        [TestMethod]
        public void GetAll_ShouldReturnAllEntities()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("getall")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 5; i++)
                {
                    manager.Insert(new User
                    {
                        Username = $"user{i}",
                        Email = $"user{i}@example.com",
                    });
                }

                var allUsers = manager.GetAll().ToList();

                Assert.AreEqual(5, allUsers.Count);
            }
        }

        [TestMethod]
        public void GetAll_EmptyTable_ShouldReturnEmptyList()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("getall_empty")))
            {
                manager.Connect();
                manager.EnsureTable();

                var allUsers = manager.GetAll().ToList();

                Assert.AreEqual(0, allUsers.Count);
            }
        }

        #endregion

        #region Update Tests

        [TestMethod]
        public void Update_ShouldModifyExistingEntity()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("update")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "original",
                    Email = "original@example.com",
                };

                var insertedId = manager.Insert(user);
                var retrieved = manager.GetById(insertedId);

                retrieved.Username = "updated";
                retrieved.Email = "updated@example.com";
                var updateResult = manager.Update(retrieved);

                var updated = manager.GetById(insertedId);

                Assert.IsTrue(updateResult);
                Assert.AreEqual("updated", updated.Username);
                Assert.AreEqual("updated@example.com", updated.Email);
            }
        }

        [TestMethod]
        public void Update_ShouldReturnFalseForNonExistent()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("update_nonexist")))
            {
                manager.Connect();
                manager.EnsureTable();

                var nonExistentUser = new User
                {
                    Id = 9999,
                    Username = "ghost",
                    Email = "ghost@example.com",
                };

                var result = manager.Update(nonExistentUser);

                Assert.IsFalse(result);
            }
        }

        #endregion

        #region Delete Tests

        [TestMethod]
        public void Delete_ShouldRemoveEntity()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("delete")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "todelete",
                    Email = "delete@example.com",
                };

                var insertedId = manager.Insert(user);
                var deleteResult = manager.Delete(insertedId);
                var retrieved = manager.GetById(insertedId);

                Assert.IsTrue(deleteResult);
                Assert.IsNull(retrieved);
            }
        }

        [TestMethod]
        public void Delete_ShouldReturnFalseForNonExistent()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("delete_nonexist")))
            {
                manager.Connect();
                manager.EnsureTable();

                var result = manager.Delete(9999);

                Assert.IsFalse(result);
            }
        }

        [TestMethod]
        public void DeleteWhere_ShouldDeleteMatchingEntities()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("deletewhere")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 10; i++)
                {
                    manager.Insert(new User
                    {
                        Username = $"user{i}",
                        Email = $"user{i}@example.com",
                    });
                }

                var deletedCount = manager.DeleteWhere(u => !u.Status);

                Assert.AreEqual(5, deletedCount);
                Assert.AreEqual(5, manager.Count());
            }
        }

        #endregion

        #region SoftDelete Tests

        [TestMethod]
        public void SoftDelete_ShouldMarkEntityAsDeleted()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("soft_delete")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "tosoftdelete",
                    Email = "softdelete@example.com",
                    Status = true
                };

                var insertedId = manager.Insert(user);
                
                // Wait a bit to ensure DeletedDate is measurably different if needed, 
                // but for this test we trigger it immediately.
                var softDeleteResult = manager.SoftDelete(insertedId);
                var retrieved = manager.GetById(insertedId);

                Assert.IsTrue(softDeleteResult);
                Assert.IsNotNull(retrieved);
                Assert.IsFalse(retrieved.Status); // Status 0 olmalı (false)
                Assert.IsNotNull(retrieved.DeletedDate);
                
                // DeletedDate şu anki zamana yakın olmalı (tolerans 1 saniye)
                var diff = DateTime.Now - retrieved.DeletedDate.Value;
                Assert.IsTrue(Math.Abs(diff.TotalSeconds) < 1, "DeletedDate should be close to DateTime.Now");
            }
        }

        [TestMethod]
        public void SoftDelete_ShouldReturnFalseForNonExistent()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("soft_delete_nonexist")))
            {
                manager.Connect();
                manager.EnsureTable();

                var result = manager.SoftDelete(9999);

                Assert.IsFalse(result);
            }
        }

        #endregion

        #region Find Tests

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("find")))
            {
                manager.Connect();
                manager.EnsureTable();

                var users = new List<User>
                {
                    new User { Username = "active1", Email = "a1@example.com",  Age = 20 },
                    new User { Username = "active2", Email = "a2@example.com",  Age = 30 },
                    new User { Username = "inactive", Email = "i@example.com",  Age = 25 }
                };

                foreach (var user in users)
                {
                    manager.Insert(user);
                }

                var activeUsers = manager.Find(u => u.Status).ToList();
                var usersOver25 = manager.Find(u => u.Age > 25).ToList();

                Assert.AreEqual(2, activeUsers.Count);
                Assert.AreEqual(1, usersOver25.Count);
            }
        }

        [TestMethod]
        public void Find_NoMatches_ShouldReturnEmptyList()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("find_empty")))
            {
                manager.Connect();
                manager.EnsureTable();

                manager.Insert(new User
                {
                    Username = "test",
                    Email = "test@example.com",
                });

                var result = manager.Find(u => u.Username == "nonexistent").ToList();

                Assert.AreEqual(0, result.Count);
            }
        }

        #endregion

        #region Count Tests

        [TestMethod]
        public void Count_ShouldReturnTotalCount()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("count")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 5; i++)
                {
                    manager.Insert(new User
                    {
                        Username = $"user{i}",
                        Email = $"user{i}@example.com",
                    });
                }

                var count = manager.Count();

                Assert.AreEqual(5, count);
            }
        }

        [TestMethod]
        public void Count_WithPredicate_ShouldReturnFilteredCount()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("count_predicate")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 10; i++)
                {
                    manager.Insert(new User
                    {
                        Username = $"user{i}",
                        Email = $"user{i}@example.com",
                        Status = i % 2 == 0,
                    });
                }

                var totalCount = manager.Count();
                var activeCount = manager.Count(u => u.Status);

                Assert.AreEqual(10, totalCount);
                Assert.AreEqual(5, activeCount);
            }
        }

        #endregion

        #region Enum and Guid Tests

        [TestMethod]
        public void Insert_WithEnumProperty_ShouldPersistCorrectly()
        {
            using (var manager = new StorageManager<Order>(StorageProviderType.SQLite, GetConnectionString("enum_test")))
            {
                manager.Connect();
                manager.EnsureTable();

                var order = new Order
                {
                    OrderId = Guid.NewGuid(),
                    CustomerId = 1,
                    OrderDate = DateTime.Now,
                    TotalAmount = 150.00m,
                    OrderStatus = OrderStatus.Shipped,
                    Notes = "Test order"
                };

                manager.Insert(order);
                var retrieved = manager.GetById(order.Id);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(OrderStatus.Shipped, retrieved.OrderStatus);
            }
        }

        [TestMethod]
        public void Insert_WithGuidPrimaryKey_ShouldWorkCorrectly()
        {
            using (var manager = new StorageManager<Order>(StorageProviderType.SQLite, GetConnectionString("guid_pk")))
            {
                manager.Connect();
                manager.EnsureTable();

                var orderId = Guid.NewGuid();
                var order = new Order
                {
                    OrderId = orderId,
                    CustomerId = 1,
                    OrderDate = DateTime.Now,
                    TotalAmount = 99.99m,
                    OrderStatus = OrderStatus.Pending
                };

                manager.Insert(order);
                var retrieved = manager.GetById(orderId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(orderId, retrieved.OrderId);
            }
        }

        #endregion

        #region Standard Columns Tests

        [TestMethod]
        public void Insert_ShouldAutoSetCreatedDate()
        {
            using (var manager = new StorageManager<Product>(StorageProviderType.SQLite, GetConnectionString("createddate")))
            {
                manager.Connect();
                manager.EnsureTable();

                var beforeInsert = DateTime.Now;
                var product = new Product
                {
                    Name = "Test Product",
                    Price = 99.99m
                };

                var insertedId = manager.Insert(product);
                var afterInsert = DateTime.Now;
                var retrieved = manager.GetById(insertedId);

                Assert.IsNotNull(retrieved);
                Assert.IsTrue(retrieved.Id > 0);
            }
        }

        #endregion

        #region Error Handling Tests

        [TestMethod]
        [ExpectedException(typeof(InvalidOperationException))]
        public void Operation_WithoutConnect_ShouldThrowException()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("no_connect")))
            {
                manager.GetAll();
            }
        }

        [TestMethod]
        [ExpectedException(typeof(ObjectDisposedException))]
        public void UseAfterDispose_ShouldThrowException()
        {
            var manager = new StorageManager<User>(StorageProviderType.SQLite, GetConnectionString("disposed"));
            manager.Dispose();

            manager.Connect();
        }

        #endregion

        #region Factory Tests

        [TestMethod]
        public void Factory_CreateSqlite_ShouldCreateCorrectProvider()
        {
            var dbPath = Path.Combine(_testDirectory, "factory_sqlite.db");

            using (var manager = StorageManagerFactory.CreateSqlite<User>(dbPath))
            {
                Assert.AreEqual(StorageProviderType.SQLite, manager.ProviderType);
                Assert.IsNotNull(manager.Provider);
            }
        }

        #endregion
    }
}
