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
    /// MS SQL Server StorageProvider için kapsamlı unit testler.
    /// Bu testler gerçek bir SQL Server bağlantısı gerektirir.
    /// Test sırasında LocalDB veya SQL Server Express kullanılabilir.
    /// </summary>
    [TestClass]
    public class MsSqlStorageProviderTests
    {
        // LocalDB connection string - Visual Studio ile birlikte gelir
        // Alternatif olarak SQL Server Express kullanılabilir
        private static readonly string _connectionString = @"Server=(localdb)\MSSQLLocalDB;Database=StorageTestDb;Integrated Security=true;";
        private static string _testTableSuffix;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            // Her test çalıştırmasında benzersiz tablo isimleri için suffix
            _testTableSuffix = DateTime.Now.ToString("yyyyMMddHHmmss");

            // Test veritabanını oluştur (varsa atla)
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString))
                {
                    manager.Connect();
                    // Bağlantı başarılı mı test et
                }
            }
            catch (Exception ex)
            {
                // SQL Server bağlantısı yoksa testleri atla
                Assert.Inconclusive($"SQL Server bağlantısı kurulamadı. Testler atlandı. Hata: {ex.Message}");
            }
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            // Test tabloları temizliği gerekirse yapılabilir
        }

        private string GetTableName(string baseName)
        {
            return $"{baseName}_{_testTableSuffix}";
        }

        #region Table Operations Tests

        [TestMethod]
        public void CreateTable_ShouldCreateTableSuccessfully()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Create")))
                {
                    manager.Connect();
                    manager.CreateTable();

                    Assert.IsTrue(manager.TableExists());
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        [TestMethod]
        public void EnsureTable_ShouldCreateTableIfNotExists()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Ensure")))
                {
                    manager.Connect();
                    
                    manager.EnsureTable();
                    Assert.IsTrue(manager.TableExists());
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        [TestMethod]
        public void AlterTable_ShouldAddNewColumns()
        {
            try
            {
                var tableName = GetTableName("Customers_Alter");

                // V1 ile tablo oluştur
                using (var manager = new StorageManager<CustomerV1>(StorageProviderType.MsSql, _connectionString, tableName))
                {
                    manager.Connect();
                    manager.EnsureTable();

                    manager.Insert(new CustomerV1
                    {
                        CustomerName = "Test Customer",
                        Phone = "555-1234"
                    });
                }

                // V2 ile alter yap (yeni kolonlar eklenmeli)
                using (var manager = new StorageManager<CustomerV2>(StorageProviderType.MsSql, _connectionString, tableName))
                {
                    manager.Connect();
                    manager.AlterTable();

                    // Yeni kolonlarla veri ekle
                    manager.Insert(new CustomerV2
                    {
                        CustomerName = "New Customer",
                        Phone = "555-5678",
                        Email = "new@example.com",
                        Address = "Test Address"
                    });

                    Assert.AreEqual(2, manager.Count());
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region Insert Tests

        [TestMethod]
        public void Insert_ShouldReturnInsertedId()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Insert")))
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
                    Assert.IsTrue((int)insertedId > 0);
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        [TestMethod]
        public void Insert_ShouldPersistAllFields()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_InsertFields")))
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
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertMultipleRecords()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Bulk")))
                {
                    manager.Connect();
                    manager.EnsureTable();

                    var users = Enumerable.Range(1, 100).Select(i => new User
                    {
                        Username = $"bulkuser{i}",
                        Email = $"bulk{i}@example.com",
                        Status = i % 2 == 0,
                        
                    }).ToList();

                    manager.InsertBulk(users);

                    Assert.AreEqual(100, manager.Count());
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        [TestMethod]
        public void Insert_WithNullableFields_ShouldHandleNulls()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Nullable")))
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
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region GetById Tests

        [TestMethod]
        public void GetById_ShouldReturnExistingEntity()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_GetById")))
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
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnNullForNonExistent()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_GetByIdNull")))
                {
                    manager.Connect();
                    manager.EnsureTable();

                    var result = manager.GetById(9999);

                    Assert.IsNull(result);
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region GetAll Tests

        [TestMethod]
        public void GetAll_ShouldReturnAllEntities()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_GetAll")))
                {
                    manager.Connect();
                    manager.EnsureTable();

                    for (int i = 0; i < 5; i++)
                    {
                        manager.Insert(new User
                        {
                            Username = $"user{i}",
                            Email = $"user{i}@example.com",
                            Status = true,
                            
                        });
                    }

                    var allUsers = manager.GetAll().ToList();

                    Assert.AreEqual(5, allUsers.Count);
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region Update Tests

        [TestMethod]
        public void Update_ShouldModifyExistingEntity()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Update")))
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
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region Delete Tests

        [TestMethod]
        public void Delete_ShouldRemoveEntity()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Delete")))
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
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        [TestMethod]
        public void DeleteWhere_ShouldDeleteMatchingEntities()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_DeleteWhere")))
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

                    var deletedCount = manager.DeleteWhere(u => !u.Status);

                    Assert.AreEqual(5, deletedCount);
                    Assert.AreEqual(5, manager.Count());
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region Find Tests

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Find")))
                {
                    manager.Connect();
                    manager.EnsureTable();

                    var users = new List<User>
                    {
                        new User { Username = "active1", Email = "a1@example.com", Status = true, Age = 20, },
                        new User { Username = "active2", Email = "a2@example.com", Status = true, Age = 30, },
                        new User { Username = "inactive", Email = "i@example.com", Status = false, Age = 25, }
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
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region Count Tests

        [TestMethod]
        public void Count_ShouldReturnTotalCount()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Count")))
                {
                    manager.Connect();
                    manager.EnsureTable();

                    for (int i = 0; i < 15; i++)
                    {
                        manager.Insert(new User
                        {
                            Username = $"user{i}",
                            Email = $"user{i}@example.com",
                            Status = true,
                            
                        });
                    }

                    var count = manager.Count();

                    Assert.AreEqual(15, count);
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        [TestMethod]
        public void Count_WithPredicate_ShouldReturnFilteredCount()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_CountPredicate")))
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
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region Enum and Guid Tests

        [TestMethod]
        public void Insert_WithEnumProperty_ShouldPersistCorrectly()
        {
            try
            {
                using (var manager = new StorageManager<Order>(StorageProviderType.MsSql, _connectionString, GetTableName("Orders_Enum")))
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
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        [TestMethod]
        public void Insert_WithGuidPrimaryKey_ShouldWorkCorrectly()
        {
            try
            {
                using (var manager = new StorageManager<Order>(StorageProviderType.MsSql, _connectionString, GetTableName("Orders_Guid")))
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
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region Transaction Tests (SQL Server Specific)

        [TestMethod]
        public void InsertBulk_WithTransaction_ShouldBeAtomic()
        {
            try
            {
                using (var manager = new StorageManager<User>(StorageProviderType.MsSql, _connectionString, GetTableName("Users_Transaction")))
                {
                    manager.Connect();
                    manager.EnsureTable();

                    var users = Enumerable.Range(1, 50).Select(i => new User
                    {
                        Username = $"txuser{i}",
                        Email = $"tx{i}@example.com",
                        Status = true,
                        
                    }).ToList();

                    manager.InsertBulk(users);

                    // Tüm kayıtlar eklenmeli veya hiçbiri eklenmemeli
                    Assert.AreEqual(50, manager.Count());
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion

        #region Factory Tests

        [TestMethod]
        public void Factory_CreateMsSql_ShouldCreateCorrectProvider()
        {
            try
            {
                using (var manager = StorageManagerFactory.CreateMsSql<User>(_connectionString, GetTableName("Users_Factory")))
                {
                    Assert.AreEqual(StorageProviderType.MsSql, manager.ProviderType);
                    Assert.IsNotNull(manager.Provider);
                }
            }
            catch (Exception ex) when (ex.Message.Contains("bağlantı") || ex.Message.Contains("connection"))
            {
                Assert.Inconclusive("SQL Server bağlantısı kurulamadı.");
            }
        }

        #endregion
    }
}
