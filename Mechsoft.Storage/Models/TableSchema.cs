using System.Collections.Generic;

namespace Mechsoft.Storage.Models
{
    /// <summary>
    /// Tablo şema bilgilerini tutan sınıf
    /// </summary>
    public class TableSchema
    {
        /// <summary>
        /// Tablo adı
        /// </summary>
        public string TableName { get; set; }

        /// <summary>
        /// Tablo sütunları
        /// </summary>
        public List<ColumnSchema> Columns { get; set; }

        /// <summary>
        /// Primary key sütun adı
        /// </summary>
        public string PrimaryKeyColumn { get; set; }

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        public TableSchema()
        {
            Columns = new List<ColumnSchema>();
        }

        /// <summary>
        /// Parametreli yapıcı metot
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        public TableSchema(string tableName) : this()
        {
            TableName = tableName;
        }
    }

    /// <summary>
    /// Sütun şema bilgilerini tutan sınıf
    /// </summary>
    public class ColumnSchema
    {
        /// <summary>
        /// Sütun adı
        /// </summary>
        public string ColumnName { get; set; }

        /// <summary>
        /// .NET veri tipi
        /// </summary>
        public System.Type ClrType { get; set; }

        /// <summary>
        /// Veritabanı veri tipi (provider'a özgü)
        /// </summary>
        public string DbType { get; set; }

        /// <summary>
        /// Null değer alabilir mi
        /// </summary>
        public bool IsNullable { get; set; }

        /// <summary>
        /// Primary key mi
        /// </summary>
        public bool IsPrimaryKey { get; set; }

        /// <summary>
        /// Otomatik artan mı (Identity)
        /// </summary>
        public bool IsAutoIncrement { get; set; }

        /// <summary>
        /// Maksimum uzunluk (string tipler için)
        /// </summary>
        public int? MaxLength { get; set; }

        /// <summary>
        /// Varsayılan değer
        /// </summary>
        public object DefaultValue { get; set; }

        /// <summary>
        /// Index oluşturulacak mı
        /// </summary>
        public bool IsIndexed { get; set; }

        /// <summary>
        /// Unique constraint var mı
        /// </summary>
        public bool IsUnique { get; set; }

		/// <summary>
		/// Column oluşturulurken sırası
		/// </summary>
		public int Order { get; set; }
	}

    /// <summary>
    /// Şema değişiklik türleri
    /// </summary>
    public enum SchemaChangeType
    {
        /// <summary>
        /// Yeni sütun ekleme
        /// </summary>
        AddColumn,

        /// <summary>
        /// Sütun silme
        /// </summary>
        DropColumn,

        /// <summary>
        /// Sütun tipi değiştirme
        /// </summary>
        AlterColumnType,

        /// <summary>
        /// Sütunu nullable yapma
        /// </summary>
        AlterColumnNullable,

        /// <summary>
        /// Index ekleme
        /// </summary>
        AddIndex,

        /// <summary>
        /// Index silme
        /// </summary>
        DropIndex,

        /// <summary>
        /// Sütun yeniden adlandırma
        /// </summary>
        RenameColumn
    }

    /// <summary>
    /// Şema değişikliği bilgisini tutan sınıf
    /// </summary>
    public class SchemaChange
    {
        /// <summary>
        /// Değişiklik türü
        /// </summary>
        public SchemaChangeType ChangeType { get; set; }

        /// <summary>
        /// Etkilenen sütun adı
        /// </summary>
        public string ColumnName { get; set; }

        /// <summary>
        /// Yeni sütun bilgisi (ekleme/değiştirme için)
        /// </summary>
        public ColumnSchema NewColumn { get; set; }

        /// <summary>
        /// Eski sütun bilgisi (karşılaştırma için)
        /// </summary>
        public ColumnSchema OldColumn { get; set; }

        /// <summary>
        /// Değişiklik açıklaması
        /// </summary>
        public string Description { get; set; }
    }
}
