using Mechsoft.Storage;
using Mechsoft.Storage.Providers;
using UniversalStorage.Tests.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace Mechsoft.Storage.Test.Providers
{
    /// <summary>
    /// Redis storage provider için birim testleri.
    /// Bu testler gerçek bir Redis sunucusu gerektirir.
    /// </summary>
    [TestClass]
    public class RedisStorageProviderTests
    {
        // Örnek: "localhost:6379"
        private static readonly string ConnectionString =
            Environment.GetEnvironmentVariable("REDIS_TEST_CONNECTION")
            ?? "localhost:6379";

        private const string TableName = "TestUsers";
        private static bool _skipTests = false;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            try
            {
                using (var provider = new RedisStorageProvider<User>(ConnectionString))
                {
                    provider.Connect();
                    provider.Disconnect();
                }
            }
            catch (Exception ex)
            {
                _skipTests = true;
                Console.WriteLine($"Redis bağlantısı kurulamadı. Testler atlanacak. Hata: {ex.Message}");
            }
        }

        private void SkipIfNotAvailable()
        {
            if (_skipTests)
                Assert.Inconclusive("Redis sunucusu kullanılamıyor. Test atlandı.");
        }

        private void CleanupTable(RedisStorageProvider<User> provider)
        {
            try
            {
                var all = provider.GetAll(TableName).ToList();
                foreach (var item in all)
                {
                    provider.Delete(TableName, item.Id);
                }
            }
            catch { }
        }

        [TestMethod]
        public void Connect_ShouldSetIsConnectedTrue()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                Assert.IsTrue(provider.IsConnected);
            }
        }

        [TestMethod]
        public void Disconnect_ShouldSetIsConnectedFalse()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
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

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                var user = new User
                {
                    Name = "Test User",
                    Email = "test@example.com"
                };

                var id = provider.Insert(TableName, user);

                Assert.IsNotNull(id);
                Assert.IsTrue(Convert.ToInt64(id) > 0);

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnCorrectEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                var user = new User { Name = "Test User", Email = "test@example.com" };
                var id = provider.Insert(TableName, user);

                var retrieved = provider.GetById(TableName, id);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual("Test User", retrieved.Name);
                Assert.AreEqual("test@example.com", retrieved.Email);

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void Update_ShouldUpdateEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                var user = new User { Name = "Original Name", Email = "original@test.com" };
                var id = provider.Insert(TableName, user);

                user.Name = "Updated Name";
                user.Email = "updated@test.com";
                var result = provider.Update(TableName, user);

                Assert.IsTrue(result);

                var updated = provider.GetById(TableName, id);
                Assert.AreEqual("Updated Name", updated.Name);

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void Delete_ShouldDeleteEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                var user = new User { Name = "To Delete", Email = "delete@test.com" };
                var id = provider.Insert(TableName, user);

                var result = provider.Delete(TableName, id);

                Assert.IsTrue(result);
                Assert.IsNull(provider.GetById(TableName, id));

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void GetAll_ShouldReturnAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });
                provider.Insert(TableName, new User { Name = "User 3", Email = "user3@test.com" });

                var allUsers = provider.GetAll(TableName).ToList();

                Assert.AreEqual(3, allUsers.Count);

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                provider.Insert(TableName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(TableName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(TableName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                var activeUsers = provider.Find(TableName, u => u.Status == true).ToList();

                Assert.AreEqual(2, activeUsers.Count);

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void Count_ShouldReturnCorrectCount()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });

                var count = provider.Count(TableName);

                Assert.AreEqual(2, count);

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                var users = new[]
                {
                    new User { Name = "User 1", Email = "user1@test.com" },
                    new User { Name = "User 2", Email = "user2@test.com" },
                    new User { Name = "User 3", Email = "user3@test.com" }
                };

                provider.InsertBulk(TableName, users);

                Assert.AreEqual(3, provider.Count(TableName));

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void DeleteWhere_ShouldDeleteMatchingEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                provider.Insert(TableName, new User { Name = "Active User", Email = "active@test.com", Status = true });
                provider.Insert(TableName, new User { Name = "Inactive User 1", Email = "inactive1@test.com", Status = false });
                provider.Insert(TableName, new User { Name = "Inactive User 2", Email = "inactive2@test.com", Status = false });

                var deletedCount = provider.DeleteWhere(TableName, u => u.Status == false);

                Assert.AreEqual(2, deletedCount);
                Assert.AreEqual(1, provider.Count(TableName));

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void CountWithPredicate_ShouldReturnFilteredCount()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                provider.Insert(TableName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(TableName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(TableName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                var count = provider.Count(TableName, u => u.Status == true);

                Assert.AreEqual(2, count);

                CleanupTable(provider);
            }
        }

        [TestMethod]
        public void SetExpiry_ShouldSetTTL()
        {
            SkipIfNotAvailable();

            using (var provider = new RedisStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                CleanupTable(provider);

                var user = new User { Name = "Expiring User", Email = "expire@test.com" };
                var id = provider.Insert(TableName, user);

                // 1 saatlik TTL ayarla
                provider.SetExpiry(TableName, id, TimeSpan.FromHours(1));

                // Kayıt hala mevcut olmalı
                var retrieved = provider.GetById(TableName, id);
                Assert.IsNotNull(retrieved);

                CleanupTable(provider);
            }
        }
    }
}
