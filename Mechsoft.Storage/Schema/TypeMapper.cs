using System;
using System.Collections.Generic;

namespace Mechsoft.Storage.Schema
{
    /// <summary>
    /// .NET tiplerini veritabanı tiplerine dönüştüren yardımcı sınıf.
    /// Her provider için farklı tip eşlemeleri sağlar.
    /// </summary>
    public static class TypeMapper
    {
        /// <summary>
        /// Desteklenen veritabanı türleri
        /// </summary>
        public enum DatabaseType
        {
            SQLite,
            MsSql,
            LiteDb,
            DuckDb,
            FileStorage,
            PostgreSql,
            MySql,
            MongoDB,
            Oracle,
            Redis,
            CosmosDb,
            Firebird,
            InMemory
        }

        /// <summary>
        /// SQLite tip eşlemeleri
        /// </summary>
        private static readonly Dictionary<Type, string> SqliteTypeMap = new Dictionary<Type, string>
        {
            { typeof(int), "INTEGER" },
            { typeof(long), "INTEGER" },
            { typeof(short), "INTEGER" },
            { typeof(byte), "INTEGER" },
            { typeof(bool), "INTEGER" },
            { typeof(float), "REAL" },
            { typeof(double), "REAL" },
            { typeof(decimal), "REAL" },
            { typeof(string), "TEXT" },
            { typeof(char), "TEXT" },
            { typeof(DateTime), "DATETIME" },
            { typeof(DateTimeOffset), "DATETIME" },
            { typeof(TimeSpan), "TEXT" },
            { typeof(Guid), "TEXT" },
            { typeof(byte[]), "BLOB" }
        };

        /// <summary>
        /// MS SQL tip eşlemeleri
        /// </summary>
        private static readonly Dictionary<Type, string> MsSqlTypeMap = new Dictionary<Type, string>
        {
            { typeof(int), "INT" },
            { typeof(long), "BIGINT" },
            { typeof(short), "SMALLINT" },
            { typeof(byte), "TINYINT" },
            { typeof(bool), "BIT" },
            { typeof(float), "REAL" },
            { typeof(double), "FLOAT" },
            { typeof(decimal), "DECIMAL(18,6)" },
            { typeof(string), "NVARCHAR(255)" },
            { typeof(char), "NCHAR(1)" },
            { typeof(DateTime), "DATETIME2" },
            { typeof(DateTimeOffset), "DATETIMEOFFSET" },
            { typeof(TimeSpan), "TIME" },
            { typeof(Guid), "UNIQUEIDENTIFIER" },
            { typeof(byte[]), "VARBINARY(MAX)" }
        };

        /// <summary>
        /// DuckDB tip eşlemeleri
        /// </summary>
        private static readonly Dictionary<Type, string> DuckDbTypeMap = new Dictionary<Type, string>
        {
            { typeof(int), "INTEGER" },
            { typeof(long), "BIGINT" },
            { typeof(short), "SMALLINT" },
            { typeof(byte), "TINYINT" },
            { typeof(bool), "BOOLEAN" },
            { typeof(float), "REAL" },
            { typeof(double), "DOUBLE" },
            { typeof(decimal), "DECIMAL(18,6)" },
            { typeof(string), "VARCHAR" },
            { typeof(char), "VARCHAR(1)" },
            { typeof(DateTime), "TIMESTAMP" },
            { typeof(DateTimeOffset), "TIMESTAMPTZ" },
            { typeof(TimeSpan), "INTERVAL" },
            { typeof(Guid), "UUID" },
            { typeof(byte[]), "BLOB" }
        };

