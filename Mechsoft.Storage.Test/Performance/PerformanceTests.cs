using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mechsoft.Storage;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Performance;
using Mechsoft.Storage.Providers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Mechsoft.Storage.Test.Performance
{
    public class PerformanceTestEntity : BaseEntity
    {
        public int Id { get; set; }
        public string Data { get; set; }
        public decimal Amount { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsActive { get; set; }
    }

    [TestClass]
    public class PerformanceTests
    {
        private string _dbPath;

        [TestInitialize]
        public void Setup()
        {
            _dbPath = Path.Combine(Path.GetTempPath(), $"perf_test_{Guid.NewGuid()}.db");
        }

        [TestCleanup]
        public void Cleanup()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();

            try
            {
                if (File.Exists(_dbPath))
                    File.Delete(_dbPath);
            }
            catch { }
        }

        [TestMethod]
        public void BulkInsert_PerformanceTest()
        {
            const int recordCount = 5000;

            using (var manager = StorageManagerFactory.CreateSqlite<PerformanceTestEntity>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();

                var entities = GenerateEntities(recordCount);

                var sw = Stopwatch.StartNew();
                manager.InsertBulk(entities);
                sw.Stop();

                var count = manager.Count();
                Assert.AreEqual(recordCount, count);

                // 5000 kayıt 5 saniyeden kısa sürmeli (optimize edilmiş bulk insert ile)
                Console.WriteLine($"Bulk Insert {recordCount} kayıt: {sw.ElapsedMilliseconds} ms");
                Assert.IsTrue(sw.ElapsedMilliseconds < 5000, $"Bulk insert çok yavaş: {sw.ElapsedMilliseconds} ms");
            }
        }

        [TestMethod]
        public void BulkInsert_WithOptions_ProgressCallback()
        {
            const int recordCount = 2000;
            int progressCallCount = 0;

            using (var manager = StorageManagerFactory.CreateSqlite<PerformanceTestEntity>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();

                var entities = GenerateEntities(recordCount);
                var options = new BulkOptions
                {
                    BatchSize = 500,
                    UseTransaction = true,
                    ProgressCallback = (current, total) =>
                    {
                        progressCallCount++;
                        Console.WriteLine($"İlerleme: {current}/{total}");
                    }
                };

                var result = manager.InsertBulkWithOptions(entities, options);

                Assert.IsTrue(result.Success);
                Assert.AreEqual(recordCount, result.AffectedRows);
                Assert.IsTrue(progressCallCount > 0, "Progress callback çağrılmalı");
                Console.WriteLine($"Toplam süre: {result.ElapsedMilliseconds} ms, Batch sayısı: {result.BatchCount}");
            }
        }

        [TestMethod]
        public async Task AsyncOperations_Work()
        {
            using (var manager = StorageManagerFactory.CreateSqlite<PerformanceTestEntity>(_dbPath))
            {
                await manager.ConnectAsync();
                manager.CreateTable();

                var entity = new PerformanceTestEntity
                {
                    Data = "Async Test",
                    Amount = 100.50m,
                    CreatedAt = DateTime.Now,
                    IsActive = true
                };

                // Async insert
                var id = await manager.InsertAsync(entity);
                Assert.IsNotNull(id);

                // Async get
                var retrieved = await manager.GetByIdAsync(id);
                Assert.IsNotNull(retrieved);
                Assert.AreEqual("Async Test", retrieved.Data);

                // Async count
                var count = await manager.CountAsync();
                Assert.AreEqual(1, count);

                // Async update
                retrieved.Data = "Updated Async";
                var updated = await manager.UpdateAsync(retrieved);
                Assert.IsTrue(updated);

                // Async find
                var found = await manager.FindAsync(e => e.Data == "Updated Async");
                Assert.AreEqual(1, found.Count());

                // Async delete
                var deleted = await manager.DeleteAsync(id);
                Assert.IsTrue(deleted);

                count = await manager.CountAsync();
                Assert.AreEqual(0, count);
            }
        }

        [TestMethod]
        public void Paging_Works()
        {
            const int totalRecords = 100;
            const int pageSize = 10;

            using (var manager = StorageManagerFactory.CreateSqlite<PerformanceTestEntity>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();

                var entities = GenerateEntities(totalRecords);
                manager.InsertBulk(entities);

                // Sayfa 1
                var page1 = manager.GetPaged(1, pageSize);
                Assert.AreEqual(pageSize, page1.Items.Count);
                Assert.AreEqual(1, page1.PageNumber);
                Assert.AreEqual(totalRecords, page1.TotalCount);
                Assert.AreEqual(10, page1.TotalPages);
                Assert.IsFalse(page1.HasPreviousPage);
                Assert.IsTrue(page1.HasNextPage);

                // Sayfa 5
                var page5 = manager.GetPaged(5, pageSize);
                Assert.AreEqual(pageSize, page5.Items.Count);
                Assert.AreEqual(5, page5.PageNumber);
                Assert.IsTrue(page5.HasPreviousPage);
                Assert.IsTrue(page5.HasNextPage);

                // Son sayfa
                var lastPage = manager.GetPaged(10, pageSize);
                Assert.AreEqual(pageSize, lastPage.Items.Count);
                Assert.IsTrue(lastPage.HasPreviousPage);
                Assert.IsFalse(lastPage.HasNextPage);
            }
        }

        [TestMethod]
        public void Paging_WithPredicate_Works()
        {
            const int totalRecords = 100;

            using (var manager = StorageManagerFactory.CreateSqlite<PerformanceTestEntity>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();

                var entities = GenerateEntities(totalRecords);
                // Her 2. kayıt aktif olsun
                for (int i = 0; i < entities.Count; i++)
                {
                    entities[i].IsActive = i % 2 == 0;
                }
                manager.InsertBulk(entities);

                // Sadece aktif olanları say
                var pagedActive = manager.GetPaged(1, 10, e => e.IsActive);
                Assert.AreEqual(50, pagedActive.TotalCount); // 100'ün yarısı aktif
                Assert.AreEqual(5, pagedActive.TotalPages);
            }
        }

        [TestMethod]
        public void BatchOperation_Works()
        {
            using (var manager = StorageManagerFactory.CreateSqlite<PerformanceTestEntity>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();

                // Batch işlem başlat
                using (var batch = manager.BeginBatch())
                {
                    // 10 insert ekle
                    for (int i = 0; i < 10; i++)
                    {
                        batch.Insert(new PerformanceTestEntity
                        {
                            Name = $"Entity {i}",
                            Data = $"Batch Item {i}",
                            Amount = i * 10,
                            CreatedAt = DateTime.Now,
                            IsActive = true
                        });
                    }

                    // Execute et
                    var affected = batch.Execute();
                    Assert.AreEqual(10, affected);
                }

                Assert.AreEqual(10, manager.Count());

                // Update ve Delete batch
                var items = manager.GetAll().ToList();
                using (var batch = manager.BeginBatch())
                {
                    // İlk 5'ini güncelle
                    for (int i = 0; i < 5; i++)
                    {
                        items[i].Data = "Updated " + items[i].Data;
                        batch.Update(items[i]);
                    }

                    // Son 5'ini sil
                    for (int i = 5; i < 10; i++)
                    {
                        batch.Delete(items[i].Id);
                    }

                    var affected = batch.Execute();
                    Assert.AreEqual(10, affected); // 5 update + 5 delete
                }

                Assert.AreEqual(5, manager.Count());
            }
        }

        [TestMethod]
        public void Transaction_WithBulkInsert_Rollback()
        {
            using (var manager = StorageManagerFactory.CreateSqlite<PerformanceTestEntity>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();

                manager.BeginTransaction();

                try
                {
                    var entities = GenerateEntities(100);
                    manager.InsertBulk(entities);

                    // Simüle edilmiş hata
                    throw new Exception("Simulated error");
                }
                catch
                {
                    manager.Rollback();
                }

                // Rollback sonrası kayıt olmamalı
                Assert.AreEqual(0, manager.Count());
            }
        }

        [TestMethod]
        public void Transaction_WithBulkInsert_Commit()
        {
            using (var manager = StorageManagerFactory.CreateSqlite<PerformanceTestEntity>(_dbPath))
            {
                manager.Connect();
                manager.CreateTable();

                manager.BeginTransaction();

                var entities = GenerateEntities(100);
                manager.InsertBulk(entities);

                manager.Commit();

                // Commit sonrası kayıtlar mevcut olmalı
                Assert.AreEqual(100, manager.Count());
            }
        }

        [TestMethod]
        public void ConnectionPool_Works()
        {
            using (var pool = new SqliteConnectionPool($"Data Source={_dbPath}", minPoolSize: 2, maxPoolSize: 5))
            {
                Assert.AreEqual(2, pool.CurrentPoolSize);

                // Birden fazla bağlantı al
                var connections = new List<PooledConnection<System.Data.SQLite.SQLiteConnection>>();
                for (int i = 0; i < 3; i++)
                {
                    connections.Add(pool.GetConnection());
                }

                Assert.AreEqual(3, pool.CurrentPoolSize);
                Assert.AreEqual(0, pool.AvailableConnections);

                // Bağlantıları geri ver
                foreach (var conn in connections)
                {
                    conn.Dispose();
                }

                Assert.AreEqual(3, pool.AvailableConnections);
            }
        }

        [TestMethod]
        public async Task AsyncPaging_Works()
        {
            const int totalRecords = 50;

            using (var manager = StorageManagerFactory.CreateSqlite<PerformanceTestEntity>(_dbPath))
            {
                await manager.ConnectAsync();
                manager.CreateTable();

                var entities = GenerateEntities(totalRecords);
                await manager.InsertBulkAsync(entities);

                var page = await manager.GetPagedAsync(1, 10);
                Assert.AreEqual(10, page.Items.Count);
                Assert.AreEqual(totalRecords, page.TotalCount);
            }
        }

        [TestMethod]
        public void BulkOperations_Batch_Extension()
        {
            var items = Enumerable.Range(1, 25).ToList();

            var batches = items.Batch(10).ToList();

            Assert.AreEqual(3, batches.Count);
            Assert.AreEqual(10, batches[0].Count);
            Assert.AreEqual(10, batches[1].Count);
            Assert.AreEqual(5, batches[2].Count);
        }

        private List<PerformanceTestEntity> GenerateEntities(int count)
        {
            var entities = new List<PerformanceTestEntity>();
            var random = new Random(42); // Sabit seed ile tutarlı sonuçlar

            for (int i = 0; i < count; i++)
            {
                entities.Add(new PerformanceTestEntity
                {
                    Data = $"Test Data {i} - {Guid.NewGuid():N}",
                    Amount = (decimal)(random.NextDouble() * 10000),
                    CreatedAt = DateTime.Now.AddDays(-random.Next(365)),
                    IsActive = random.Next(2) == 1
                });
            }

            return entities;
        }
    }
}
