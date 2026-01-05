using System;

namespace Mechsoft.Storage.Attributes
{
    /// <summary>
    /// Tablo adını belirtmek için kullanılan attribute
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public class TableAttribute : Attribute
    {
        /// <summary>
        /// Tablo adı
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="name">Tablo adı</param>
        public TableAttribute(string name)
        {
            Name = name;
        }
    }

    /// <summary>
    /// Primary key olarak işaretlemek için kullanılan attribute
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class PrimaryKeyAttribute : Attribute
    {
        /// <summary>
        /// Otomatik artan (Identity) olup olmadığı
        /// </summary>
        public bool AutoIncrement { get; set; }

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="autoIncrement">Otomatik artan olsun mu</param>
        public PrimaryKeyAttribute(bool autoIncrement = true)
        {
            AutoIncrement = autoIncrement;
        }
    }

    /// <summary>
    /// Sütun özelliklerini belirtmek için kullanılan attribute
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class ColumnAttribute : Attribute
    {
        /// <summary>
        /// Sütun adı (null ise property adı kullanılır)
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Maksimum uzunluk (string tipler için)
        /// </summary>
        public int MaxLength { get; set; }

        /// <summary>
        /// Veritabanı tipi override (örn: "NVARCHAR(MAX)")
        /// </summary>
        public string DbType { get; set; }

        /// <summary>
        /// Column Sırası
        /// </summary>
        public int Order { get; set; }

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        public ColumnAttribute()
        {
            MaxLength = -1;
        }

        /// <summary>
        /// Parametreli yapıcı metot
        /// </summary>
        /// <param name="name">Sütun adı</param>
        public ColumnAttribute(string name) : this()
        {
            Name = name;
        }
    }

    /// <summary>
    /// Null değer alabilirliği belirtmek için kullanılan attribute
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class NullableAttribute : Attribute
    {
        /// <summary>
        /// Null değer alabilir mi
        /// </summary>
        public bool AllowNull { get; }

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="allowNull">Null değer izni</param>
        public NullableAttribute(bool allowNull = true)
        {
            AllowNull = allowNull;
        }
    }

    /// <summary>
    /// Index oluşturmak için kullanılan attribute
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class IndexAttribute : Attribute
    {
        /// <summary>
        /// Index adı (null ise otomatik oluşturulur)
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Unique index mi
        /// </summary>
        public bool IsUnique { get; set; }

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        public IndexAttribute()
        {
            IsUnique = false;
        }
    }

    /// <summary>
    /// Property'yi veritabanında göz ardı etmek için kullanılan attribute
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class IgnoreAttribute : Attribute
    {
    }

    /// <summary>
    /// Varsayılan değer belirtmek için kullanılan attribute
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class DefaultValueAttribute : Attribute
    {
        /// <summary>
        /// Varsayılan değer
        /// </summary>
        public object Value { get; }

        /// <summary>
        /// SQL ifadesi mi (örn: "GETDATE()")
        /// </summary>
        public bool IsSqlExpression { get; set; }

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="value">Varsayılan değer</param>
        public DefaultValueAttribute(object value)
        {
            Value = value;
            IsSqlExpression = false;
        }
    }

    /// <summary>
    /// Unique constraint belirtmek için kullanılan attribute
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public class UniqueAttribute : Attribute
    {
    }
}