        /// <summary>
        /// PostgreSQL tip eşlemeleri
        /// </summary>
        private static readonly Dictionary<Type, string> PostgreSqlTypeMap = new Dictionary<Type, string>
        {
            { typeof(int), "INTEGER" },
            { typeof(long), "BIGINT" },
            { typeof(short), "SMALLINT" },
            { typeof(byte), "SMALLINT" },
            { typeof(bool), "BOOLEAN" },
            { typeof(float), "REAL" },
            { typeof(double), "DOUBLE PRECISION" },
            { typeof(decimal), "NUMERIC(18,6)" },
            { typeof(string), "VARCHAR(255)" },
            { typeof(char), "CHAR(1)" },
            { typeof(DateTime), "TIMESTAMP" },
            { typeof(DateTimeOffset), "TIMESTAMPTZ" },
            { typeof(TimeSpan), "INTERVAL" },
            { typeof(Guid), "UUID" },
            { typeof(byte[]), "BYTEA" }
        };

        /// <summary>
        /// MySQL tip eşlemeleri
        /// </summary>
        private static readonly Dictionary<Type, string> MySqlTypeMap = new Dictionary<Type, string>
        {
            { typeof(int), "INT" },
            { typeof(long), "BIGINT" },
            { typeof(short), "SMALLINT" },
            { typeof(byte), "TINYINT UNSIGNED" },
            { typeof(bool), "TINYINT(1)" },
            { typeof(float), "FLOAT" },
            { typeof(double), "DOUBLE" },
            { typeof(decimal), "DECIMAL(18,6)" },
            { typeof(string), "VARCHAR(255)" },
            { typeof(char), "CHAR(1)" },
            { typeof(DateTime), "DATETIME" },
            { typeof(DateTimeOffset), "DATETIME" },
            { typeof(TimeSpan), "TIME" },
            { typeof(Guid), "CHAR(36)" },
            { typeof(byte[]), "LONGBLOB" }
        };

        /// <summary>
        /// Oracle tip eşlemeleri
        /// </summary>
        private static readonly Dictionary<Type, string> OracleTypeMap = new Dictionary<Type, string>
        {
            { typeof(int), "NUMBER(10)" },
            { typeof(long), "NUMBER(19)" },
            { typeof(short), "NUMBER(5)" },
            { typeof(byte), "NUMBER(3)" },
            { typeof(bool), "NUMBER(1)" },
            { typeof(float), "BINARY_FLOAT" },
            { typeof(double), "BINARY_DOUBLE" },
            { typeof(decimal), "NUMBER(18,6)" },
            { typeof(string), "NVARCHAR2(255)" },
            { typeof(char), "NCHAR(1)" },
            { typeof(DateTime), "TIMESTAMP" },
            { typeof(DateTimeOffset), "TIMESTAMP WITH TIME ZONE" },
            { typeof(TimeSpan), "INTERVAL DAY TO SECOND" },
            { typeof(Guid), "RAW(16)" },
            { typeof(byte[]), "BLOB" }
        };

        /// <summary>
        /// Firebird tip eşlemeleri
        /// </summary>
        private static readonly Dictionary<Type, string> FirebirdTypeMap = new Dictionary<Type, string>
        {
            { typeof(int), "INTEGER" },
            { typeof(long), "BIGINT" },
            { typeof(short), "SMALLINT" },
            { typeof(byte), "SMALLINT" },
            { typeof(bool), "SMALLINT" },
            { typeof(float), "FLOAT" },
            { typeof(double), "DOUBLE PRECISION" },
            { typeof(decimal), "DECIMAL(18,6)" },
            { typeof(string), "VARCHAR(255)" },
            { typeof(char), "CHAR(1)" },
            { typeof(DateTime), "TIMESTAMP" },
            { typeof(DateTimeOffset), "TIMESTAMP" },
            { typeof(TimeSpan), "TIME" },
            { typeof(Guid), "CHAR(36)" },
            { typeof(byte[]), "BLOB" }
        };

