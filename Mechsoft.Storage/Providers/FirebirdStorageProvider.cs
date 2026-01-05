using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Schema;
using FirebirdSql.Data.FirebirdClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// Firebird veritabanı için storage provider implementasyonu.
    /// FirebirdSql.Data.FirebirdClient kütüphanesini kullanır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class FirebirdStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private FbConnection _connection;

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "Firebird";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _connection != null && _connection.State == ConnectionState.Open;

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">Firebird bağlantı string'i (örn: "Database=localhost:C:\\data\\mydb.fdb;User=SYSDBA;Password=masterkey")</param>
        public FirebirdStorageProvider(string connectionString) : base(connectionString)
        {
        }

        /// <summary>
        /// Veritabanına bağlantı açar
        /// </summary>
        public override void Connect()
        {
            EnsureNotDisposed();

            if (IsConnected)
                return;

            _connection = new FbConnection(ConnectionString);
            _connection.Open();
        }

        /// <summary>
        /// Veritabanı bağlantısını kapatır
        /// </summary>
        public override void Disconnect()
        {
            if (_connection != null)
            {
                if (_connection.State == ConnectionState.Open)
                    _connection.Close();
                _connection.Dispose();
                _connection = null;
            }
        }

        /// <summary>
        /// Tablonun var olup olmadığını kontrol eder
        /// </summary>
        public override bool TableExists(string tableName)
        {
            EnsureConnected();

            var sql = @"SELECT COUNT(*) FROM RDB$RELATIONS
                        WHERE RDB$RELATION_NAME = @tableName
                        AND RDB$VIEW_BLR IS NULL
                        AND (RDB$SYSTEM_FLAG IS NULL OR RDB$SYSTEM_FLAG = 0)";

            using (var cmd = new FbCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@tableName", tableName.ToUpper());
                return Convert.ToInt64(cmd.ExecuteScalar()) > 0;
            }
        }

        /// <summary>
        /// Verilen class yapısına göre tablo oluşturur
        /// </summary>
        public override void CreateTable(string tableName)
        {
            EnsureConnected();

            var schema = EntitySchema;
            var upperTableName = tableName.ToUpper();

            // Generator (sequence) oluştur (auto increment için)
            var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey && c.IsAutoIncrement);
            if (pkColumn != null)
            {
                var generatorName = $"GEN_{upperTableName}_ID";
                var generatorSql = $"CREATE GENERATOR {generatorName}";

                try
                {
                    using (var cmd = new FbCommand(generatorSql, _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                catch (FbException)
                {
                    // Generator zaten var
                }
            }

            var sb = new StringBuilder();
            sb.Append($"CREATE TABLE {upperTableName} (");

            var columnDefs = new List<string>();

            foreach (var column in schema.Columns.OrderBy(c => c.Order))
            {
                var colDef = new StringBuilder();
                var upperColumnName = column.ColumnName.ToUpper();
                colDef.Append($"{upperColumnName} ");

                // Veritabanı tipini belirle
                var dbType = string.IsNullOrEmpty(column.DbType)
                    ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.Firebird, column.MaxLength)
                    : column.DbType;
                colDef.Append(dbType);

                // Nullable
                if (!column.IsNullable && !column.IsPrimaryKey)
                    colDef.Append(" NOT NULL");

                // Default value
                if (column.DefaultValue != null && !column.IsAutoIncrement)
                {
                    var defaultVal = FormatDefaultValue(column.DefaultValue);
                    colDef.Append($" DEFAULT {defaultVal}");
                }

                columnDefs.Add(colDef.ToString());
            }

            // Primary key constraint
            if (pkColumn != null)
            {
                columnDefs.Add($"CONSTRAINT PK_{upperTableName} PRIMARY KEY ({pkColumn.ColumnName.ToUpper()})");
            }

            // Unique constraints
            foreach (var column in schema.Columns.Where(c => c.IsUnique && !c.IsPrimaryKey))
            {
                columnDefs.Add($"CONSTRAINT UQ_{upperTableName}_{column.ColumnName.ToUpper()} UNIQUE ({column.ColumnName.ToUpper()})");
            }

            sb.Append(string.Join(", ", columnDefs));
            sb.Append(")");

            using (var cmd = new FbCommand(sb.ToString(), _connection))
            {
                cmd.ExecuteNonQuery();
            }

            // Trigger oluştur (auto increment için)
            if (pkColumn != null)
            {
                var triggerName = $"TRG_{upperTableName}_BI";
                var generatorName = $"GEN_{upperTableName}_ID";
                var triggerSql = $@"
                    CREATE TRIGGER {triggerName} FOR {upperTableName}
                    ACTIVE BEFORE INSERT POSITION 0
                    AS
                    BEGIN
                        IF (NEW.{pkColumn.ColumnName.ToUpper()} IS NULL) THEN
                            NEW.{pkColumn.ColumnName.ToUpper()} = GEN_ID({generatorName}, 1);
                    END";

                using (var cmd = new FbCommand(triggerSql, _connection))
                {
                    cmd.ExecuteNonQuery();
                }
            }

            // Index'leri oluştur
            foreach (var column in schema.Columns.Where(c => c.IsIndexed && !c.IsPrimaryKey && !c.IsUnique))
            {
                var indexName = $"IX_{upperTableName}_{column.ColumnName.ToUpper()}";
                var indexSql = $"CREATE INDEX {indexName} ON {upperTableName} ({column.ColumnName.ToUpper()})";

                try
                {
                    using (var cmd = new FbCommand(indexSql, _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                catch (FbException)
                {
                    // Index zaten varsa atla
                }
            }
        }

        /// <summary>
        /// Class'taki değişikliklere göre tabloyu günceller
        /// </summary>
        public override void AlterTable(string tableName)
        {
            EnsureConnected();

            var currentSchema = GetCurrentTableSchema(tableName);
            if (currentSchema == null)
            {
                CreateTable(tableName);
                return;
            }

            var targetSchema = EntitySchema;
            targetSchema.TableName = tableName;

            var changes = SchemaManager.CompareSchemas(currentSchema, targetSchema);

            foreach (var change in changes)
            {
                if (change.ChangeType == SchemaChangeType.AddColumn)
                {
                    var column = change.NewColumn;
                    var dbType = string.IsNullOrEmpty(column.DbType)
                        ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.Firebird, column.MaxLength)
                        : column.DbType;

                    var sb = new StringBuilder();
                    sb.Append($"ALTER TABLE {tableName.ToUpper()} ADD {column.ColumnName.ToUpper()} {dbType}");

                    if (column.DefaultValue != null)
                    {
                        sb.Append($" DEFAULT {FormatDefaultValue(column.DefaultValue)}");
                    }

                    using (var cmd = new FbCommand(sb.ToString(), _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // Index oluştur
                    if (column.IsIndexed && !column.IsUnique)
                    {
                        var indexName = $"IX_{tableName.ToUpper()}_{column.ColumnName.ToUpper()}";
                        var indexSql = $"CREATE INDEX {indexName} ON {tableName.ToUpper()} ({column.ColumnName.ToUpper()})";

                        try
                        {
                            using (var cmd = new FbCommand(indexSql, _connection))
                            {
                                cmd.ExecuteNonQuery();
                            }
                        }
                        catch (FbException)
                        {
                            // Index zaten varsa atla
                        }
                    }
                }
                else if (change.ChangeType == SchemaChangeType.AlterColumnType)
                {
                    var column = change.NewColumn;
                    var dbType = string.IsNullOrEmpty(column.DbType)
                        ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.Firebird, column.MaxLength)
                        : column.DbType;

                    var sql = $"ALTER TABLE {tableName.ToUpper()} ALTER COLUMN {column.ColumnName.ToUpper()} TYPE {dbType}";

                    using (var cmd = new FbCommand(sql, _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                else if (change.ChangeType == SchemaChangeType.DropColumn)
                {
                    var sql = $"ALTER TABLE {tableName.ToUpper()} DROP {change.ColumnName.ToUpper()}";

                    using (var cmd = new FbCommand(sql, _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
            }
        }

        /// <summary>
        /// Mevcut tablo şemasını okur
        /// </summary>
        protected override TableSchema GetCurrentTableSchema(string tableName)
        {
            EnsureConnected();

            if (!TableExists(tableName))
                return null;

            var schema = new TableSchema(tableName);

            var sql = @"
                SELECT
                    rf.RDB$FIELD_NAME AS COLUMN_NAME,
                    f.RDB$FIELD_TYPE AS FIELD_TYPE,
                    f.RDB$FIELD_LENGTH AS FIELD_LENGTH,
                    f.RDB$FIELD_PRECISION AS FIELD_PRECISION,
                    f.RDB$FIELD_SCALE AS FIELD_SCALE,
                    rf.RDB$NULL_FLAG AS NOT_NULL_FLAG,
                    rf.RDB$DEFAULT_SOURCE AS DEFAULT_VALUE
                FROM RDB$RELATION_FIELDS rf
                JOIN RDB$FIELDS f ON rf.RDB$FIELD_SOURCE = f.RDB$FIELD_NAME
                WHERE rf.RDB$RELATION_NAME = @tableName
                ORDER BY rf.RDB$FIELD_POSITION";

            using (var cmd = new FbCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@tableName", tableName.ToUpper());

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var columnName = reader["COLUMN_NAME"].ToString().Trim();
                        var fieldType = Convert.ToInt32(reader["FIELD_TYPE"]);

                        var column = new ColumnSchema
                        {
                            ColumnName = columnName,
                            DbType = GetFirebirdTypeName(fieldType),
                            ClrType = GetClrTypeFromFirebird(fieldType),
                            IsNullable = reader["NOT_NULL_FLAG"] == DBNull.Value
                        };

                        if (reader["FIELD_LENGTH"] != DBNull.Value)
                        {
                            column.MaxLength = Convert.ToInt32(reader["FIELD_LENGTH"]);
                        }

                        if (reader["DEFAULT_VALUE"] != DBNull.Value)
                        {
                            column.DefaultValue = reader["DEFAULT_VALUE"].ToString().Trim();
                        }

                        schema.Columns.Add(column);
                    }
                }
            }

            // Primary key kontrolü
            var pkSql = @"
                SELECT rc.RDB$FIELD_NAME
                FROM RDB$RELATION_CONSTRAINTS r
                JOIN RDB$INDEX_SEGMENTS rc ON r.RDB$INDEX_NAME = rc.RDB$INDEX_NAME
                WHERE r.RDB$RELATION_NAME = @tableName
                AND r.RDB$CONSTRAINT_TYPE = 'PRIMARY KEY'";

            using (var cmd = new FbCommand(pkSql, _connection))
            {
                cmd.Parameters.AddWithValue("@tableName", tableName.ToUpper());

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var pkColumnName = reader["RDB$FIELD_NAME"].ToString().Trim();
                        var column = schema.Columns.FirstOrDefault(c => c.ColumnName.Equals(pkColumnName, StringComparison.OrdinalIgnoreCase));
                        if (column != null)
                        {
                            column.IsPrimaryKey = true;
                            schema.PrimaryKeyColumn = column.ColumnName;
                        }
                    }
                }
            }

            return schema;
        }

        /// <summary>
        /// Firebird tip kodundan tip adı döndürür
        /// </summary>
        private string GetFirebirdTypeName(int typeCode)
        {
            switch (typeCode)
            {
                case 7: return "SMALLINT";
                case 8: return "INTEGER";
                case 16: return "BIGINT";
                case 10: return "FLOAT";
                case 27: return "DOUBLE PRECISION";
                case 14: return "CHAR";
                case 37: return "VARCHAR";
                case 35: return "TIMESTAMP";
                case 12: return "DATE";
                case 13: return "TIME";
                case 261: return "BLOB";
                default: return "VARCHAR";
            }
        }

        /// <summary>
        /// Firebird tip kodundan CLR tipi döndürür
        /// </summary>
        private Type GetClrTypeFromFirebird(int typeCode)
        {
            switch (typeCode)
            {
                case 7: return typeof(short);
                case 8: return typeof(int);
                case 16: return typeof(long);
                case 10: return typeof(float);
                case 27: return typeof(double);
                case 14:
                case 37: return typeof(string);
                case 35:
                case 12: return typeof(DateTime);
                case 13: return typeof(TimeSpan);
                case 261: return typeof(byte[]);
                default: return typeof(string);
            }
        }

        /// <summary>
        /// Yeni kayıt ekler
        /// </summary>
        public override object Insert(string tableName, T entity)
        {
            EnsureConnected();

            PrepareEntityForInsert(entity);

            var schema = EntitySchema;
            var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
            var hasAutoIncrement = pkColumn != null && pkColumn.IsAutoIncrement;

            var entityProperties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead)
                .Select(p =>
                {
                    var columnAttr = p.GetCustomAttribute<ColumnAttribute>();
                    return columnAttr?.Name ?? p.Name;
                })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var columns = hasAutoIncrement
                ? schema.Columns.Where(c => !c.IsAutoIncrement && entityProperties.Contains(c.ColumnName)).ToList()
                : schema.Columns.Where(c => entityProperties.Contains(c.ColumnName)).ToList();

            var columnNames = string.Join(", ", columns.Select(c => c.ColumnName.ToUpper()));
            var paramNames = string.Join(", ", columns.Select(c => $"@{c.ColumnName}"));

            string sql;
            if (hasAutoIncrement)
            {
                sql = $"INSERT INTO {tableName.ToUpper()} ({columnNames}) VALUES ({paramNames}) RETURNING {pkColumn.ColumnName.ToUpper()}";
            }
            else
            {
                sql = $"INSERT INTO {tableName.ToUpper()} ({columnNames}) VALUES ({paramNames})";
            }

            using (var cmd = new FbCommand(sql, _connection))
            {
                foreach (var column in columns)
                {
                    var prop = typeof(T).GetProperty(column.ColumnName);
                    var value = prop?.GetValue(entity);

                    // Guid'i string olarak kaydet
                    if (value is Guid guidValue)
                    {
                        value = guidValue.ToString();
                    }
                    // Enum'u int olarak kaydet
                    else if (value != null && value.GetType().IsEnum)
                    {
                        value = Convert.ToInt32(value);
                    }
                    // Bool'u int olarak kaydet
                    else if (value is bool boolValue)
                    {
                        value = boolValue ? 1 : 0;
                    }

                    cmd.Parameters.AddWithValue($"@{column.ColumnName}", value ?? DBNull.Value);
                }

                if (hasAutoIncrement)
                {
                    var result = cmd.ExecuteScalar();
                    SetPrimaryKeyValue(entity, result);
                    return result;
                }
                else
                {
                    cmd.ExecuteNonQuery();
                    return GetPrimaryKeyValue(entity);
                }
            }
        }

        /// <summary>
        /// Toplu kayıt ekleme (transaction ile)
        /// </summary>
        public override void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            using (var transaction = _connection.BeginTransaction())
            {
                try
                {
                    foreach (var entity in entities)
                    {
                        Insert(tableName, entity);
                    }
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }

        /// <summary>
        /// Mevcut kaydı günceller
        /// </summary>
        public override bool Update(string tableName, T entity)
        {
            EnsureConnected();

            PrepareEntityForUpdate(entity);

            var schema = EntitySchema;
            var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey);

            if (pkColumn == null)
                throw new InvalidOperationException("Primary key tanımlı değil.");

            var pkValue = GetPrimaryKeyValue(entity);
            if (pkValue == null)
                throw new InvalidOperationException("Primary key değeri null.");

            var entityProperties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead)
                .Select(p =>
                {
                    var columnAttr = p.GetCustomAttribute<ColumnAttribute>();
                    return columnAttr?.Name ?? p.Name;
                })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var columns = schema.Columns.Where(c => !c.IsPrimaryKey && entityProperties.Contains(c.ColumnName)).ToList();
            var setClause = string.Join(", ", columns.Select(c => $"{c.ColumnName.ToUpper()} = @{c.ColumnName}"));

            var sql = $"UPDATE {tableName.ToUpper()} SET {setClause} WHERE {pkColumn.ColumnName.ToUpper()} = @pk";

            using (var cmd = new FbCommand(sql, _connection))
            {
                foreach (var column in columns)
                {
                    var prop = typeof(T).GetProperty(column.ColumnName);
                    var value = prop?.GetValue(entity);

                    if (value is Guid guidValue)
                    {
                        value = guidValue.ToString();
                    }
                    else if (value != null && value.GetType().IsEnum)
                    {
                        value = Convert.ToInt32(value);
                    }
                    else if (value is bool boolValue)
                    {
                        value = boolValue ? 1 : 0;
                    }

                    cmd.Parameters.AddWithValue($"@{column.ColumnName}", value ?? DBNull.Value);
                }

                var pkParam = pkValue is Guid pkGuid ? pkGuid.ToString() : pkValue;
                cmd.Parameters.AddWithValue("@pk", pkParam);

                return cmd.ExecuteNonQuery() > 0;
            }
        }

        /// <summary>
        /// Kaydı siler
        /// </summary>
        public override bool Delete(string tableName, object id)
        {
            EnsureConnected();

            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
            if (pkColumn == null)
                throw new InvalidOperationException("Primary key tanımlı değil.");

            var sql = $"DELETE FROM {tableName.ToUpper()} WHERE {pkColumn.ColumnName.ToUpper()} = @id";

            using (var cmd = new FbCommand(sql, _connection))
            {
                var idParam = id is Guid guidId ? guidId.ToString() : id;
                cmd.Parameters.AddWithValue("@id", idParam);
                return cmd.ExecuteNonQuery() > 0;
            }
        }

        /// <summary>
        /// ID'ye göre tek kayıt getirir
        /// </summary>
        public override T GetById(string tableName, object id)
        {
            EnsureConnected();

            var pkColumn = EntitySchema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
            if (pkColumn == null)
                throw new InvalidOperationException("Primary key tanımlı değil.");

            var sql = $"SELECT * FROM {tableName.ToUpper()} WHERE {pkColumn.ColumnName.ToUpper()} = @id";

            using (var cmd = new FbCommand(sql, _connection))
            {
                var idParam = id is Guid guidId ? guidId.ToString() : id;
                cmd.Parameters.AddWithValue("@id", idParam);

                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return MapReaderToEntity(reader);
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        public override IEnumerable<T> GetAll(string tableName)
        {
            EnsureConnected();

            var sql = $"SELECT * FROM {tableName.ToUpper()}";
            var results = new List<T>();

            using (var cmd = new FbCommand(sql, _connection))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    results.Add(MapReaderToEntity(reader));
                }
            }

            return results;
        }

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        public override IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            var allData = GetAll(tableName);
            var compiled = predicate.Compile();

            return allData.Where(compiled);
        }

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        public override long Count(string tableName)
        {
            EnsureConnected();

            var sql = $"SELECT COUNT(*) FROM {tableName.ToUpper()}";

            using (var cmd = new FbCommand(sql, _connection))
            {
                return Convert.ToInt64(cmd.ExecuteScalar());
            }
        }

        /// <summary>
        /// Ham SQL sorgusu çalıştırır
        /// </summary>
        public override IEnumerable<T> ExecuteQuery(string query, object parameters = null)
        {
            EnsureConnected();

            var results = new List<T>();

            using (var cmd = new FbCommand(query, _connection))
            {
                AddParameters(cmd, parameters);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        results.Add(MapReaderToEntity(reader));
                    }
                }
            }

            return results;
        }

        /// <summary>
        /// Ham SQL komutu çalıştırır
        /// </summary>
        public override int ExecuteNonQuery(string command, object parameters = null)
        {
            EnsureConnected();

            using (var cmd = new FbCommand(command, _connection))
            {
                AddParameters(cmd, parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        #region Private Helper Methods

        /// <summary>
        /// DataReader'dan entity oluşturur
        /// </summary>
        private T MapReaderToEntity(FbDataReader reader)
        {
            var entity = new T();
            var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanWrite);

            foreach (var prop in properties)
            {
                if (prop.GetCustomAttribute<IgnoreAttribute>() != null)
                    continue;

                var columnAttr = prop.GetCustomAttribute<ColumnAttribute>();
                var columnName = (columnAttr?.Name ?? prop.Name).ToUpper();

                try
                {
                    var ordinal = reader.GetOrdinal(columnName);
                    if (!reader.IsDBNull(ordinal))
                    {
                        var value = reader.GetValue(ordinal);
                        var convertedValue = ConvertValue(value, prop.PropertyType);
                        prop.SetValue(entity, convertedValue);
                    }
                }
                catch (IndexOutOfRangeException)
                {
                    // Sütun bulunamadı, atla
                }
            }

            return entity;
        }

        /// <summary>
        /// Değeri hedef tipe dönüştürür
        /// </summary>
        private object ConvertValue(object value, Type targetType)
        {
            if (value == null || value == DBNull.Value)
                return null;

            var underlyingType = Nullable.GetUnderlyingType(targetType) ?? targetType;

            if (underlyingType == typeof(Guid))
            {
                return Guid.Parse(value.ToString());
            }

            if (underlyingType == typeof(DateTime))
            {
                if (value is DateTime)
                    return value;
                return Convert.ToDateTime(value);
            }

            if (underlyingType.IsEnum)
            {
                return Enum.ToObject(underlyingType, Convert.ToInt32(value));
            }

            if (underlyingType == typeof(bool))
            {
                return Convert.ToInt64(value) != 0;
            }

            if (underlyingType == typeof(int))
            {
                return Convert.ToInt32(value);
            }

            if (underlyingType == typeof(long))
            {
                return Convert.ToInt64(value);
            }

            return Convert.ChangeType(value, underlyingType);
        }

        /// <summary>
        /// Anonymous object'ten parametre ekler
        /// </summary>
        private void AddParameters(FbCommand cmd, object parameters)
        {
            if (parameters == null)
                return;

            var props = parameters.GetType().GetProperties();
            foreach (var prop in props)
            {
                var value = prop.GetValue(parameters) ?? DBNull.Value;
                cmd.Parameters.AddWithValue($"@{prop.Name}", value);
            }
        }

        /// <summary>
        /// Default değeri SQL formatına dönüştürür
        /// </summary>
        private string FormatDefaultValue(object value)
        {
            if (value == null)
                return "NULL";

            if (value is string strValue)
            {
                var upperValue = strValue.ToUpperInvariant();
                if (upperValue == "CURRENT_TIMESTAMP" || upperValue == "CURRENT_DATE" ||
                    upperValue == "CURRENT_TIME" || upperValue == "NOW")
                {
                    return strValue;
                }
                return $"'{strValue.Replace("'", "''")}'";
            }

            if (value is bool boolValue)
                return boolValue ? "1" : "0";

            if (value is DateTime dtValue)
                return $"'{dtValue:yyyy-MM-dd HH:mm:ss}'";

            return value.ToString();
        }

        #endregion

        /// <summary>
        /// Kaynakları serbest bırakır
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Disconnect();
            }
            base.Dispose(disposing);
        }
    }
}
