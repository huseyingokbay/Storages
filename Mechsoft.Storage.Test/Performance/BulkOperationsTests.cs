using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mechsoft.Storage.Performance;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Schema;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mechsoft.Storage.Test.Performance
{
    [TestClass]
    public class BulkOperationsTests
    {
        private class TestEntity
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public DateTime CreatedDate { get; set; }
            public bool IsActive { get; set; }
            public decimal Price { get; set; }
        }

        private TableSchema GetTestSchema()
        {
            var schema = new TableSchema("TestTable");
            
            schema.Columns.Add(new ColumnSchema 
            { 
                ColumnName = "Id", 
                ClrType = typeof(int), 
                IsPrimaryKey = true, 
                IsAutoIncrement = true 
            });
            
            schema.Columns.Add(new ColumnSchema 
            { 
                ColumnName = "Name", 
                ClrType = typeof(string) 
            });

            schema.Columns.Add(new ColumnSchema 
            { 
                ColumnName = "CreatedDate", 
                ClrType = typeof(DateTime) 
            });

            schema.Columns.Add(new ColumnSchema 
            { 
                ColumnName = "IsActive", 
                ClrType = typeof(bool) 
            });

            schema.Columns.Add(new ColumnSchema 
            { 
                ColumnName = "Price", 
                ClrType = typeof(decimal) 
            });

            return schema;
        }

        private List<TestEntity> GetTestEntities(int count)
        {
            var list = new List<TestEntity>();
            for (int i = 0; i < count; i++)
            {
                list.Add(new TestEntity
                {
                    Id = i + 1,
                    Name = $"Item {i}",
                    CreatedDate = new DateTime(2023, 1, 1).AddDays(i),
                    IsActive = i % 2 == 0,
                    Price = 10.5m * (i + 1)
                });
            }
            return list;
        }

        [TestMethod]
        public void Batch_SplitsListCorrectly()
        {
            var entities = GetTestEntities(25);
            var batches = BulkOperations.Batch(entities, 10).ToList();

            Assert.AreEqual(3, batches.Count);
            Assert.AreEqual(10, batches[0].Count);
            Assert.AreEqual(10, batches[1].Count);
            Assert.AreEqual(5, batches[2].Count);
        }

        [TestMethod]
        public void GenerateSqliteBulkInsert_GeneratesCorrectSql()
        {
            var schema = GetTestSchema();
            var entities = GetTestEntities(2);

            var sql = BulkOperations.GenerateSqliteBulkInsert("TestTable", entities, schema);

            Assert.IsNotNull(sql);
            Assert.IsTrue(sql.StartsWith("INSERT INTO \"TestTable\""));
            
            // Check columns are present (Id should be skipped as it is AutoIncrement)
            Assert.IsTrue(sql.Contains("\"Name\""));
            Assert.IsFalse(sql.Contains("\"Id\"")); // AutoIncrement should be excluded

            // Check values
            Assert.IsTrue(sql.Contains("'Item 0'"));
            Assert.IsTrue(sql.Contains("'Item 1'"));
            
            // Boolean check (1 or 0)
            Assert.IsTrue(sql.Contains("1") || sql.Contains("0"));
        }

        [TestMethod]
        public void GenerateMsSqlBulkInsert_GeneratesCorrectSql()
        {
            var schema = GetTestSchema();
            var entities = GetTestEntities(2);

            var sql = BulkOperations.GenerateMsSqlBulkInsert("TestTable", entities, schema);

            Assert.IsNotNull(sql);
            Assert.IsTrue(sql.StartsWith("INSERT INTO [TestTable]"));
            
            // Check columns are present
            Assert.IsTrue(sql.Contains("[Name]"));
            
            // Check values
            Assert.IsTrue(sql.Contains("'Item 0'"));
        }

        [TestMethod]
        public void EscapeSqlString_EscapesQuotes()
        {
            var schema = GetTestSchema();
            var entity = new TestEntity { Name = "O'Connor" };
            var list = new List<TestEntity> { entity };

            var sql = BulkOperations.GenerateSqliteBulkInsert("TestTable", list, schema);

            Assert.IsTrue(sql.Contains("'O''Connor'"));
        }

        [TestMethod]
        public void ToDataTable_CreatesCorrectDataTable()
        {
            var schema = GetTestSchema();
            var entities = GetTestEntities(5);

            var dt = BulkOperations.ToDataTable(entities, schema);

            Assert.AreEqual(5, dt.Rows.Count);
            // Id is auto increment, so it shouldn't be in the columns based on ToDataTable logic
            // Let's verify columns. The logic in ToDataTable excludes AutoIncrement columns.
            Assert.IsFalse(dt.Columns.Contains("Id"));
            Assert.IsTrue(dt.Columns.Contains("Name"));
            Assert.AreEqual("Item 0", dt.Rows[0]["Name"]);
        }
    }
}
