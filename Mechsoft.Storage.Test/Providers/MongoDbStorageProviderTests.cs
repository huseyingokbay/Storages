using Mechsoft.Storage;
using Mechsoft.Storage.Providers;
using UniversalStorage.Tests.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace Mechsoft.Storage.Test.Providers
{
    /// <summary>
    /// MongoDB storage provider için birim testleri.
    /// Bu testler gerçek bir MongoDB sunucusu gerektirir.
    /// </summary>
    [TestClass]
    public class MongoDbStorageProviderTests
    {
        // Örnek: "mongodb://localhost:27017/testdb"
        private static readonly string ConnectionString =
            Environment.GetEnvironmentVariable("MONGODB_TEST_CONNECTION")
            ?? "mongodb://localhost:27017/testdb";

        private const string CollectionName = "TestUsers";
        private static bool _skipTests = false;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            try
            {
                using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
                {
                    provider.Connect();
                    provider.Disconnect();
                }
            }
            catch (Exception ex)
            {
                _skipTests = true;
                Console.WriteLine($"MongoDB bağlantısı kurulamadı. Testler atlanacak. Hata: {ex.Message}");
            }
        }

        private void SkipIfNotAvailable()
        {
            if (_skipTests)
                Assert.Inconclusive("MongoDB sunucusu kullanılamıyor. Test atlandı.");
        }

        private void CleanupCollection(MongoDbStorageProvider<User> provider)
        {
            try
            {
                var all = provider.GetAll(CollectionName).ToList();
                foreach (var item in all)
                {
                    provider.Delete(CollectionName, item.Id);
                }
            }
            catch { }
        }

        [TestMethod]
        public void Connect_ShouldSetIsConnectedTrue()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                Assert.IsTrue(provider.IsConnected);
            }
        }

        [TestMethod]
        public void Disconnect_ShouldSetIsConnectedFalse()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                provider.Disconnect();
                Assert.IsFalse(provider.IsConnected);
            }
        }

        [TestMethod]
        public void Insert_ShouldInsertEntityWithAutoIncrementId()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                var user = new User
                {
                    Name = "Test User",
                    Email = "test@example.com"
                };

                var id = provider.Insert(CollectionName, user);

                Assert.IsNotNull(id);
                Assert.IsTrue(Convert.ToInt64(id) > 0);

                CleanupCollection(provider);
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnCorrectEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                var user = new User { Name = "Test User", Email = "test@example.com" };
                var id = provider.Insert(CollectionName, user);

                var retrieved = provider.GetById(CollectionName, id);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual("Test User", retrieved.Name);
                Assert.AreEqual("test@example.com", retrieved.Email);

                CleanupCollection(provider);
            }
        }

        [TestMethod]
        public void Update_ShouldUpdateEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                var user = new User { Name = "Original Name", Email = "original@test.com" };
                var id = provider.Insert(CollectionName, user);

                user.Name = "Updated Name";
                user.Email = "updated@test.com";
                var result = provider.Update(CollectionName, user);

                Assert.IsTrue(result);

                var updated = provider.GetById(CollectionName, id);
                Assert.AreEqual("Updated Name", updated.Name);

                CleanupCollection(provider);
            }
        }

        [TestMethod]
        public void Delete_ShouldDeleteEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                var user = new User { Name = "To Delete", Email = "delete@test.com" };
                var id = provider.Insert(CollectionName, user);

                var result = provider.Delete(CollectionName, id);

                Assert.IsTrue(result);
                Assert.IsNull(provider.GetById(CollectionName, id));

                CleanupCollection(provider);
            }
        }

        [TestMethod]
        public void GetAll_ShouldReturnAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                provider.Insert(CollectionName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(CollectionName, new User { Name = "User 2", Email = "user2@test.com" });
                provider.Insert(CollectionName, new User { Name = "User 3", Email = "user3@test.com" });

                var allUsers = provider.GetAll(CollectionName).ToList();

                Assert.AreEqual(3, allUsers.Count);

                CleanupCollection(provider);
            }
        }

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                provider.Insert(CollectionName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(CollectionName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(CollectionName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                var activeUsers = provider.Find(CollectionName, u => u.Status == true).ToList();

                Assert.AreEqual(2, activeUsers.Count);

                CleanupCollection(provider);
            }
        }

        [TestMethod]
        public void Count_ShouldReturnCorrectCount()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                provider.Insert(CollectionName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(CollectionName, new User { Name = "User 2", Email = "user2@test.com" });

                var count = provider.Count(CollectionName);

                Assert.AreEqual(2, count);

                CleanupCollection(provider);
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                var users = new[]
                {
                    new User { Name = "User 1", Email = "user1@test.com" },
                    new User { Name = "User 2", Email = "user2@test.com" },
                    new User { Name = "User 3", Email = "user3@test.com" }
                };

                provider.InsertBulk(CollectionName, users);

                Assert.AreEqual(3, provider.Count(CollectionName));

                CleanupCollection(provider);
            }
        }

        [TestMethod]
        public void DeleteWhere_ShouldDeleteMatchingEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                provider.Insert(CollectionName, new User { Name = "Active User", Email = "active@test.com", Status = true });
                provider.Insert(CollectionName, new User { Name = "Inactive User 1", Email = "inactive1@test.com", Status = false });
                provider.Insert(CollectionName, new User { Name = "Inactive User 2", Email = "inactive2@test.com", Status = false });

                var deletedCount = provider.DeleteWhere(CollectionName, u => u.Status == false);

                Assert.AreEqual(2, deletedCount);
                Assert.AreEqual(1, provider.Count(CollectionName));

                CleanupCollection(provider);
            }
        }

        [TestMethod]
        public void CountWithPredicate_ShouldReturnFilteredCount()
        {
            SkipIfNotAvailable();

            using (var provider = new MongoDbStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupCollection(provider);

                provider.Insert(CollectionName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(CollectionName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(CollectionName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                var count = provider.Count(CollectionName, u => u.Status == true);

                Assert.AreEqual(2, count);

                CleanupCollection(provider);
            }
        }
    }
}
