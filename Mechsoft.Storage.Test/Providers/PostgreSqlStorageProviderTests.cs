using Mechsoft.Storage;
using Mechsoft.Storage.Providers;
using UniversalStorage.Tests.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Linq;

namespace Mechsoft.Storage.Test.Providers
{
    /// <summary>
    /// PostgreSQL storage provider için birim testleri.
    /// Bu testler gerçek bir PostgreSQL sunucusu gerektirir.
    /// Connection string'i ortam değişkeninden veya app.config'den alır.
    /// </summary>
    [TestClass]
    public class PostgreSqlStorageProviderTests
    {
        // Örnek: "Host=localhost;Database=testdb;Username=postgres;Password=postgres"
        private static readonly string ConnectionString =
            Environment.GetEnvironmentVariable("POSTGRESQL_TEST_CONNECTION")
            ?? "Host=localhost;Database=testdb;Username=postgres;Password=postgres";

        private const string TableName = "TestUsers";
        private static bool _skipTests = false;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            // Bağlantı testi yap
            try
            {
                using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
                {
                    provider.Connect();
                    provider.Disconnect();
                }
            }
            catch (Exception ex)
            {
                _skipTests = true;
                Console.WriteLine($"PostgreSQL bağlantısı kurulamadı. Testler atlanacak. Hata: {ex.Message}");
            }
        }

        private void SkipIfNotAvailable()
        {
            if (_skipTests)
                Assert.Inconclusive("PostgreSQL sunucusu kullanılamıyor. Test atlandı.");
        }

        [TestMethod]
        public void Connect_ShouldSetIsConnectedTrue()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();
                Assert.IsTrue(provider.IsConnected);
            }
        }

        [TestMethod]
        public void Disconnect_ShouldSetIsConnectedFalse()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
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

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                // Önce tabloyu sil (varsa)
                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }

                provider.CreateTable(TableName);
                Assert.IsTrue(provider.TableExists(TableName));

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }

        [TestMethod]
        public void Insert_ShouldInsertEntityWithAutoIncrementId()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }
                provider.CreateTable(TableName);

                var user = new User
                {
                    Name = "Test User",
                    Email = "test@example.com"
                };

                var id = provider.Insert(TableName, user);

                Assert.IsNotNull(id);
                Assert.IsTrue(Convert.ToInt32(id) > 0);

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }

        [TestMethod]
        public void GetById_ShouldReturnCorrectEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }
                provider.CreateTable(TableName);

                var user = new User { Name = "Test User", Email = "test@example.com" };
                var id = provider.Insert(TableName, user);

                var retrieved = provider.GetById(TableName, id);

                Assert.IsNotNull(retrieved);
                Assert.AreEqual("Test User", retrieved.Name);
                Assert.AreEqual("test@example.com", retrieved.Email);

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }

        [TestMethod]
        public void Update_ShouldUpdateEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }
                provider.CreateTable(TableName);

                var user = new User { Name = "Original Name", Email = "original@test.com" };
                var id = provider.Insert(TableName, user);

                user.Name = "Updated Name";
                user.Email = "updated@test.com";
                var result = provider.Update(TableName, user);

                Assert.IsTrue(result);

                var updated = provider.GetById(TableName, id);
                Assert.AreEqual("Updated Name", updated.Name);

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }

        [TestMethod]
        public void Delete_ShouldDeleteEntity()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }
                provider.CreateTable(TableName);

                var user = new User { Name = "To Delete", Email = "delete@test.com" };
                var id = provider.Insert(TableName, user);

                var result = provider.Delete(TableName, id);

                Assert.IsTrue(result);
                Assert.IsNull(provider.GetById(TableName, id));

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }

        [TestMethod]
        public void GetAll_ShouldReturnAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });
                provider.Insert(TableName, new User { Name = "User 3", Email = "user3@test.com" });

                var allUsers = provider.GetAll(TableName).ToList();

                Assert.AreEqual(3, allUsers.Count);

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }

        [TestMethod]
        public void Find_ShouldReturnMatchingEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "Active User 1", Email = "active1@test.com", Status = true });
                provider.Insert(TableName, new User { Name = "Inactive User", Email = "inactive@test.com", Status = false });
                provider.Insert(TableName, new User { Name = "Active User 2", Email = "active2@test.com", Status = true });

                var activeUsers = provider.Find(TableName, u => u.Status == true).ToList();

                Assert.AreEqual(2, activeUsers.Count);

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }

        [TestMethod]
        public void Count_ShouldReturnCorrectCount()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "User 1", Email = "user1@test.com" });
                provider.Insert(TableName, new User { Name = "User 2", Email = "user2@test.com" });

                var count = provider.Count(TableName);

                Assert.AreEqual(2, count);

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }

        [TestMethod]
        public void InsertBulk_ShouldInsertAllEntities()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }
                provider.CreateTable(TableName);

                var users = new[]
                {
                    new User { Name = "User 1", Email = "user1@test.com" },
                    new User { Name = "User 2", Email = "user2@test.com" },
                    new User { Name = "User 3", Email = "user3@test.com" }
                };

                provider.InsertBulk(TableName, users);

                Assert.AreEqual(3, provider.Count(TableName));

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }

        [TestMethod]
        public void ExecuteQuery_ShouldExecuteRawQuery()
        {
            SkipIfNotAvailable();

            using (var provider = new PostgreSqlStorageProvider<User>(ConnectionString))
            {
                provider.Connect();

                try { provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\""); } catch { }
                provider.CreateTable(TableName);

                provider.Insert(TableName, new User { Name = "Query User", Email = "query@test.com" });

                var results = provider.ExecuteQuery($"SELECT * FROM \"{TableName}\" WHERE \"Name\" = @Name", new { Name = "Query User" }).ToList();

                Assert.AreEqual(1, results.Count);
                Assert.AreEqual("Query User", results[0].Name);

                // Temizlik
                provider.ExecuteNonQuery($"DROP TABLE IF EXISTS \"{TableName}\"");
            }
        }
    }
}
