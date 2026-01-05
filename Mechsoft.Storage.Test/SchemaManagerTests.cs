using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Schema;

using UniversalStorage.Tests.Models;

namespace UniversalStorage.Tests
{
	/// <summary>
	/// SchemaManager sınıfı için unit testler.
	/// Class'tan şema çıkarma ve şema karşılaştırma işlemlerini test eder.
	/// </summary>
	[TestClass]
	public class SchemaManagerTests
	{
		private SchemaManager _schemaManager;

		/// <summary>
		/// Her test öncesi çalışır
		/// </summary>
		[TestInitialize]
		public void TestInitialize()
		{
			_schemaManager = new SchemaManager();
		}

		#region GetSchema Tests

		/// <summary>
		/// Attribute'lu class'tan şema çıkarma testi
		/// </summary>
		[TestMethod]
		public void GetSchema_WithAttributes_ShouldExtractCorrectSchema()
		{
			// Act
			var schema = _schemaManager.GetSchema<User>();

			// Assert
			Assert.IsNotNull(schema);
			Assert.AreEqual("Users", schema.TableName);
			Assert.AreEqual("Id", schema.PrimaryKeyColumn);

			// Sütun sayısı kontrolü (standart alanlar otomatik eklendi: Name, Status, CreatedDate, UpdatedDate, DeletedDate)
			// User'da zaten Id var, bu yüzden standart Id eklenmez
			// User'da: Id, Username, Email, Age, IsActive, CreatedAt, Balance = 7
			// Standart alanlar: Name, Status, CreatedDate, UpdatedDate, DeletedDate = 5
			// Toplam: 7 + 5 = 12 (ama CreatedAt zaten var, CreatedDate de eklenecek)
			// Username zaten var, Name de eklenecek
			Assert.IsTrue(schema.Columns.Count >= 7);

			// Id sütunu kontrolleri
			var idColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "Id");
			Assert.IsNotNull(idColumn);
			Assert.IsTrue(idColumn.IsPrimaryKey);
			Assert.IsTrue(idColumn.IsAutoIncrement);
			Assert.AreEqual(typeof(int), idColumn.ClrType);

			// Username sütunu kontrolleri
			var usernameColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "Username");
			Assert.IsNotNull(usernameColumn);
			Assert.AreEqual(100, usernameColumn.MaxLength);
			Assert.IsTrue(usernameColumn.IsIndexed);