        /// <summary>
        /// .NET tipini belirtilen veritabanı tipine dönüştürür
        /// </summary>
        /// <param name="clrType">.NET tipi</param>
        /// <param name="dbType">Hedef veritabanı türü</param>
        /// <param name="maxLength">String için maksimum uzunluk</param>
        /// <returns>Veritabanı tip adı</returns>
        public static string GetDbType(Type clrType, DatabaseType dbType, int? maxLength = null)
        {
            // Nullable wrapper'ı kaldır
            var underlyingType = Nullable.GetUnderlyingType(clrType) ?? clrType;

            // Enum tiplerini int olarak işle
            if (underlyingType.IsEnum)
                underlyingType = typeof(int);

            Dictionary<Type, string> typeMap;
            switch (dbType)
            {
                case DatabaseType.SQLite:
                    typeMap = SqliteTypeMap;
                    break;
                case DatabaseType.MsSql:
                    typeMap = MsSqlTypeMap;
                    break;
                case DatabaseType.DuckDb:
                    typeMap = DuckDbTypeMap;
                    break;
                case DatabaseType.PostgreSql:
                    typeMap = PostgreSqlTypeMap;
                    break;
                case DatabaseType.MySql:
                    typeMap = MySqlTypeMap;
                    break;
                case DatabaseType.Oracle:
                    typeMap = OracleTypeMap;
                    break;
                case DatabaseType.Firebird:
                    typeMap = FirebirdTypeMap;
                    break;
                case DatabaseType.LiteDb:
                case DatabaseType.FileStorage:
                case DatabaseType.MongoDB:
                case DatabaseType.Redis:
                case DatabaseType.CosmosDb:
                case DatabaseType.InMemory:
                    // Bu provider'lar için tip dönüşümü gerekmez
                    return underlyingType.Name;
                default:
                    throw new ArgumentException($"Desteklenmeyen veritabanı türü: {dbType}");
            }

            if (!typeMap.TryGetValue(underlyingType, out string dbTypeName))
            {
                // Bilinmeyen tipler için TEXT/NVARCHAR kullan
                dbTypeName = dbType == DatabaseType.MsSql ? "NVARCHAR(MAX)" : "TEXT";
            }

            // String için maxLength ayarla
            if (underlyingType == typeof(string) && maxLength.HasValue && maxLength.Value > 0)
            {
                switch (dbType)
                {
                    case DatabaseType.MsSql:
                        dbTypeName = $"NVARCHAR({maxLength.Value})";
                        break;
                    case DatabaseType.DuckDb:
                    case DatabaseType.PostgreSql:
                        dbTypeName = $"VARCHAR({maxLength.Value})";
                        break;
                    case DatabaseType.MySql:
                        dbTypeName = $"VARCHAR({maxLength.Value})";
                        break;
                    case DatabaseType.Oracle:
                        dbTypeName = $"NVARCHAR2({maxLength.Value})";
                        break;
                    case DatabaseType.Firebird:
                        dbTypeName = $"VARCHAR({maxLength.Value})";
                        break;
                    // SQLite için uzunluk kısıtlaması yok
                }
            }

            return dbTypeName;
        }

