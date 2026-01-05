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
    /// DuckDB StorageProvider için kapsamlı unit testler.
    /// Analitik sorgular için optimize edilmiş columnar veritabanı testleri.
    /// </summary>
    [TestClass]
    public class DuckDbStorageProviderTests
    {
        private static string _testDirectory;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            _testDirectory = Path.Combine(Path.GetTempPath(), "DuckDbTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_testDirectory);
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            try
            {
                if (Directory.Exists(_testDirectory))
                {
                    Directory.Delete(_testDirectory, true);
                }
            }
            catch { /* Cleanup hatalarını yoksay */ }
        }

        private string GetDbPath(string dbName)
        {
            return Path.Combine(_testDirectory, $"{dbName}.duckdb");
        }

        #region Table Operations Tests

        [TestMethod]
        public void CreateTable_ShouldCreateTableSuccessfully()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("create_table")))
            {
                manager.Connect();
                manager.CreateTable();

                Assert.IsTrue(manager.TableExists());
            }
        }

        [TestMethod]
        public void EnsureTable_ShouldCreateTableIfNotExists()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("ensure_table")))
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("table_exists")))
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("insert_basic")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "testuser",
                    Email = "test@example.com",
                    Age = 25,
                    Status = true,
                    
                };

                var insertedId = manager.Insert(user);

                Assert.IsNotNull(insertedId);
            }
        }

        [TestMethod]
        public void Insert_ShouldPersistAllFields()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("insert_fields")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "fulluser",
                    Email = "full@example.com",
                    Age = 30,
                    Status = true,
                    Balance = 1500.75m
                };

                var insertedId = manager.Insert(user);
                var retrieved = manager.GetById(insertedId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(user.Username, retrieved.Username);
                Assert.AreEqual(user.Email, retrieved.Email);
                Assert.AreEqual(user.Age, retrieved.Age);
                Assert.AreEqual(user.Status, retrieved.Status);
                Assert.AreEqual(user.Balance, retrieved.Balance);
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertMultipleRecords()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("insert_bulk")))
            {
                manager.Connect();
                manager.EnsureTable();

                var users = Enumerable.Range(1, 100).Select(i => new User
                {
                    Username = $"bulkuser{i}",
                    Email = $"bulk{i}@example.com",
                    Status = i % 2 == 0,
                    Age = 20 + (i % 30)
                }).ToList();

                manager.InsertBulk(users);

                Assert.AreEqual(100, manager.Count());
            }
        }

        [TestMethod]
        public void Insert_WithNullableFields_ShouldHandleNulls()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("insert_nullable")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "nulluser",
                    Email = "null@example.com",
                    Age = null,
                    Status = true,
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("getbyid")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "findme",
                    Email = "find@example.com",
                    Status = true,
                    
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("getbyid_null")))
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("getall")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 10; i++)
                {
                    manager.Insert(new User
                    {
                        Username = $"user{i}",
                        Email = $"user{i}@example.com",
                        Status = true,
                        
                    });
                }

                var allUsers = manager.GetAll().ToList();

                Assert.AreEqual(10, allUsers.Count);
            }
        }

        [TestMethod]
        public void GetAll_EmptyTable_ShouldReturnEmptyList()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("getall_empty")))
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("update")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "original",
                    Email = "original@example.com",
                    Status = true,
                    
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("update_nonexist")))
            {
                manager.Connect();
                manager.EnsureTable();

                var nonExistentUser = new User
                {
                    Id = 9999,
                    Username = "ghost",
                    Email = "ghost@example.com",
                    Status = true,
                    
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("delete")))
            {
                manager.Connect();
                manager.EnsureTable();

                var user = new User
                {
                    Username = "todelete",
                    Email = "delete@example.com",
                    Status = true,
                    
                };

                var insertedId = manager.Insert(user);
                var deleteResult = manager.Delete(insertedId);
                var retrieved = manager.GetById(insertedId);

                Assert.IsTrue(deleteResult);
                Assert.IsNull(retrieved);
            }
        }

        [TestMethod]
        public void DeleteWhere_ShouldDeleteMatchingEntities()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("deletewhere")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 20; i++)
                {
                    manager.Insert(new User
                    {
                        Username = $"user{i}",
                        Email = $"user{i}@example.com",
                        Status = i % 2 == 0,
                        Age = 20 + i,
                        
                    });
                }

                // 30 yaş üstündekileri sil
                var deletedCount = manager.DeleteWhere(u => u.Age > 30);

                Assert.IsTrue(deletedCount > 0);
                Assert.IsTrue(manager.Count() < 20);
            }
        }

        #endregion

        #region Find Tests

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("find")))
            {
                manager.Connect();
                manager.EnsureTable();

                var users = new List<User>
                {
                    new User { Username = "active1", Email = "a1@example.com", Status = true, Age = 20,  },
                    new User { Username = "active2", Email = "a2@example.com", Status = true, Age = 30,  },
                    new User { Username = "inactive", Email = "i@example.com", Status = false, Age = 25,  }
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("find_empty")))
            {
                manager.Connect();
                manager.EnsureTable();

                manager.Insert(new User
                {
                    Username = "test",
                    Email = "test@example.com",
                    Status = true,
                    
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
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("count")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 25; i++)
                {
                    manager.Insert(new User
                    {
                        Username = $"user{i}",
                        Email = $"user{i}@example.com",
                        Status = true,
                        
                    });
                }

                var count = manager.Count();

                Assert.AreEqual(25, count);
            }
        }

        [TestMethod]
        public void Count_WithPredicate_ShouldReturnFilteredCount()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("count_predicate")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 20; i++)
                {
                    manager.Insert(new User
                    {
                        Username = $"user{i}",
                        Email = $"user{i}@example.com",
                        Status = i % 2 == 0,
                        Age = 20 + i,
                        
                    });
                }

                var totalCount = manager.Count();
                var activeCount = manager.Count(u => u.Status);
                var over30Count = manager.Count(u => u.Age > 30);

                Assert.AreEqual(20, totalCount);
                Assert.AreEqual(10, activeCount);
                Assert.IsTrue(over30Count > 0);
            }
        }

        #endregion

        #region Enum and Guid Tests

        [TestMethod]
        public void Insert_WithEnumProperty_ShouldPersistCorrectly()
        {
            using (var manager = new StorageManager<Order>(StorageProviderType.DuckDb, GetDbPath("enum_test")))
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
                var retrieved = manager.GetById(order.OrderId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(OrderStatus.Shipped, retrieved.OrderStatus);
            }
        }

        [TestMethod]
        public void Insert_WithGuidPrimaryKey_ShouldWorkCorrectly()
        {
            using (var manager = new StorageManager<Order>(StorageProviderType.DuckDb, GetDbPath("guid_pk")))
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

        #region Analytics Query Tests (DuckDB Specific)

        [TestMethod]
        public void BulkInsert_LargeDataset_ShouldBeEfficient()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("large_dataset")))
            {
                manager.Connect();
                manager.EnsureTable();

                var users = Enumerable.Range(1, 1000).Select(i => new User
                {
                    Username = $"user{i}",
                    Email = $"user{i}@example.com",
                    Status = i % 2 == 0,
                    Age = 18 + (i % 50),
                    Balance = i * 10.50m
                }).ToList();

                manager.InsertBulk(users);

                Assert.AreEqual(1000, manager.Count());
            }
        }

        [TestMethod]
        public void Find_WithNumericComparison_ShouldWork()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("numeric_comparison")))
            {
                manager.Connect();
                manager.EnsureTable();

                var users = Enumerable.Range(1, 50).Select(i => new User
                {
                    Username = $"user{i}",
                    Email = $"user{i}@example.com",
                    Status = true,
                    Age = 18 + i,
                    Balance = i * 100m                    
                }).ToList();

                manager.InsertBulk(users);

                var highBalance = manager.Find(u => u.Balance > 2500m).ToList();
                var ageRange = manager.Find(u => u.Age >= 30 && u.Age <= 40).ToList();

                Assert.IsTrue(highBalance.Count > 0);
                Assert.IsTrue(ageRange.Count > 0);
            }
        }

        #endregion

        #region Error Handling Tests

        [TestMethod]
        [ExpectedException(typeof(InvalidOperationException))]
        public void Operation_WithoutConnect_ShouldThrowException()
        {
            using (var manager = new StorageManager<User>(StorageProviderType.DuckDb, GetDbPath("no_connect")))
            {
                manager.GetAll();
            }
        }

        #endregion

        #region Factory Tests

        [TestMethod]
        public void Factory_CreateDuckDb_ShouldCreateCorrectProvider()
        {
            var dbPath = GetDbPath("factory_duckdb");

            using (var manager = StorageManagerFactory.CreateDuckDb<User>(dbPath))
            {
                Assert.AreEqual(StorageProviderType.DuckDb, manager.ProviderType);
                Assert.IsNotNull(manager.Provider);
            }
        }

        #endregion
    }
}
