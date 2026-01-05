using Mechsoft.Storage;
using Mechsoft.Storage.Providers;
using UniversalStorage.Tests.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace Mechsoft.Storage.Test.Providers
{
    /// <summary>
    /// InMemory storage provider için birim testleri
    /// </summary>
    [TestClass]
    public class InMemoryStorageProviderTests
    {
        private const string TableName = "TestUsers";

        [TestInitialize]
        public void TestInitialize()
        {
            // Her test öncesi tabloyu temizle
            InMemoryStorageProvider<User>.ClearAll();
        }

        [TestCleanup]
        public void TestCleanup()
        {
            InMemoryStorageProvider<User>.ClearAll();
        }

        [TestMethod]
        public void Connect_ShouldSetIsConnectedTrue()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                // Act
                provider.Connect();

                // Assert
                Assert.IsTrue(provider.IsConnected);
            }
        }

        [TestMethod]
        public void Disconnect_ShouldSetIsConnectedFalse()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();

                // Act
                provider.Disconnect();

                // Assert
                Assert.IsFalse(provider.IsConnected);
            }
        }

        [TestMethod]
        public void CreateTable_ShouldCreateTable()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();

                // Act
                provider.CreateTable(TableName);

                // Assert
                Assert.IsTrue(provider.TableExists(TableName));
            }
        }

        [TestMethod]
        public void Insert_ShouldInsertEntityWithAutoIncrementId()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                var user = new User
                {
                    Name = "Test User",
                    Email = "test@example.com"
                };

                // Act
                var id = provider.Insert(TableName, user);

                // Assert
                Assert.IsNotNull(id);
                Assert.AreEqual(1, Convert.ToInt32(id));
                Assert.AreEqual(1, user.Id);
            }
        }

        [TestMethod]
        public void Insert_MultipleTimes_ShouldIncrementId()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                // Act
                var id1 = provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                var id2 = provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });
                var id3 = provider.Insert(TableName, new User { Name = "User 3", Email = "user3@test.com" });

                // Assert
                Assert.AreEqual(1, Convert.ToInt32(id1));
                Assert.AreEqual(2, Convert.ToInt32(id2));
                Assert.AreEqual(3, Convert.ToInt32(id3));
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnCorrectEntity()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                var user = new User { Name = "Test User", Email = "test@example.com" };
                var id = provider.Insert(TableName, user);

                // Act
                var retrieved = provider.GetById(TableName, id);

                // Assert
                Assert.IsNotNull(retrieved);
                Assert.AreEqual("Test User", retrieved.Name);
                Assert.AreEqual("test@example.com", retrieved.Email);
            }
        }

        [TestMethod]
        public void GetById_WithNonExistentId_ShouldReturnNull()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                // Act
                var result = provider.GetById(TableName, 999);

                // Assert
                Assert.IsNull(result);
            }
        }

        [TestMethod]
        public void GetAll_ShouldReturnAllEntities()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });
                provider.Insert(TableName, new User { Name = "User 3", Email = "user3@test.com" });

                // Act
                var allUsers = provider.GetAll(TableName).ToList();

                // Assert
                Assert.AreEqual(3, allUsers.Count);
            }
        }

        [TestMethod]
        public void Update_ShouldUpdateEntity()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                var user = new User { Name = "Original Name", Email = "original@test.com" };
                var id = provider.Insert(TableName, user);

                // Act
                user.Name = "Updated Name";
                user.Email = "updated@test.com";
                var result = provider.Update(TableName, user);

                // Assert
                Assert.IsTrue(result);

                var updated = provider.GetById(TableName, id);
                Assert.AreEqual("Updated Name", updated.Name);
                Assert.AreEqual("updated@test.com", updated.Email);
            }
        }

        [TestMethod]
        public void Update_WithNonExistentEntity_ShouldReturnFalse()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                var user = new User { Id = 999, Name = "Non Existent", Email = "none@test.com" };

                // Act
                var result = provider.Update(TableName, user);

                // Assert
                Assert.IsFalse(result);
            }
        }

        [TestMethod]
        public void Delete_ShouldDeleteEntity()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                var user = new User { Name = "To Delete", Email = "delete@test.com" };
                var id = provider.Insert(TableName, user);

                // Act
                var result = provider.Delete(TableName, id);

                // Assert
                Assert.IsTrue(result);
                Assert.IsNull(provider.GetById(TableName, id));
            }
        }

        [TestMethod]
        public void Delete_WithNonExistentId_ShouldReturnFalse()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                // Act
                var result = provider.Delete(TableName, 999);

                // Assert
                Assert.IsFalse(result);
            }
        }

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(TableName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(TableName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                // Act
                var activeUsers = provider.Find(TableName, u => u.Status == true).ToList();

                // Assert
                Assert.AreEqual(2, activeUsers.Count);
                Assert.IsTrue(activeUsers.All(u => u.Status == true));
            }
        }

        [TestMethod]
        public void Count_ShouldReturnCorrectCount()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });

                // Act
                var count = provider.Count(TableName);

                // Assert
                Assert.AreEqual(2, count);
            }
        }

        [TestMethod]
        public void Count_WithPredicate_ShouldReturnFilteredCount()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(TableName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(TableName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                // Act
                var count = provider.Count(TableName, u => u.Status == true);

                // Assert
                Assert.AreEqual(2, count);
            }
        }

        [TestMethod]
        public void DeleteWhere_ShouldDeleteMatchingEntities()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "Active User", Email = "active@test.com", Status = true });
                provider.Insert(TableName, new User { Name = "Inactive User 1", Email = "inactive1@test.com", Status = false });
                provider.Insert(TableName, new User { Name = "Inactive User 2", Email = "inactive2@test.com", Status = false });

                // Act
                var deletedCount = provider.DeleteWhere(TableName, u => u.Status == false);

                // Assert
                Assert.AreEqual(2, deletedCount);
                Assert.AreEqual(1, provider.Count(TableName));
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertAllEntities()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                var users = new[]
                {
                    new User { Name = "User 1", Email = "user1@test.com" },
                    new User { Name = "User 2", Email = "user2@test.com" },
                    new User { Name = "User 3", Email = "user3@test.com" }
                };

                // Act
                provider.InsertBulk(TableName, users);

                // Assert
                Assert.AreEqual(3, provider.Count(TableName));
                Assert.AreEqual(1, users[0].Id);
                Assert.AreEqual(2, users[1].Id);
                Assert.AreEqual(3, users[2].Id);
            }
        }

        [TestMethod]
        public void ClearTable_ShouldRemoveAllEntities()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });

                // Act
                provider.ClearTable(TableName);

                // Assert
                Assert.AreEqual(0, provider.Count(TableName));
            }
        }

        [TestMethod]
        public void DropTable_ShouldRemoveTable()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);
                provider.Insert(TableName, new User { Name = "Test User", Email = "test@test.com" });

                // Act
                provider.DropTable(TableName);

                // Assert
                Assert.IsFalse(provider.TableExists(TableName));
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnDeepCopy()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                var original = new User { Name = "Original", Email = "original@test.com" };
                var id = provider.Insert(TableName, original);

                // Act
                var retrieved = provider.GetById(TableName, id);
                retrieved.Name = "Modified";

                // Assert - original in storage should not be affected
                var fromStorage = provider.GetById(TableName, id);
                Assert.AreEqual("Original", fromStorage.Name);
            }
        }

        [TestMethod]
        public void AsQueryable_ShouldSupportLinqQueries()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "Alice", Email = "alice@test.com" });
                provider.Insert(TableName, new User { Name = "Bob", Email = "bob@test.com" });
                provider.Insert(TableName, new User { Name = "Charlie", Email = "charlie@test.com" });

                // Act
                var result = provider.AsQueryable(TableName)
                    .Where(u => u.Name.StartsWith("A") || u.Name.StartsWith("B"))
                    .OrderBy(u => u.Name)
                    .ToList();

                // Assert
                Assert.AreEqual(2, result.Count);
                Assert.AreEqual("Alice", result[0].Name);
                Assert.AreEqual("Bob", result[1].Name);
            }
        }

        [TestMethod]
        public void GetMemoryStats_ShouldReturnCorrectStats()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();
                provider.CreateTable(TableName);
                provider.CreateTable("AnotherTable");

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });

                // Act
                var stats = provider.GetMemoryStats();

                // Assert
                Assert.IsTrue(stats.ContainsKey(TableName));
                Assert.AreEqual(2, stats[TableName]);
            }
        }

        [TestMethod]
        [ExpectedException(typeof(NotSupportedException))]
        public void ExecuteQuery_ShouldThrowNotSupportedException()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();

                // Act
                provider.ExecuteQuery("SELECT * FROM Users");
            }
        }

        [TestMethod]
        [ExpectedException(typeof(NotSupportedException))]
        public void ExecuteNonQuery_ShouldThrowNotSupportedException()
        {
            // Arrange
            using (var provider = new InMemoryStorageProvider<User>())
            {
                provider.Connect();

                // Act
                provider.ExecuteNonQuery("DELETE FROM Users");
            }
        }
    }
}
