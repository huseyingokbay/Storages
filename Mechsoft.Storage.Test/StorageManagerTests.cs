using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mechsoft.Storage;
using UniversalStorage.Tests.Models;

namespace UniversalStorage.Tests
{
    /// <summary>
    /// StorageManager sÄ±nÄ±fÄ± iÃ§in unit testler.
    /// TÃ¼m provider'lar iÃ§in CRUD operasyonlarÄ±nÄ± test eder.
    /// </summary>
    [TestClass]
    public class StorageManagerTests
    {
        private static string _testDirectory;

        /// <summary>
        /// Test class'Ä± baÅŸlamadan Ã¶nce Ã§alÄ±ÅŸÄ±r
        /// </summary>
        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            _testDirectory = Path.Combine(Path.GetTempPath(), "UniversalStorageTests_" + Guid.NewGuid().ToString("N"));
            _testDirectory = @"C:\temp\Storage\";
            Directory.CreateDirectory(_testDirectory);
        }

        /// <summary>
        /// Test class'Ä± bittikten sonra Ã§alÄ±ÅŸÄ±r
        /// </summary>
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
            catch
            {
                // Cleanup hatalarÄ±nÄ± yoksay
            }
        }

        #region SQLite Tests

        /// <summary>
        /// SQLite: Tablo oluÅŸturma testi
        /// </summary>
        [TestMethod]
        public void SQLite_CreateTable_ShouldCreateTableSuccessfully()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_create.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
            {
                // Act
                manager.Connect();
                manager.CreateTable();

                // Assert
                Assert.IsTrue(manager.TableExists());
            }
        }

        /// <summary>
        /// SQLite: Insert ve GetById testi
        /// </summary>
        [TestMethod]
        public void SQLite_InsertAndGetById_ShouldReturnSameEntity()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_insert.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";
            var user = new User
            {
                Username = "testuser",
                Email = "test@example.com",
                Age = 25,
                Status = true,
                Balance = 100.50m
            };

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                // Act
                var insertedId = manager.Insert(user);
                var retrieved = manager.GetById(insertedId);

                // Assert
                Assert.IsNotNull(retrieved);
                Assert.AreEqual(user.Username, retrieved.Username);
                Assert.AreEqual(user.Email, retrieved.Email);
                Assert.AreEqual(user.Age, retrieved.Age);
                Assert.AreEqual(user.Status, retrieved.Status);
            }
        }

        /// <summary>
        /// SQLite: Update testi
        /// </summary>
        [TestMethod]
        public void SQLite_Update_ShouldUpdateEntity()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_update.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";
            var user = new User
            {
                Username = "original",
                Email = "original@example.com",
                Status = true,
                
            };

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                var insertedId = manager.Insert(user);
                var retrieved = manager.GetById(insertedId);

                // Act
                retrieved.Username = "updated";
                retrieved.Email = "updated@example.com";
                var updateResult = manager.Update(retrieved);

                var updated = manager.GetById(insertedId);

                // Assert
                Assert.IsTrue(updateResult);
                Assert.AreEqual("updated", updated.Username);
                Assert.AreEqual("updated@example.com", updated.Email);
            }
        }

        /// <summary>
        /// SQLite: Delete testi
        /// </summary>
        [TestMethod]
        public void SQLite_Delete_ShouldRemoveEntity()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_delete.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";
            var user = new User
            {
                Username = "todelete",
                Email = "delete@example.com",
                Status = true,
                
            };

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                var insertedId = manager.Insert(user);

                // Act
                var deleteResult = manager.Delete(insertedId);
                var retrieved = manager.GetById(insertedId);

                // Assert
                Assert.IsTrue(deleteResult);
                Assert.IsNull(retrieved);
            }
        }

        /// <summary>
        /// SQLite: GetAll testi
        /// </summary>
        [TestMethod]
        public void SQLite_GetAll_ShouldReturnAllEntities()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_getall.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";
            var users = new List<User>
            {
                new User { Username = "user1", Email = "user1@example.com", Status = true,  },
                new User { Username = "user2", Email = "user2@example.com", Status = true,  },
                new User { Username = "user3", Email = "user3@example.com", Status = false,  }
            };

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                foreach (var user in users)
                {
                    manager.Insert(user);
                }

                // Act
                var allUsers = manager.GetAll().ToList();

                // Assert
                Assert.AreEqual(3, allUsers.Count);
            }
        }

        /// <summary>
        /// SQLite: Find (koÅŸullu sorgu) testi
        /// </summary>
        [TestMethod]
        public void SQLite_Find_ShouldReturnMatchingEntities()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_find.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";
            var users = new List<User>
            {
                new User { Username = "active1", Email = "a1@example.com", Status = true, Age = 20,  },
                new User { Username = "active2", Email = "a2@example.com", Status = true, Age = 30,  },
                new User { Username = "inactive", Email = "i@example.com", Status = false, Age = 25,  }
            };

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                foreach (var user in users)
                {
                    manager.Insert(user);
                }

                // Act
                var activeUsers = manager.Find(u => u.Status).ToList();
                var usersOver25 = manager.Find(u => u.Age > 25).ToList();

                // Assert
                Assert.AreEqual(2, activeUsers.Count);
                Assert.AreEqual(1, usersOver25.Count);
                Assert.AreEqual("active2", usersOver25[0].Username);
            }
        }

        /// <summary>
        /// SQLite: Count testi
        /// </summary>
        [TestMethod]
        public void SQLite_Count_ShouldReturnCorrectCount()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_count.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 5; i++)
                {
                    manager.Insert(new User
                    {
                        Username = $"user{i}",
                        Email = $"user{i}@example.com",
                        Status = i % 2 == 0,
                        
                    });
                }

                // Act
                var totalCount = manager.Count();
                var activeCount = manager.Count(u => u.Status);

                // Assert
                Assert.AreEqual(5, totalCount);
                Assert.AreEqual(3, activeCount);
            }
        }

        /// <summary>
        /// SQLite: InsertBulk testi
        /// </summary>
        [TestMethod]
        public void SQLite_InsertBulk_ShouldInsertMultipleEntities()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_bulk.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";
            var users = Enumerable.Range(1, 100).Select(i => new User
            {
                Username = $"bulkuser{i}",
                Email = $"bulk{i}@example.com",
                Status = true,
                
            }).ToList();

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                // Act
                manager.InsertBulk(users);

                // Assert
                var count = manager.Count();
                Assert.AreEqual(100, count);
            }
        }

        #endregion

        #region FileStorage Tests

        /// <summary>
        /// FileStorage: Temel CRUD testi
        /// </summary>
        [TestMethod]
        public void FileStorage_CRUD_ShouldWorkCorrectly()
        {
            // Arrange
            var storagePath = Path.Combine(_testDirectory, "filestorage");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var product = new Product
                {
                    Name = "Test Product",
                    Price = 99.99m,
                    StockQuantity = 50,
                    Category = "Electronics"
                };

                // Act - Insert
                var insertedId = manager.Insert(product);
                Assert.IsNotNull(insertedId);

                // Act - GetById
                var retrieved = manager.GetById(insertedId);
                Assert.IsNotNull(retrieved);
                Assert.AreEqual(product.Name, retrieved.Name);
                Assert.AreEqual(product.Price, retrieved.Price);

                // Act - Update
                retrieved.Price = 149.99m;
                var updated = manager.Update(retrieved);
                Assert.IsTrue(updated);

                var afterUpdate = manager.GetById(insertedId);
                Assert.AreEqual(149.99m, afterUpdate.Price);

                // Act - Delete
                var deleted = manager.Delete(insertedId);
                Assert.IsTrue(deleted);

                var afterDelete = manager.GetById(insertedId);
                Assert.IsNull(afterDelete);
            }
        }

        /// <summary>
        /// FileStorage: Find testi
        /// </summary>
        [TestMethod]
        public void FileStorage_Find_ShouldFilterCorrectly()
        {
            // Arrange
            var storagePath = Path.Combine(_testDirectory, "filestorage_find");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var products = new List<Product>
                {
                    new Product { Name = "Laptop", Price = 1500, StockQuantity = 10, Category = "Electronics" },
                    new Product { Name = "Mouse", Price = 50, StockQuantity = 100, Category = "Electronics" },
                    new Product { Name = "Chair", Price = 200, StockQuantity = 20, Category = "Furniture" }
                };

                manager.InsertBulk(products);

                // Act
                var electronics = manager.Find(p => p.Category == "Electronics").ToList();
                var expensive = manager.Find(p => p.Price > 100).ToList();

                // Assert
                Assert.AreEqual(2, electronics.Count);
                Assert.AreEqual(2, expensive.Count);
            }
        }

        #endregion

        #region LiteDB Tests

        /// <summary>
        /// LiteDB: Temel CRUD testi
        /// </summary>
        [TestMethod]
        public void LiteDB_CRUD_ShouldWorkCorrectly()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_litedb.db");

            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, dbPath))
            {
                manager.Connect();
                manager.EnsureTable();

                var employee = new Employee
                {
                    FirstName = "John",
                    LastName = "Doe",
                    Salary = 5000m,
                    Department = "IT"
                };

                // Act - Insert
                var insertedId = manager.Insert(employee);
                Assert.IsNotNull(insertedId);

                // Act - GetById
                var retrieved = manager.GetById(insertedId);
                Assert.IsNotNull(retrieved);
                Assert.AreEqual(employee.FirstName, retrieved.FirstName);
                Assert.AreEqual(employee.LastName, retrieved.LastName);

                // Act - Update
                retrieved.Salary = 6000m;
                var updated = manager.Update(retrieved);
                Assert.IsTrue(updated);

                // Act - GetAll
                var all = manager.GetAll().ToList();
                Assert.AreEqual(1, all.Count);

                // Act - Delete
                var deleted = manager.Delete(insertedId);
                Assert.IsTrue(deleted);
            }
        }

        /// <summary>
        /// LiteDB: Find ve Count testi
        /// </summary>
        [TestMethod]
        public void LiteDB_FindAndCount_ShouldWorkCorrectly()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_litedb_find.db");

            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, dbPath))
            {
                manager.Connect();
                manager.EnsureTable();

                var employees = new List<Employee>
                {
                    new Employee { FirstName = "Alice", LastName = "Smith", Salary = 5000, Department = "IT" },
                    new Employee { FirstName = "Bob", LastName = "Johnson", Salary = 6000, Department = "IT" },
                    new Employee { FirstName = "Carol", LastName = "Williams", Salary = 4500, Department = "HR" }
                };

                manager.InsertBulk(employees);

                // Act
                var itEmployees = manager.Find(e => e.Department == "IT").ToList();
                var highSalary = manager.Find(e => e.Salary > 5000).ToList();
                var totalCount = manager.Count();
                var itCount = manager.Count(e => e.Department == "IT");

                // Assert
                Assert.AreEqual(2, itEmployees.Count);
                Assert.AreEqual(1, highSalary.Count);
                Assert.AreEqual(3, totalCount);
                Assert.AreEqual(2, itCount);
            }
        }

        #endregion

        #region Factory Tests

        /// <summary>
        /// Factory: SQLite oluÅŸturma testi
        /// </summary>
        [TestMethod]
        public void Factory_CreateSqlite_ShouldCreateCorrectProvider()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "factory_sqlite.db");

            // Act
            using (var manager = StorageManagerFactory.CreateSqlite<User>(dbPath))
            {
                // Assert
                Assert.AreEqual(StorageProviderType.SQLite, manager.ProviderType);
                Assert.IsNotNull(manager.Provider);
            }
        }

        /// <summary>
        /// Factory: FileStorage oluÅŸturma testi
        /// </summary>
        [TestMethod]
        public void Factory_CreateFileStorage_ShouldCreateCorrectProvider()
        {
            // Arrange
            var storagePath = Path.Combine(_testDirectory, "factory_file");

            // Act
            using (var manager = StorageManagerFactory.CreateFileStorage<Product>(storagePath))
            {
                // Assert
                Assert.AreEqual(StorageProviderType.FileStorage, manager.ProviderType);
                Assert.IsNotNull(manager.Provider);
            }
        }

        /// <summary>
        /// Factory: LiteDB oluÅŸturma testi
        /// </summary>
        [TestMethod]
        public void Factory_CreateLiteDb_ShouldCreateCorrectProvider()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "factory_litedb.db");

            // Act
            using (var manager = StorageManagerFactory.CreateLiteDb<Employee>(dbPath))
            {
                // Assert
                Assert.AreEqual(StorageProviderType.LiteDb, manager.ProviderType);
                Assert.IsNotNull(manager.Provider);
            }
        }

        #endregion

        #region Enum and Guid Tests

        /// <summary>
        /// Enum property'li entity testi (SQLite)
        /// </summary>
        [TestMethod]
        public void SQLite_EnumProperty_ShouldPersistCorrectly()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_enum.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";

            var order = new Order
            {
                OrderId = Guid.NewGuid(),
                CustomerId = 1,
                OrderDate = DateTime.Now,
                TotalAmount = 150.00m,
                OrderStatus = OrderStatus.Shipped,
                Notes = "Test order"
            };

            using (var manager = new StorageManager<Order>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                // Act
                manager.Insert(order);
                var retrieved = manager.GetById(order.OrderId);

                // Assert
                Assert.IsNotNull(retrieved);
                Assert.AreEqual(OrderStatus.Shipped, retrieved.OrderStatus);
                Assert.AreEqual(order.TotalAmount, retrieved.TotalAmount);
            }
        }

        /// <summary>
        /// Guid primary key testi (FileStorage)
        /// </summary>
        [TestMethod]
        public void FileStorage_GuidPrimaryKey_ShouldWorkCorrectly()
        {
            // Arrange
            var storagePath = Path.Combine(_testDirectory, "guid_test");

            using (var manager = new StorageManager<Order>(StorageProviderType.FileStorage, storagePath))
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

                // Act
                manager.Insert(order);
                var retrieved = manager.GetById(orderId);

                // Assert
                Assert.IsNotNull(retrieved);
                Assert.AreEqual(orderId, retrieved.OrderId);
            }
        }

        #endregion

        #region DeleteWhere Tests

        /// <summary>
        /// DeleteWhere testi (SQLite)
        /// </summary>
        [TestMethod]
        public void SQLite_DeleteWhere_ShouldDeleteMatchingEntities()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_deletewhere.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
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

                // Act
                var deletedCount = manager.DeleteWhere(u => !u.Status);

                // Assert
                Assert.AreEqual(5, deletedCount);
                Assert.AreEqual(5, manager.Count());
                Assert.AreEqual(5, manager.Count(u => u.Status));
            }
        }

        /// <summary>
        /// DeleteWhere testi (FileStorage)
        /// </summary>
        [TestMethod]
        public void FileStorage_DeleteWhere_ShouldDeleteMatchingEntities()
        {
            // Arrange
            var storagePath = Path.Combine(_testDirectory, "deletewhere_file");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var products = new List<Product>
                {
                    new Product { Name = "Product1", Price = 10, Category = "A", StockQuantity = 0 },
                    new Product { Name = "Product2", Price = 20, Category = "A", StockQuantity = 5 },
                    new Product { Name = "Product3", Price = 30, Category = "B", StockQuantity = 0 },
                    new Product { Name = "Product4", Price = 40, Category = "B", StockQuantity = 10 }
                };

                manager.InsertBulk(products);

                // Act - Stok olmayan Ã¼rÃ¼nleri sil
                var deletedCount = manager.DeleteWhere(p => p.StockQuantity == 0);

                // Assert
                Assert.AreEqual(2, deletedCount);
                Assert.AreEqual(2, manager.Count());
            }
        }

        #endregion

        #region Standard Columns Tests

        /// <summary>
        /// SQLite: Standart alanlarÄ±n otomatik eklenmesi testi
        /// </summary>
        [TestMethod]
        public void SQLite_StandardColumns_ShouldBeAutomaticallyAdded()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_standard_columns.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";

            using (var manager = new StorageManager<Product>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                // Act - Product'ta standart alanlar yok, otomatik eklenmeli
                var product = new Product
                {
                    Name = "Test Product",
                    Price = 99.99m,
                    StockQuantity = 10,
                    Category = "Test"
                };

                var insertedId = manager.Insert(product);
                var retrieved = manager.GetById(insertedId);

                // Assert - Standart alanlarÄ±n varlÄ±ÄŸÄ±nÄ± kontrol et
                Assert.IsNotNull(retrieved);
                Assert.IsTrue(retrieved.Id > 0, "Id otomatik set edilmeli");
                
                // CreatedDate otomatik set edilmeli
                var createdDateProp = typeof(Product).GetProperty("CreatedDate");
                if (createdDateProp != null)
                {
                    var createdDate = createdDateProp.GetValue(retrieved);
                    Assert.IsNotNull(createdDate, "CreatedDate otomatik set edilmeli");
                    Assert.IsTrue((DateTime)createdDate > DateTime.MinValue, "CreatedDate geÃ§erli bir tarih olmalÄ±");
                }
            }
        }

        /// <summary>
        /// SQLite: CreatedDate otomatik set edilmesi testi
        /// </summary>
        [TestMethod]
        public void SQLite_CreatedDate_ShouldBeSetAutomaticallyOnInsert()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_createddate.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";

            using (var manager = new StorageManager<Product>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                var beforeInsert = DateTime.Now;
                var product = new Product
                {
                    Name = "Test Product",
                    Price = 99.99m
                };

                // Act
                var insertedId = manager.Insert(product);
                var afterInsert = DateTime.Now;
                var retrieved = manager.GetById(insertedId);

                // Assert - CreatedDate otomatik set edilmeli
                var createdDateProp = typeof(Product).GetProperty("CreatedDate");
                if (createdDateProp != null)
                {
                    var createdDate = (DateTime)createdDateProp.GetValue(retrieved);
                    Assert.IsTrue(createdDate >= beforeInsert && createdDate <= afterInsert,
                        $"CreatedDate {beforeInsert} ile {afterInsert} arasÄ±nda olmalÄ±, ama {createdDate} geldi");
                }
            }
        }

        /// <summary>
        /// SQLite: UpdatedDate otomatik set edilmesi testi
        /// </summary>
        [TestMethod]
        public void SQLite_UpdatedDate_ShouldBeSetAutomaticallyOnUpdate()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_updateddate.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";

            using (var manager = new StorageManager<Product>(StorageProviderType.SQLite, connectionString))
            {
                manager.Connect();
                manager.EnsureTable();

                var product = new Product
                {
                    Name = "Test Product",
                    Price = 99.99m
                };

                var insertedId = manager.Insert(product);
                var retrieved = manager.GetById(insertedId);

                // Ä°lk UpdatedDate null olmalÄ±
                var updatedDateProp = typeof(Product).GetProperty("UpdatedDate");
                if (updatedDateProp != null)
                {
                    var initialUpdatedDate = updatedDateProp.GetValue(retrieved);
                    // Insert'te UpdatedDate null olabilir

                    // Act - Update yap
                    System.Threading.Thread.Sleep(100); // Tarih farkÄ± iÃ§in bekle
                    var beforeUpdate = DateTime.Now;
                    retrieved.Price = 149.99m;
                    manager.Update(retrieved);
                    var afterUpdate = DateTime.Now;

                    var updated = manager.GetById(insertedId);
                    var finalUpdatedDate = updatedDateProp.GetValue(updated);

                    // Assert - UpdatedDate otomatik set edilmeli
                    Assert.IsNotNull(finalUpdatedDate, "UpdatedDate otomatik set edilmeli");
                    if (finalUpdatedDate is DateTime updatedDate)
                    {
                        Assert.IsTrue(updatedDate >= beforeUpdate && updatedDate <= afterUpdate,
                            $"UpdatedDate {beforeUpdate} ile {afterUpdate} arasÄ±nda olmalÄ±, ama {updatedDate} geldi");
                    }
                }
            }
        }

        /// <summary>
        /// FileStorage: Standart alanlar testi
        /// </summary>
        [TestMethod]
        public void FileStorage_StandardColumns_ShouldWorkCorrectly()
        {
            // Arrange
            var storagePath = Path.Combine(_testDirectory, "standard_columns_file");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var product = new Product
                {
                    Name = "Test Product",
                    Price = 99.99m
                };

                // Act
                var insertedId = manager.Insert(product);
                var retrieved = manager.GetById(insertedId);

                // Assert
                Assert.IsNotNull(retrieved);
                Assert.IsTrue(retrieved.Id > 0);

                // CreatedDate kontrolÃ¼
                var createdDateProp = typeof(Product).GetProperty("CreatedDate");
                if (createdDateProp != null)
                {
                    var createdDate = createdDateProp.GetValue(retrieved);
                    Assert.IsNotNull(createdDate, "CreatedDate otomatik set edilmeli");
                }
            }
        }

        #endregion

        #region Error Handling Tests

        /// <summary>
        /// BaÄŸlantÄ± aÃ§Ä±lmadan iÅŸlem yapma testi
        /// </summary>
        [TestMethod]
        [ExpectedException(typeof(InvalidOperationException))]
        public void StorageManager_OperationWithoutConnect_ShouldThrowException()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_noconnect.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";

            using (var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString))
            {
                // Act - BaÄŸlantÄ± aÃ§madan iÅŸlem yap
                manager.GetAll();

                // Assert - Exception bekleniyor
            }
        }

        /// <summary>
        /// Dispose edilmiÅŸ manager kullanma testi
        /// </summary>
        [TestMethod]
        [ExpectedException(typeof(ObjectDisposedException))]
        public void StorageManager_UseAfterDispose_ShouldThrowException()
        {
            // Arrange
            var dbPath = Path.Combine(_testDirectory, "test_disposed.sqlite");
            var connectionString = $"Data Source={dbPath};Version=3;";

            var manager = new StorageManager<User>(StorageProviderType.SQLite, connectionString);
            manager.Dispose();

            // Act - Dispose edilmiÅŸ manager kullan
            manager.Connect();

            // Assert - Exception bekleniyor
        }

        #endregion
    }
}