			// Email sütunu kontrolleri
			var emailColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "Email");
			Assert.IsNotNull(emailColumn);
			Assert.IsTrue(emailColumn.IsUnique);

			// Age sütunu kontrolleri (nullable)
			var ageColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "Age");
			Assert.IsNotNull(ageColumn);
			Assert.IsTrue(ageColumn.IsNullable);

			// IsActive sütunu kontrolleri (default value)
			var isActiveColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "IsActive");
			Assert.IsNotNull(isActiveColumn);
			Assert.AreEqual(true, isActiveColumn.DefaultValue);
		}

		/// <summary>
		/// Convention-based class'tan şema çıkarma testi
		/// </summary>
		[TestMethod]
		public void GetSchema_WithoutAttributes_ShouldUseConventions()
		{
			// Act
			var schema = _schemaManager.GetSchema<Product>();

			// Assert
			Assert.IsNotNull(schema);
			Assert.AreEqual("Product", schema.TableName); // Class adı kullanılır
			Assert.AreEqual("Id", schema.PrimaryKeyColumn); // Convention: Id property'si primary key

			var idColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "Id");
			Assert.IsNotNull(idColumn);
			Assert.IsTrue(idColumn.IsPrimaryKey);
		}

		/// <summary>
		/// Standart alanların otomatik eklenmesi testi
		/// </summary>
		[TestMethod]
		public void GetSchema_ShouldAutomaticallyAddStandardColumns()
		{
			// Act - Product sınıfında standart alanlar yok, otomatik eklenmeli
			var schema = _schemaManager.GetSchema<Product>();

			// Assert - Standart alanların varlığını kontrol et
			// Not: Product zaten Name property'sine sahip, bu yüzden otomatik eklenmez
			// Ama entity'den gelen Name sütunu olmalı
			var nameColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "Name");
			Assert.IsNotNull(nameColumn, "Name alanı olmalı (entity'de var)");
			Assert.AreEqual(typeof(string), nameColumn.ClrType);
			// Product'ta [Column] attribute'u yok, IsNullable string için true

			var statusColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "Status");
			Assert.IsNotNull(statusColumn, "Status alanı otomatik eklenmeli");
			Assert.AreEqual(typeof(bool), statusColumn.ClrType);
			Assert.IsFalse(statusColumn.IsNullable);
			Assert.AreEqual(true, statusColumn.DefaultValue);

			var createdDateColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "CreatedDate");
			Assert.IsNotNull(createdDateColumn, "CreatedDate alanı otomatik eklenmeli");
			Assert.AreEqual(typeof(DateTime), createdDateColumn.ClrType);
			Assert.IsFalse(createdDateColumn.IsNullable);  // NOT NULL, CURRENT_TIMESTAMP ile varsayılan

			var updatedDateColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "UpdatedDate");
			Assert.IsNotNull(updatedDateColumn, "UpdatedDate alanı otomatik eklenmeli");
			Assert.AreEqual(typeof(DateTime?), updatedDateColumn.ClrType);
			Assert.IsTrue(updatedDateColumn.IsNullable);

			var deletedDateColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "DeletedDate");
			Assert.IsNotNull(deletedDateColumn, "DeletedDate alanı otomatik eklenmeli");
			Assert.AreEqual(typeof(DateTime?), deletedDateColumn.ClrType);
			Assert.IsTrue(deletedDateColumn.IsNullable);
		}

		/// <summary>
		/// Standart alanlar zaten varsa tekrar eklenmemeli testi
		/// </summary>
		[TestMethod]
		public void GetSchema_WithExistingStandardColumns_ShouldNotDuplicate()
		{
			// Act - Product sınıfında zaten Name var, tekrar eklenmemeli
			var schema = _schemaManager.GetSchema<Product>();

			// Assert - Name alanı sadece bir kez olmalı
			var nameColumns = schema.Columns.Where(c => c.ColumnName == "Name").ToList();
			Assert.AreEqual(1, nameColumns.Count, "Name alanı sadece bir kez olmalı");

			// Product'ta zaten Id var, standart Id eklenmemeli (çünkü zaten primary key)
			var idColumns = schema.Columns.Where(c => c.ColumnName == "Id").ToList();
			Assert.AreEqual(1, idColumns.Count, "Id alanı sadece bir kez olmalı");
		}

		/// <summary>
		/// Ignore attribute'lu property testi
		/// </summary>
		[TestMethod]
		public void GetSchema_WithIgnoreAttribute_ShouldExcludeProperty()
		{
			// Act
			var schema = _schemaManager.GetSchema<Employee>();

			// Assert
			var fullNameColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "FullName");
			Assert.IsNull(fullNameColumn); // Ignore edilmiş olmalı

			var firstNameColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "FirstName");
			Assert.IsNotNull(firstNameColumn); // Normal property'ler olmalı
		}

		/// <summary>
		/// Guid primary key testi
		/// </summary>
		[TestMethod]
		public void GetSchema_WithGuidPrimaryKey_ShouldExtractCorrectly()
		{
			// Act
			var schema = _schemaManager.GetSchema<Order>();

			// Assert
			Assert.IsNotNull(schema);
			Assert.AreEqual("Orders", schema.TableName);
			Assert.AreEqual("OrderId", schema.PrimaryKeyColumn);

			var orderIdColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "OrderId");
			Assert.IsNotNull(orderIdColumn);
			Assert.IsTrue(orderIdColumn.IsPrimaryKey);
			Assert.IsFalse(orderIdColumn.IsAutoIncrement); // Guid için auto increment false
			Assert.AreEqual(typeof(Guid), orderIdColumn.ClrType);
		}

		/// <summary>
		/// Enum property testi
		/// </summary>
		[TestMethod]
		public void GetSchema_WithEnumProperty_ShouldRecognizeType()
		{
			// Act
			var schema = _schemaManager.GetSchema<Order>();

			// Assert
			var statusColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "Status");
			Assert.IsNotNull(statusColumn);
			Assert.AreEqual(typeof(OrderStatus), statusColumn.ClrType);
		}

		/// <summary>
		/// Custom column name testi
		/// </summary>
		[TestMethod]
		public void GetSchema_WithColumnAttribute_ShouldUseCustomName()
		{
			// Act
			var schema = _schemaManager.GetSchema<Order>();

			// Assert
			// Notes property'si [Column("OrderNotes")] ile işaretli
			var notesColumn = schema.Columns.FirstOrDefault(c => c.ColumnName == "OrderNotes");
			Assert.IsNotNull(notesColumn);
			Assert.IsTrue(notesColumn.IsNullable);
			Assert.AreEqual(500, notesColumn.MaxLength);
		}

		#endregion

		#region CompareSchemas Tests

		/// <summary>
		/// Yeni sütun ekleme değişikliği testi
		/// </summary>
		[TestMethod]
		public void CompareSchemas_WithNewColumn_ShouldDetectAddition()
		{
			// Arrange
			var currentSchema = _schemaManager.GetSchema<CustomerV1>();
			var targetSchema = _schemaManager.GetSchema<CustomerV2>();

			// Act
			var changes = _schemaManager.CompareSchemas(currentSchema, targetSchema).ToList();

			// Assert
			Assert.IsTrue(changes.Count >= 3); // En az 3 yeni sütun eklenmeli

			var addedColumns = changes.Where(c => c.ChangeType == SchemaChangeType.AddColumn).ToList();
			Assert.IsTrue(addedColumns.Any(c => c.ColumnName == "Email"));
			Assert.IsTrue(addedColumns.Any(c => c.ColumnName == "Address"));
			Assert.IsTrue(addedColumns.Any(c => c.ColumnName == "BirthDate"));
		}

		/// <summary>
		/// Sütun silme değişikliği testi
		/// </summary>
		[TestMethod]
		public void CompareSchemas_WithRemovedColumn_ShouldDetectDrop()
		{
			// Arrange
			var currentSchema = _schemaManager.GetSchema<CustomerV2>();
			var targetSchema = _schemaManager.GetSchema<CustomerV1>();

			// Act
			var changes = _schemaManager.CompareSchemas(currentSchema, targetSchema).ToList();

			// Assert
			var droppedColumns = changes.Where(c => c.ChangeType == SchemaChangeType.DropColumn).ToList();
			Assert.IsTrue(droppedColumns.Count >= 3);
			Assert.IsTrue(droppedColumns.Any(c => c.ColumnName == "Email"));
			Assert.IsTrue(droppedColumns.Any(c => c.ColumnName == "Address"));
			Assert.IsTrue(droppedColumns.Any(c => c.ColumnName == "BirthDate"));
		}

		/// <summary>
		/// Aynı şemalar için değişiklik olmamalı
		/// </summary>
		[TestMethod]
		public void CompareSchemas_WithIdenticalSchemas_ShouldReturnNoChanges()
		{
			// Arrange
			var schema1 = _schemaManager.GetSchema<Product>();
			var schema2 = _schemaManager.GetSchema<Product>();

			// Act
			var changes = _schemaManager.CompareSchemas(schema1, schema2).ToList();

			// Assert
			Assert.AreEqual(0, changes.Count);
		}

		/// <summary>
		/// Null şema parametresi testi
		/// </summary>
		[TestMethod]
		[ExpectedException(typeof(ArgumentNullException))]
		public void CompareSchemas_WithNullCurrentSchema_ShouldThrowException()
		{
			// Arrange
			var targetSchema = _schemaManager.GetSchema<User>();

			// Act
			_schemaManager.CompareSchemas(null, targetSchema);

			// Assert - Exception bekleniyor
		}

		/// <summary>
		/// Null hedef şema parametresi testi
		/// </summary>
		[TestMethod]
		[ExpectedException(typeof(ArgumentNullException))]
		public void CompareSchemas_WithNullTargetSchema_ShouldThrowException()
		{
			// Arrange
			var currentSchema = _schemaManager.GetSchema<User>();

			// Act
			_schemaManager.CompareSchemas(currentSchema, null);

			// Assert - Exception bekleniyor
		}

		#endregion

		#region TypeMapper Tests

		/// <summary>
		/// SQLite tip dönüşümü testi
		/// </summary>
		[TestMethod]
		public void TypeMapper_GetDbType_ForSQLite_ShouldReturnCorrectTypes()
		{
			// Act & Assert
			Assert.AreEqual("INTEGER", TypeMapper.GetDbType(typeof(int), TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual("INTEGER", TypeMapper.GetDbType(typeof(long), TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual("INTEGER", TypeMapper.GetDbType(typeof(bool), TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual("TEXT", TypeMapper.GetDbType(typeof(string), TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual("REAL", TypeMapper.GetDbType(typeof(double), TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual("REAL", TypeMapper.GetDbType(typeof(decimal), TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual("DATETIME", TypeMapper.GetDbType(typeof(DateTime), TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual("TEXT", TypeMapper.GetDbType(typeof(Guid), TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual("BLOB", TypeMapper.GetDbType(typeof(byte[]), TypeMapper.DatabaseType.SQLite));
		}

		/// <summary>
		/// MsSQL tip dönüşümü testi
		/// </summary>
		[TestMethod]
		public void TypeMapper_GetDbType_ForMsSql_ShouldReturnCorrectTypes()
		{
			// Act & Assert
			Assert.AreEqual("INT", TypeMapper.GetDbType(typeof(int), TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual("BIGINT", TypeMapper.GetDbType(typeof(long), TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual("BIT", TypeMapper.GetDbType(typeof(bool), TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual("NVARCHAR(255)", TypeMapper.GetDbType(typeof(string), TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual("FLOAT", TypeMapper.GetDbType(typeof(double), TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual("DECIMAL(18,6)", TypeMapper.GetDbType(typeof(decimal), TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual("DATETIME2", TypeMapper.GetDbType(typeof(DateTime), TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual("UNIQUEIDENTIFIER", TypeMapper.GetDbType(typeof(Guid), TypeMapper.DatabaseType.MsSql));
		}

		/// <summary>
		/// Nullable tip dönüşümü testi
		/// </summary>
		[TestMethod]
		public void TypeMapper_GetDbType_ForNullableTypes_ShouldReturnSameAsUnderlyingType()
		{
			// Act & Assert
			Assert.AreEqual(
				TypeMapper.GetDbType(typeof(int), TypeMapper.DatabaseType.SQLite),
				TypeMapper.GetDbType(typeof(int?), TypeMapper.DatabaseType.SQLite));

			Assert.AreEqual(
				TypeMapper.GetDbType(typeof(DateTime), TypeMapper.DatabaseType.MsSql),
				TypeMapper.GetDbType(typeof(DateTime?), TypeMapper.DatabaseType.MsSql));
		}

		/// <summary>
		/// Enum tip dönüşümü testi
		/// </summary>
		[TestMethod]
		public void TypeMapper_GetDbType_ForEnum_ShouldReturnIntegerType()
		{
			// Act & Assert
			Assert.AreEqual("INTEGER", TypeMapper.GetDbType(typeof(OrderStatus), TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual("INT", TypeMapper.GetDbType(typeof(OrderStatus), TypeMapper.DatabaseType.MsSql));
		}

		/// <summary>
		/// String uzunluk parametresi testi
		/// </summary>
		[TestMethod]
		public void TypeMapper_GetDbType_WithMaxLength_ShouldApplyLength()
		{
			// Act & Assert
			Assert.AreEqual("NVARCHAR(100)", TypeMapper.GetDbType(typeof(string), TypeMapper.DatabaseType.MsSql, 100));
			Assert.AreEqual("VARCHAR(50)", TypeMapper.GetDbType(typeof(string), TypeMapper.DatabaseType.DuckDb, 50));
			// SQLite için uzunluk etkisi yok
			Assert.AreEqual("TEXT", TypeMapper.GetDbType(typeof(string), TypeMapper.DatabaseType.SQLite, 100));
		}

		/// <summary>
		/// CLR tip dönüşümü testi (ters dönüşüm)
		/// </summary>
		[TestMethod]
		public void TypeMapper_GetClrType_ShouldReturnCorrectTypes()
		{
			// SQLite
			Assert.AreEqual(typeof(long), TypeMapper.GetClrType("INTEGER", TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual(typeof(string), TypeMapper.GetClrType("TEXT", TypeMapper.DatabaseType.SQLite));
			Assert.AreEqual(typeof(double), TypeMapper.GetClrType("REAL", TypeMapper.DatabaseType.SQLite));

			// MsSQL
			Assert.AreEqual(typeof(int), TypeMapper.GetClrType("INT", TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual(typeof(bool), TypeMapper.GetClrType("BIT", TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual(typeof(string), TypeMapper.GetClrType("NVARCHAR(255)", TypeMapper.DatabaseType.MsSql));
			Assert.AreEqual(typeof(Guid), TypeMapper.GetClrType("UNIQUEIDENTIFIER", TypeMapper.DatabaseType.MsSql));
		}

		#endregion
	}
}
