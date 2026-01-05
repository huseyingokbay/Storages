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
    /// LiteDB StorageProvider için kapsamlı unit testler.
    /// Embedded NoSQL veritabanı testleri.
    /// </summary>
    [TestClass]
    public class LiteDbStorageProviderTests
    {
        private static string _testDirectory;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            _testDirectory = Path.Combine(Path.GetTempPath(), "LiteDbTests_" + Guid.NewGuid().ToString("N"));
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
            return Path.Combine(_testDirectory, $"{dbName}.db");
        }

        #region Table Operations Tests

        [TestMethod]
        public void CreateTable_ShouldCreateCollectionSuccessfully()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("create_collection")))
            {
                manager.Connect();
                manager.CreateTable();

                Assert.IsTrue(manager.TableExists());
            }
        }

        [TestMethod]
        public void EnsureTable_ShouldCreateCollectionIfNotExists()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("ensure_collection")))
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
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("insert_basic")))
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

                var insertedId = manager.Insert(employee);

                Assert.IsNotNull(insertedId);
            }
        }

        [TestMethod]
        public void Insert_ShouldPersistAllFields()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("insert_fields")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employee = new Employee
                {
                    FirstName = "Jane",
                    LastName = "Smith",
                    Salary = 7500m,
                    Department = "HR"
                };

                var insertedId = manager.Insert(employee);
                var retrieved = manager.GetById(insertedId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(employee.FirstName, retrieved.FirstName);
                Assert.AreEqual(employee.LastName, retrieved.LastName);
                Assert.AreEqual(employee.Salary, retrieved.Salary);
                Assert.AreEqual(employee.Department, retrieved.Department);
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertMultipleRecords()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("insert_bulk")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employees = Enumerable.Range(1, 30).Select(i => new Employee
                {
                    FirstName = $"Employee{i}",
                    LastName = $"LastName{i}",
                    Salary = 3000m + (i * 100),
                    Department = i % 3 == 0 ? "IT" : i % 3 == 1 ? "HR" : "Finance"
                }).ToList();

                manager.InsertBulk(employees);

                Assert.AreEqual(30, manager.Count());
            }
        }

        #endregion

        #region GetById Tests

        [TestMethod]
        public void GetById_ShouldReturnExistingEntity()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("getbyid")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employee = new Employee
                {
                    FirstName = "FindMe",
                    LastName = "Employee",
                    Salary = 6000m,
                    Department = "IT"
                };

                var insertedId = manager.Insert(employee);
                var retrieved = manager.GetById(insertedId);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual(employee.FirstName, retrieved.FirstName);
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnNullForNonExistent()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("getbyid_null")))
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
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("getall")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 5; i++)
                {
                    manager.Insert(new Employee
                    {
                        FirstName = $"Employee{i}",
                        LastName = $"Last{i}",
                        Salary = 4000m + (i * 500),
                        Department = "General"
                    });
                }

                var allEmployees = manager.GetAll().ToList();

                Assert.AreEqual(5, allEmployees.Count);
            }
        }

        [TestMethod]
        public void GetAll_EmptyCollection_ShouldReturnEmptyList()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("getall_empty")))
            {
                manager.Connect();
                manager.EnsureTable();

                var allEmployees = manager.GetAll().ToList();

                Assert.AreEqual(0, allEmployees.Count);
            }
        }

        #endregion

        #region Update Tests

        [TestMethod]
        public void Update_ShouldModifyExistingEntity()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("update")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employee = new Employee
                {
                    FirstName = "Original",
                    LastName = "Employee",
                    Salary = 5000m,
                    Department = "IT"
                };

                var insertedId = manager.Insert(employee);
                var retrieved = manager.GetById(insertedId);

                retrieved.FirstName = "Updated";
                retrieved.Salary = 6000m;
                var updateResult = manager.Update(retrieved);

                var updated = manager.GetById(insertedId);

                Assert.IsTrue(updateResult);
                Assert.AreEqual("Updated", updated.FirstName);
                Assert.AreEqual(6000m, updated.Salary);
            }
        }

        [TestMethod]
        public void Update_ShouldReturnFalseForNonExistent()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("update_nonexist")))
            {
                manager.Connect();
                manager.EnsureTable();

                var nonExistentEmployee = new Employee
                {
                    Id = 99999,
                    FirstName = "Ghost",
                    LastName = "Employee",
                    Salary = 0m,
                    Department = "None"
                };

                var result = manager.Update(nonExistentEmployee);

                Assert.IsFalse(result);
            }
        }

        #endregion

        #region Delete Tests

        [TestMethod]
        public void Delete_ShouldRemoveEntity()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("delete")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employee = new Employee
                {
                    FirstName = "ToDelete",
                    LastName = "Employee",
                    Salary = 4000m,
                    Department = "IT"
                };

                var insertedId = manager.Insert(employee);
                var deleteResult = manager.Delete(insertedId);
                var retrieved = manager.GetById(insertedId);

                Assert.IsTrue(deleteResult);
                Assert.IsNull(retrieved);
            }
        }

        [TestMethod]
        public void DeleteWhere_ShouldDeleteMatchingEntities()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("deletewhere")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employees = new List<Employee>
                {
                    new Employee { FirstName = "IT1", LastName = "E1", Salary = 5000, Department = "IT" },
                    new Employee { FirstName = "IT2", LastName = "E2", Salary = 6000, Department = "IT" },
                    new Employee { FirstName = "HR1", LastName = "E3", Salary = 4500, Department = "HR" },
                    new Employee { FirstName = "HR2", LastName = "E4", Salary = 4000, Department = "HR" }
                };

                manager.InsertBulk(employees);

                // HR departmanındakileri sil
                var deletedCount = manager.DeleteWhere(e => e.Department == "HR");

                Assert.AreEqual(2, deletedCount);
                Assert.AreEqual(2, manager.Count());
            }
        }

        #endregion

        #region Find Tests

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("find")))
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

                var itEmployees = manager.Find(e => e.Department == "IT").ToList();
                var highSalary = manager.Find(e => e.Salary > 5000).ToList();

                Assert.AreEqual(2, itEmployees.Count);
                Assert.AreEqual(1, highSalary.Count);
            }
        }

        [TestMethod]
        public void Find_WithStringContains_ShouldWork()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("find_contains")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employees = new List<Employee>
                {
                    new Employee { FirstName = "John", LastName = "Smith", Salary = 5000, Department = "IT" },
                    new Employee { FirstName = "Johnny", LastName = "Doe", Salary = 5500, Department = "IT" },
                    new Employee { FirstName = "Jane", LastName = "Johnson", Salary = 4500, Department = "HR" }
                };

                manager.InsertBulk(employees);

                var johnsEmployees = manager.Find(e => e.FirstName.StartsWith("John")).ToList();

                Assert.AreEqual(2, johnsEmployees.Count);
            }
        }

        #endregion

        #region Count Tests

        [TestMethod]
        public void Count_ShouldReturnTotalCount()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("count")))
            {
                manager.Connect();
                manager.EnsureTable();

                for (int i = 0; i < 15; i++)
                {
                    manager.Insert(new Employee
                    {
                        FirstName = $"Employee{i}",
                        LastName = $"Last{i}",
                        Salary = 4000m + (i * 200),
                        Department = "General"
                    });
                }

                var count = manager.Count();

                Assert.AreEqual(15, count);
            }
        }

        [TestMethod]
        public void Count_WithPredicate_ShouldReturnFilteredCount()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("count_predicate")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employees = new List<Employee>
                {
                    new Employee { FirstName = "E1", LastName = "L1", Salary = 5000, Department = "IT" },
                    new Employee { FirstName = "E2", LastName = "L2", Salary = 6000, Department = "IT" },
                    new Employee { FirstName = "E3", LastName = "L3", Salary = 4500, Department = "HR" },
                    new Employee { FirstName = "E4", LastName = "L4", Salary = 7000, Department = "Finance" }
                };

                manager.InsertBulk(employees);

                var totalCount = manager.Count();
                var itCount = manager.Count(e => e.Department == "IT");
                var highSalaryCount = manager.Count(e => e.Salary >= 6000);

                Assert.AreEqual(4, totalCount);
                Assert.AreEqual(2, itCount);
                Assert.AreEqual(2, highSalaryCount);
            }
        }

        #endregion

        #region Ignore Attribute Tests

        [TestMethod]
        public void Insert_IgnoredProperty_ShouldNotBePersisted()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("ignore_attr")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employee = new Employee
                {
                    FirstName = "Test",
                    LastName = "Employee",
                    Salary = 5000m,
                    Department = "IT"
                };

                // FullName hesaplanmış bir property ve [Ignore] attribute'u var
                var fullName = employee.FullName;
                Assert.AreEqual("Test Employee", fullName);

                var insertedId = manager.Insert(employee);
                var retrieved = manager.GetById(insertedId);

                // FullName yine hesaplanmalı
                Assert.AreEqual("Test Employee", retrieved.FullName);
            }
        }

        #endregion

        #region Persistence Tests

        [TestMethod]
        public void Data_ShouldPersistAfterReopen()
        {
            var dbPath = GetDbPath("persistence");

            // İlk oturum - veri ekle
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, dbPath))
            {
                manager.Connect();
                manager.EnsureTable();

                manager.Insert(new Employee
                {
                    FirstName = "Persistent",
                    LastName = "Employee",
                    Salary = 8000m,
                    Department = "IT"
                });
            }

            // İkinci oturum - veriyi oku
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, dbPath))
            {
                manager.Connect();

                var count = manager.Count();
                var employee = manager.GetAll().FirstOrDefault();

                Assert.AreEqual(1, count);
                Assert.IsNotNull(employee);
                Assert.AreEqual("Persistent", employee.FirstName);
            }
        }

        #endregion

        #region Complex Query Tests

        [TestMethod]
        public void Find_WithMultipleConditions_ShouldWork()
        {
            using (var manager = new StorageManager<Employee>(StorageProviderType.LiteDb, GetDbPath("complex_query")))
            {
                manager.Connect();
                manager.EnsureTable();

                var employees = new List<Employee>
                {
                    new Employee { FirstName = "Alice", LastName = "Smith", Salary = 5000, Department = "IT" },
                    new Employee { FirstName = "Bob", LastName = "Jones", Salary = 7000, Department = "IT" },
                    new Employee { FirstName = "Carol", LastName = "Brown", Salary = 6000, Department = "HR" },
                    new Employee { FirstName = "David", LastName = "Wilson", Salary = 8000, Department = "IT" }
                };

                manager.InsertBulk(employees);

                // IT departmanında ve maaşı 6000'den fazla olanlar
                var result = manager.Find(e => e.Department == "IT" && e.Salary > 6000).ToList();

                Assert.AreEqual(2, result.Count);
                Assert.IsTrue(result.All(e => e.Department == "IT" && e.Salary > 6000));
            }
        }

        #endregion

        #region Factory Tests

        [TestMethod]
        public void Factory_CreateLiteDb_ShouldCreateCorrectProvider()
        {
            var dbPath = GetDbPath("factory_litedb");

            using (var manager = StorageManagerFactory.CreateLiteDb<Employee>(dbPath))
            {
                Assert.AreEqual(StorageProviderType.LiteDb, manager.ProviderType);
                Assert.IsNotNull(manager.Provider);
            }
        }

        #endregion
    }
}
