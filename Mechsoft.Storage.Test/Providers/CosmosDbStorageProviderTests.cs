using Mechsoft.Storage;
using Mechsoft.Storage.Providers;
using UniversalStorage.Tests.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace Mechsoft.Storage.Test.Providers
{
    /// <summary>
    /// Azure Cosmos DB storage provider için birim testleri.
    /// Bu testler gerçek bir Cosmos DB hesabı veya emülatör gerektirir.
    /// </summary>
    [TestClass]
    public class CosmosDbStorageProviderTests
    {
        // Örnek: "AccountEndpoint=https://localhost:8081/;AccountKey=xxx;Database=testdb"
        private static readonly string ConnectionString =
            Environment.GetEnvironmentVariable("COSMOSDB_TEST_CONNECTION")
            ?? "AccountEndpoint=https://localhost:8081/;AccountKey=C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==;Database=testdb";

        private const string ContainerName = "TestUsers";
        private static bool _skipTests = false;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            try
            {
                using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
                {
                    provider.Connect();
                    provider.Disconnect();
                }
            }
            catch (Exception ex)
            {
                _skipTests = true;
                Console.WriteLine($"Cosmos DB bağlantısı kurulamadı. Testler atlanacak. Hata: {ex.Message}");
            }
        }

        private void SkipIfNotAvailable()
        {
            if (_skipTests)
                Assert.Inconclusive("Cosmos DB kullanılamıyor. Test atlandı.");
        }

        private void CleanupContainer(CosmosDbStorageProvider<User> provider)
        {
            try
            {
                var all = provider.GetAll(ContainerName).ToList();
                foreach (var item in all)
                {
                    provider.Delete(ContainerName, item.Id);
                }
            }
            catch { }
        }

        [TestMethod]
        public void Connect_ShouldSetIsConnectedTrue()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                Assert.IsTrue(provider.IsConnected);
            }
        }

        [TestMethod]
        public void Disconnect_ShouldSetIsConnectedFalse()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                provider.Disconnect();
                Assert.IsFalse(provider.IsConnected);
            }
        }

        [TestMethod]
        public void CreateTable_ShouldCreateContainer()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }

                provider.CreateTable(ContainerName);
                Assert.IsTrue(provider.TableExists(ContainerName));

                // Temizlik
                try { provider.DropContainer(ContainerName); } catch { }
            }
        }

        [TestMethod]
        public void Insert_ShouldInsertEntityWithAutoIncrementId()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                var user = new User
                {
                    Name = "Test User",
                    Email = "test@example.com"
                };

                var id = provider.Insert(ContainerName, user);

                Assert.IsNotNull(id);
                Assert.IsTrue(Convert.ToInt64(id) > 0);

                CleanupContainer(provider);
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnCorrectEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                var user = new User { Name = "Test User", Email = "test@example.com" };
                var id = provider.Insert(ContainerName, user);

                var retrieved = provider.GetById(ContainerName, id);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual("Test User", retrieved.Name);
                Assert.AreEqual("test@example.com", retrieved.Email);

                CleanupContainer(provider);
            }
        }

        [TestMethod]
        public void Update_ShouldUpdateEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                var user = new User { Name = "Original Name", Email = "original@test.com" };
                var id = provider.Insert(ContainerName, user);

                user.Name = "Updated Name";
                user.Email = "updated@test.com";
                var result = provider.Update(ContainerName, user);

                Assert.IsTrue(result);

                var updated = provider.GetById(ContainerName, id);
                Assert.AreEqual("Updated Name", updated.Name);

                CleanupContainer(provider);
            }
        }

        [TestMethod]
        public void Delete_ShouldDeleteEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                var user = new User { Name = "To Delete", Email = "delete@test.com" };
                var id = provider.Insert(ContainerName, user);

                var result = provider.Delete(ContainerName, id);

                Assert.IsTrue(result);
                Assert.IsNull(provider.GetById(ContainerName, id));

                CleanupContainer(provider);
            }
        }

        [TestMethod]
        public void GetAll_ShouldReturnAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                provider.Insert(ContainerName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(ContainerName, new User { Name = "User 2", Email = "user2@test.com" });
                provider.Insert(ContainerName, new User { Name = "User 3", Email = "user3@test.com" });

                var allUsers = provider.GetAll(ContainerName).ToList();

                Assert.AreEqual(3, allUsers.Count);

                CleanupContainer(provider);
            }
        }

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                provider.Insert(ContainerName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(ContainerName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(ContainerName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                var activeUsers = provider.Find(ContainerName, u => u.Status == true).ToList();

                Assert.AreEqual(2, activeUsers.Count);

                CleanupContainer(provider);
            }
        }

        [TestMethod]
        public void Count_ShouldReturnCorrectCount()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                provider.Insert(ContainerName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(ContainerName, new User { Name = "User 2", Email = "user2@test.com" });

                var count = provider.Count(ContainerName);

                Assert.AreEqual(2, count);

                CleanupContainer(provider);
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                var users = new[]
                {
                    new User { Name = "User 1", Email = "user1@test.com" },
                    new User { Name = "User 2", Email = "user2@test.com" },
                    new User { Name = "User 3", Email = "user3@test.com" }
                };

                provider.InsertBulk(ContainerName, users);

                Assert.AreEqual(3, provider.Count(ContainerName));

                CleanupContainer(provider);
            }
        }

        [TestMethod]
        public void DeleteWhere_ShouldDeleteMatchingEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                provider.Insert(ContainerName, new User { Name = "Active User", Email = "active@test.com", Status = true });
                provider.Insert(ContainerName, new User { Name = "Inactive User 1", Email = "inactive1@test.com", Status = false });
                provider.Insert(ContainerName, new User { Name = "Inactive User 2", Email = "inactive2@test.com", Status = false });

                var deletedCount = provider.DeleteWhere(ContainerName, u => u.Status == false);

                Assert.AreEqual(2, deletedCount);
                Assert.AreEqual(1, provider.Count(ContainerName));

                CleanupContainer(provider);
            }
        }

        [TestMethod]
        public void CountWithPredicate_ShouldReturnFilteredCount()
        {
            SkipIfNotAvailable();

            using (var provider = new CosmosDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.DropContainer(ContainerName); } catch { }
                provider.CreateTable(ContainerName);

                provider.Insert(ContainerName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(ContainerName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(ContainerName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                var count = provider.Count(ContainerName, u => u.Status == true);

                Assert.AreEqual(2, count);

                CleanupContainer(provider);
            }
        }
    }
}
