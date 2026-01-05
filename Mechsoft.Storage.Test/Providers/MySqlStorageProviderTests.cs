using Mechsoft.Storage;
using Mechsoft.Storage.Providers;
using UniversalStorage.Tests.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace Mechsoft.Storage.Test.Providers
{
    /// <summary>
    /// MySQL storage provider için birim testleri.
    /// Bu testler gerçek bir MySQL/MariaDB sunucusu gerektirir.
    /// </summary>
    [TestClass]
    public class MySqlStorageProviderTests
    {
        // Örnek: "Server=localhost;Database=testdb;Uid=root;Pwd=root"
        private static readonly string ConnectionString =
            Environment.GetEnvironmentVariable("MYSQL_TEST_CONNECTION")
            ?? "Server=localhost;Database=testdb;Uid=root;Pwd=root";

        private const string TableName = "TestUsers";
        private static bool _skipTests = false;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            try
            {
                using (var provider = new MySqlStorageProvider<User>(ConnectionString))
                {
                    provider.Connect();
                    provider.Disconnect();
                }
            }
            catch (Exception ex)
            {
                _skipTests = true;
                Console.WriteLine($"MySQL bağlantısı kurulamadı. Testler atlanacak. Hata: {ex.Message}");
            }
        }

        private void SkipIfNotAvailable()
        {
            if (_skipTests)
                Assert.Inconclusive("MySQL sunucusu kullanılamıyor. Test atlandı.");
        }

        [TestMethod]
        public void Connect_ShouldSetIsConnectedTrue()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                Assert.IsTrue(provider.IsConnected);
            }
        }

        [TestMethod]
        public void Disconnect_ShouldSetIsConnectedFalse()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                provider.Disconnect();
                Assert.IsFalse(provider.IsConnected);
            }
        }

        [TestMethod]
        public void CreateTable_ShouldCreateTable()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`"); } catch { }

                provider.CreateTable(TableName);
                Assert.IsTrue(provider.TableExists(TableName));

                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`");
            }
        }

        [TestMethod]
        public void Insert_ShouldInsertEntityWithAutoIncrementId()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`"); } catch { }
                provider.CreateTable(TableName);

                var user = new User
                {
                    Name = "Test User",
                    Email = "test@example.com"
                };

                var id = provider.Insert(TableName, user);

                Assert.IsNotNull(id);
                Assert.IsTrue(Convert.ToInt64(id) > 0);

                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`");
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnCorrectEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`"); } catch { }
                provider.CreateTable(TableName);

                var user = new User { Name = "Test User", Email = "test@example.com" };
                var id = provider.Insert(TableName, user);

                var retrieved = provider.GetById(TableName, id);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual("Test User", retrieved.Name);

                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`");
            }
        }

        [TestMethod]
        public void Update_ShouldUpdateEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`"); } catch { }
                provider.CreateTable(TableName);

                var user = new User { Name = "Original Name", Email = "original@test.com" };
                var id = provider.Insert(TableName, user);

                user.Name = "Updated Name";
                var result = provider.Update(TableName, user);

                Assert.IsTrue(result);

                var updated = provider.GetById(TableName, id);
                Assert.AreEqual("Updated Name", updated.Name);

                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`");
            }
        }

        [TestMethod]
        public void Delete_ShouldDeleteEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`"); } catch { }
                provider.CreateTable(TableName);

                var user = new User { Name = "To Delete", Email = "delete@test.com" };
                var id = provider.Insert(TableName, user);

                var result = provider.Delete(TableName, id);

                Assert.IsTrue(result);
                Assert.IsNull(provider.GetById(TableName, id));

                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`");
            }
        }

        [TestMethod]
        public void GetAll_ShouldReturnAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`"); } catch { }
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });
                provider.Insert(TableName, new User { Name = "User 3", Email = "user3@test.com" });

                var allUsers = provider.GetAll(TableName).ToList();

                Assert.AreEqual(3, allUsers.Count);

                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`");
            }
        }

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`"); } catch { }
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(TableName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(TableName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                var activeUsers = provider.Find(TableName, u => u.Status == true).ToList();

                Assert.AreEqual(2, activeUsers.Count);

                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`");
            }
        }

        [TestMethod]
        public void Count_ShouldReturnCorrectCount()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`"); } catch { }
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });

                var count = provider.Count(TableName);

                Assert.AreEqual(2, count);

                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`");
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new MySqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`"); } catch { }
                provider.CreateTable(TableName);

                var users = new[]
                {
                    new User { Name = "User 1", Email = "user1@test.com" },
                    new User { Name = "User 2", Email = "user2@test.com" },
                    new User { Name = "User 3", Email = "user3@test.com" }
                };

                provider.InsertBulk(TableName, users);

                Assert.AreEqual(3, provider.Count(TableName));

                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS `{TableName}`");
            }
        }
    }
}
