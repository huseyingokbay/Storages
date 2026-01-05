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
    /// FileStorage Provider için kapsamlı unit testler.
    /// JSON dosya tabanlı depolama testleri.
    /// </summary>
    [TestClass]
    public class FileStorageProviderTests
    {
        private static string _testDirectory;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            _testDirectory = Path.Combine(Path.GetTempPath(), "FileStorageTests_" + Guid.NewGuid().ToString("N"));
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
                   // Directory.Delete(_testDirectory, true);
                }
            }
            catch { /* Cleanup hatalarını yoksay */ }
        }

        private string GetStoragePath(string testName)
        {
            return Path.Combine(_testDirectory, testName);
        }

        #region Table Operations Tests

        [TestMethod]
        public void CreateTable_ShouldCreateStorageDirectory()
        {
            var storagePath = GetStoragePath("create_storage");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.CreateTable();

                Assert.IsTrue(manager.TableExists());
            }
        }

        [TestMethod]
        public void EnsureTable_ShouldCreateStorageIfNotExists()
        {
            var storagePath = GetStoragePath("ensure_storage");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                Assert.IsTrue(manager.TableExists());
            }
        }

        #endregion

        #region Insert Tests

        [TestMethod]
        public void Insert_ShouldReturnInsertedId()
        {
            var storagePath = GetStoragePath("insert_basic");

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

                var insertedId = manager.Insert(product);

                Assert.IsNotNull(insertedId);
            }
        }

        [TestMethod]
        public void Insert_ShouldPersistAllFields()
        {
            var storagePath = GetStoragePath("insert_fields");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var product = new Product
                {
                    Name = "Full Product",
                    Price = 149.99m,
                    StockQuantity = 100,
                    Category = "Furniture"
                };

                var insertedId = manager.Insert(product);
                var retrieved = manager.GetById(insertedId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(product.Name, retrieved.Name);
                Assert.AreEqual(product.Price, retrieved.Price);
                Assert.AreEqual(product.StockQuantity, retrieved.StockQuantity);
                Assert.AreEqual(product.Category, retrieved.Category);
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertMultipleRecords()
        {
            var storagePath = GetStoragePath("insert_bulk");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var products = Enumerable.Range(1, 25).Select(i => new Product
                {
                    Name = $"BulkProduct{i}",
                    Price = 10.00m * i,
                    StockQuantity = i * 5,
                    Category = i % 2 == 0 ? "CategoryA" : "CategoryB"
                }).ToList();

                manager.InsertBulk(products);

                Assert.AreEqual(25, manager.Count());
            }
        }

        #endregion

        #region GetById Tests

        [TestMethod]
        public void GetById_ShouldReturnExistingEntity()
        {
            var storagePath = GetStoragePath("getbyid");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var product = new Product
                {
                    Name = "FindMe Product",
                    Price = 50.00m,
                    StockQuantity = 10,
                    Category = "Test"
                };

                var insertedId = manager.Insert(product);
                var retrieved = manager.GetById(insertedId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(product.Name, retrieved.Name);
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnNullForNonExistent()
        {
            var storagePath = GetStoragePath("getbyid_null");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var result = manager.GetById(99999);

                Assert.IsNull(result);
            }
        }

        #endregion

        #region GetAll Tests

        [TestMethod]
        public void GetAll_ShouldReturnAllEntities()
        {
            var storagePath = GetStoragePath("getall");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 5; i++)
                {
                    manager.Insert(new Product
                    {
                        Name = $"Product{i}",
                        Price = 10.00m * i,
                        StockQuantity = i * 10,
                        Category = "Test"
                    });
                }

                var allProducts = manager.GetAll().ToList();

                Assert.AreEqual(5, allProducts.Count);
            }
        }

        [TestMethod]
        public void GetAll_EmptyStorage_ShouldReturnEmptyList()
        {
            var storagePath = GetStoragePath("getall_empty");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var allProducts = manager.GetAll().ToList();

                Assert.AreEqual(0, allProducts.Count);
            }
        }

        #endregion

        #region Update Tests

        [TestMethod]
        public void Update_ShouldModifyExistingEntity()
        {
            var storagePath = GetStoragePath("update");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var product = new Product
                {
                    Name = "Original Product",
                    Price = 100.00m,
                    StockQuantity = 50,
                    Category = "Original"
                };

                var insertedId = manager.Insert(product);
                var retrieved = manager.GetById(insertedId);

                retrieved.Name = "Updated Product";
                retrieved.Price = 150.00m;
                var updateResult = manager.Update(retrieved);

                var updated = manager.GetById(insertedId);

                Assert.IsTrue(updateResult);
                Assert.AreEqual("Updated Product", updated.Name);
                Assert.AreEqual(150.00m, updated.Price);
            }
        }

        [TestMethod]
        public void Update_ShouldReturnFalseForNonExistent()
        {
            var storagePath = GetStoragePath("update_nonexist");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var nonExistentProduct = new Product
                {
                    Id = 99999,
                    Name = "Ghost Product",
                    Price = 0.00m,
                    StockQuantity = 0,
                    Category = "None"
                };

                var result = manager.Update(nonExistentProduct);

                Assert.IsFalse(result);
            }
        }

        #endregion

        #region Delete Tests

        [TestMethod]
        public void Delete_ShouldRemoveEntity()
        {
            var storagePath = GetStoragePath("delete");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var product = new Product
                {
                    Name = "ToDelete Product",
                    Price = 25.00m,
                    StockQuantity = 5,
                    Category = "Delete"
                };

                var insertedId = manager.Insert(product);
                var deleteResult = manager.Delete(insertedId);
                var retrieved = manager.GetById(insertedId);

                Assert.IsTrue(deleteResult);
                Assert.IsNull(retrieved);
            }
        }

        [TestMethod]
        public void DeleteWhere_ShouldDeleteMatchingEntities()
        {
            var storagePath = GetStoragePath("deletewhere");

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

                // Stoksuz ürünleri sil
                var deletedCount = manager.DeleteWhere(p => p.StockQuantity == 0);

                Assert.AreEqual(2, deletedCount);
                Assert.AreEqual(2, manager.Count());
            }
        }

        #endregion

        #region Find Tests

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            var storagePath = GetStoragePath("find");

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

                var electronics = manager.Find(p => p.Category == "Electronics").ToList();
                var expensive = manager.Find(p => p.Price > 100).ToList();

                Assert.AreEqual(2, electronics.Count);
                Assert.AreEqual(2, expensive.Count);
            }
        }

        [TestMethod]
        public void Find_WithComplexCondition_ShouldWork()
        {
            var storagePath = GetStoragePath("find_complex");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var products = new List<Product>
                {
                    new Product { Name = "Laptop", Price = 1500, StockQuantity = 10, Category = "Electronics" },
                    new Product { Name = "Phone", Price = 800, StockQuantity = 0, Category = "Electronics" },
                    new Product { Name = "Tablet", Price = 600, StockQuantity = 5, Category = "Electronics" }
                };

                manager.InsertBulk(products);

                // Stokta olan ve fiyatı 500'den büyük elektronik ürünler
                var result = manager.Find(p => p.Category == "Electronics" && p.StockQuantity > 0 && p.Price > 500).ToList();

                Assert.AreEqual(2, result.Count);
            }
        }

        #endregion

        #region Count Tests

        [TestMethod]
        public void Count_ShouldReturnTotalCount()
        {
            var storagePath = GetStoragePath("count");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 10; i++)
                {
                    manager.Insert(new Product
                    {
                        Name = $"Product{i}",
                        Price = 10.00m * i,
                        StockQuantity = i,
                        Category = "Test"
                    });
                }

                var count = manager.Count();

                Assert.AreEqual(10, count);
            }
        }

        [TestMethod]
        public void Count_WithPredicate_ShouldReturnFilteredCount()
        {
            var storagePath = GetStoragePath("count_predicate");

            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                var products = new List<Product>
                {
                    new Product { Name = "P1", Price = 100, StockQuantity = 10, Category = "A" },
                    new Product { Name = "P2", Price = 200, StockQuantity = 0, Category = "A" },
                    new Product { Name = "P3", Price = 300, StockQuantity = 5, Category = "B" },
                    new Product { Name = "P4", Price = 400, StockQuantity = 0, Category = "B" }
                };

                manager.InsertBulk(products);

                var totalCount = manager.Count();
                var inStockCount = manager.Count(p => p.StockQuantity > 0);
                var categoryACount = manager.Count(p => p.Category == "A");

                Assert.AreEqual(4, totalCount);
                Assert.AreEqual(2, inStockCount);
                Assert.AreEqual(2, categoryACount);
            }
        }

        #endregion

        #region Guid Primary Key Tests

        [TestMethod]
        public void Insert_WithGuidPrimaryKey_ShouldWorkCorrectly()
        {
            var storagePath = GetStoragePath("guid_pk");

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

                manager.Insert(order);
                var retrieved = manager.GetById(orderId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(orderId, retrieved.OrderId);
            }
        }

        [TestMethod]
        public void Update_WithGuidPrimaryKey_ShouldWork()
        {
            var storagePath = GetStoragePath("guid_update");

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

                manager.Insert(order);

                var retrieved = manager.GetById(orderId);
                retrieved.OrderStatus = OrderStatus.Shipped;
                retrieved.TotalAmount = 149.99m;
                manager.Update(retrieved);

                var updated = manager.GetById(orderId);

                Assert.AreEqual(OrderStatus.Shipped, updated.OrderStatus);
                Assert.AreEqual(149.99m, updated.TotalAmount);
            }
        }

        #endregion

        #region Persistence Tests

        [TestMethod]
        public void Data_ShouldPersistAfterReopen()
        {
            var storagePath = GetStoragePath("persistence");

            // İlk oturum - veri ekle
            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();
                manager.EnsureTable();

                manager.Insert(new Product
                {
                    Name = "Persistent Product",
                    Price = 100.00m,
                    StockQuantity = 10,
                    Category = "Test"
                });
            }

            // İkinci oturum - veriyi oku
            using (var manager = new StorageManager<Product>(StorageProviderType.FileStorage, storagePath))
            {
                manager.Connect();

                var count = manager.Count();
                var product = manager.GetAll().FirstOrDefault();

                Assert.AreEqual(1, count);
                Assert.IsNotNull(product);
                Assert.AreEqual("Persistent Product", product.Name);
            }
        }

        #endregion

        #region Factory Tests

        [TestMethod]
        public void Factory_CreateFileStorage_ShouldCreateCorrectProvider()
        {
            var storagePath = GetStoragePath("factory_filestorage");

            using (var manager = StorageManagerFactory.CreateFileStorage<Product>(storagePath))
            {
                Assert.AreEqual(StorageProviderType.FileStorage, manager.ProviderType);
                Assert.IsNotNull(manager.Provider);
            }
        }

        #endregion
    }
}