        /// <summary>
        /// Veritabanı tip adından .NET tipine dönüştürür
        /// </summary>
        /// <param name="dbTypeName">Veritabanı tip adı</param>
        /// <param name="dbType">Kaynak veritabanı türü</param>
        /// <returns>.NET tipi</returns>
        public static Type GetClrType(string dbTypeName, DatabaseType dbType)
        {
            if (string.IsNullOrEmpty(dbTypeName))
                return typeof(object);

            var normalizedType = dbTypeName.ToUpperInvariant().Trim();

            // Parantez içindeki kısmı kaldır (örn: NVARCHAR(255) -> NVARCHAR)
            var parenIndex = normalizedType.IndexOf('(');
            if (parenIndex > 0)
                normalizedType = normalizedType.Substring(0, parenIndex);

            // SQLite tip eşlemeleri
            if (dbType == DatabaseType.SQLite)
            {
                switch (normalizedType)
                {
                    case "INTEGER":
                        return typeof(long);
                    case "REAL":
                        return typeof(double);
                    case "TEXT":
                        return typeof(string);
                    case "BLOB":
                        return typeof(byte[]);
                    case "DATETIME":
                        return typeof(DateTime);
                    default:
                        return typeof(string);
                }
            }

            // MsSQL tip eşlemeleri
            if (dbType == DatabaseType.MsSql)
            {
                switch (normalizedType)
                {
                    case "INT":
                        return typeof(int);
                    case "BIGINT":
                        return typeof(long);
                    case "SMALLINT":
                        return typeof(short);
                    case "TINYINT":
                        return typeof(byte);
                    case "BIT":
                        return typeof(bool);
                    case "REAL":
                        return typeof(float);
                    case "FLOAT":
                        return typeof(double);
                    case "DECIMAL":
                    case "NUMERIC":
                    case "MONEY":
                        return typeof(decimal);
                    case "NVARCHAR":
                    case "VARCHAR":
                    case "NCHAR":
                    case "CHAR":
                    case "TEXT":
                    case "NTEXT":
                        return typeof(string);
                    case "DATETIME":
                    case "DATETIME2":
                    case "DATE":
                    case "SMALLDATETIME":
                        return typeof(DateTime);
                    case "DATETIMEOFFSET":
                        return typeof(DateTimeOffset);
                    case "TIME":
                        return typeof(TimeSpan);
                    case "UNIQUEIDENTIFIER":
                        return typeof(Guid);
                    case "VARBINARY":
                    case "BINARY":
                    case "IMAGE":
                        return typeof(byte[]);
                    default:
                        return typeof(string);
                }
            }

            // DuckDB tip eşlemeleri
            if (dbType == DatabaseType.DuckDb)
            {
                switch (normalizedType)
                {
                    case "INTEGER":
                    case "INT":
                        return typeof(int);
                    case "BIGINT":
                        return typeof(long);
                    case "SMALLINT":
                        return typeof(short);
                    case "TINYINT":
                        return typeof(byte);
                    case "BOOLEAN":
                        return typeof(bool);
                    case "REAL":
                    case "FLOAT":
                        return typeof(float);
                    case "DOUBLE":
                        return typeof(double);
                    case "DECIMAL":
                        return typeof(decimal);
                    case "VARCHAR":
                    case "STRING":
                        return typeof(string);
                    case "TIMESTAMP":
                    case "DATE":
                        return typeof(DateTime);
                    case "TIMESTAMPTZ":
                        return typeof(DateTimeOffset);
                    case "INTERVAL":
                        return typeof(TimeSpan);
                    case "UUID":
                        return typeof(Guid);
                    case "BLOB":
                        return typeof(byte[]);
                    default:
                        return typeof(string);
                }
            }

            // PostgreSQL tip eşlemeleri
            if (dbType == DatabaseType.PostgreSql)
            {
                switch (normalizedType)
                {
                    case "INTEGER":
                    case "INT":
                    case "INT4":
                    case "SERIAL":
                        return typeof(int);
                    case "BIGINT":
                    case "INT8":
                    case "BIGSERIAL":
                        return typeof(long);
                    case "SMALLINT":
                    case "INT2":
                        return typeof(short);
                    case "BOOLEAN":
                    case "BOOL":
                        return typeof(bool);
                    case "REAL":
                    case "FLOAT4":
                        return typeof(float);
                    case "DOUBLE PRECISION":
                    case "FLOAT8":
                        return typeof(double);
                    case "NUMERIC":
                    case "DECIMAL":
                        return typeof(decimal);
                    case "VARCHAR":
                    case "CHARACTER VARYING":
                    case "TEXT":
                    case "CHAR":
                    case "CHARACTER":
                        return typeof(string);
                    case "TIMESTAMP":
                    case "TIMESTAMP WITHOUT TIME ZONE":
                    case "DATE":
                        return typeof(DateTime);
                    case "TIMESTAMPTZ":
                    case "TIMESTAMP WITH TIME ZONE":
                        return typeof(DateTimeOffset);
                    case "INTERVAL":
                    case "TIME":
                        return typeof(TimeSpan);
                    case "UUID":
                        return typeof(Guid);
                    case "BYTEA":
                        return typeof(byte[]);
                    default:
                        return typeof(string);
                }
            }

            // MySQL tip eşlemeleri
            if (dbType == DatabaseType.MySql)
            {
                switch (normalizedType)
                {
                    case "INT":
                    case "INTEGER":
                        return typeof(int);
                    case "BIGINT":
                        return typeof(long);
                    case "SMALLINT":
                    case "MEDIUMINT":
                        return typeof(short);
                    case "TINYINT":
                        return typeof(byte);
                    case "BIT":
                        return typeof(bool);
                    case "FLOAT":
                        return typeof(float);
                    case "DOUBLE":
                        return typeof(double);
                    case "DECIMAL":
                    case "NUMERIC":
                        return typeof(decimal);
                    case "VARCHAR":
                    case "CHAR":
                    case "TEXT":
                    case "TINYTEXT":
                    case "MEDIUMTEXT":
                    case "LONGTEXT":
                        return typeof(string);
                    case "DATETIME":
                    case "TIMESTAMP":
                    case "DATE":
                        return typeof(DateTime);
                    case "TIME":
                        return typeof(TimeSpan);
                    case "BLOB":
                    case "TINYBLOB":
                    case "MEDIUMBLOB":
                    case "LONGBLOB":
                    case "BINARY":
                    case "VARBINARY":
                        return typeof(byte[]);
                    default:
                        return typeof(string);
                }
            }

            // Oracle tip eşlemeleri
            if (dbType == DatabaseType.Oracle)
            {
                switch (normalizedType)
                {
                    case "NUMBER":
                        return typeof(decimal);
                    case "INTEGER":
                    case "INT":
                        return typeof(int);
                    case "BINARY_FLOAT":
                        return typeof(float);
                    case "BINARY_DOUBLE":
                        return typeof(double);
                    case "VARCHAR2":
                    case "NVARCHAR2":
                    case "CHAR":
                    case "NCHAR":
                    case "CLOB":
                    case "NCLOB":
                        return typeof(string);
                    case "DATE":
                    case "TIMESTAMP":
                        return typeof(DateTime);
                    case "TIMESTAMP WITH TIME ZONE":
                    case "TIMESTAMP WITH LOCAL TIME ZONE":
                        return typeof(DateTimeOffset);
                    case "INTERVAL DAY TO SECOND":
                    case "INTERVAL YEAR TO MONTH":
                        return typeof(TimeSpan);
                    case "RAW":
                        return typeof(Guid);
                    case "BLOB":
                        return typeof(byte[]);
                    default:
                        return typeof(string);
                }
            }

            // Firebird tip eşlemeleri
            if (dbType == DatabaseType.Firebird)
            {
                switch (normalizedType)
                {
                    case "INTEGER":
                        return typeof(int);
                    case "BIGINT":
                        return typeof(long);
                    case "SMALLINT":
                        return typeof(short);
                    case "FLOAT":
                        return typeof(float);
                    case "DOUBLE PRECISION":
                        return typeof(double);
                    case "DECIMAL":
                    case "NUMERIC":
                        return typeof(decimal);
                    case "VARCHAR":
                    case "CHAR":
                        return typeof(string);
                    case "TIMESTAMP":
                    case "DATE":
                        return typeof(DateTime);
                    case "TIME":
                        return typeof(TimeSpan);
                    case "BLOB":
                        return typeof(byte[]);
                    default:
                        return typeof(string);
                }
            }

            // NoSQL ve InMemory için tip dönüşümü gerekmez
            if (dbType == DatabaseType.MongoDB ||
                dbType == DatabaseType.Redis ||
                dbType == DatabaseType.CosmosDb ||
                dbType == DatabaseType.InMemory ||
                dbType == DatabaseType.LiteDb ||
                dbType == DatabaseType.FileStorage)
            {
                return typeof(object);
            }

            return typeof(object);
        }
    }
}
