using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Schema;
using MySql.Data.MySqlClient;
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
    /// MySQL/MariaDB veritabanı için storage provider implementasyonu.
    /// MySql.Data kütüphanesini kullanır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class MySqlStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private MySqlConnection _connection;

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "MySQL";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _connection != null && _connection.State == ConnectionState.Open;

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">MySQL bağlantı string'i (örn: "Server=localhost;Database=mydb;Uid=user;Pwd=pass")</param>
        public MySqlStorageProvider(string connectionString) : base(connectionString)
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

            _connection = new MySqlConnection(ConnectionString);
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

            var sql = @"SELECT COUNT(*) FROM information_schema.tables
                        WHERE table_schema = DATABASE() AND table_name = @tableName";

            using (var cmd = new MySqlCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@tableName", tableName);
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
            var sb = new StringBuilder();
            sb.Append($"CREATE TABLE IF NOT EXISTS `{tableName}` (");

            var columnDefs = new List<string>();

            foreach (var column in schema.Columns.OrderBy(c => c.Order))
            {
                var colDef = new StringBuilder();
                colDef.Append($"`{column.ColumnName}` ");

                // Veritabanı tipini belirle
                var dbType = string.IsNullOrEmpty(column.DbType)
                    ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.MySql, column.MaxLength)
                    : column.DbType;
                colDef.Append(dbType);

                // Primary key ve autoincrement
                if (column.IsPrimaryKey)
                {
                    if (column.IsAutoIncrement)
                        colDef.Append(" AUTO_INCREMENT");
                    colDef.Append(" PRIMARY KEY");
                }
                else
                {
                    // Nullable
                    if (!column.IsNullable)
                        colDef.Append(" NOT NULL");

                    // Unique
                    if (column.IsUnique)
                        colDef.Append(" UNIQUE");

                    // Default value
                    if (column.DefaultValue != null)
                    {
                        var defaultVal = FormatDefaultValue(column.DefaultValue);
                        colDef.Append($" DEFAULT {defaultVal}");
                    }
                }

                columnDefs.Add(colDef.ToString());
            }

            sb.Append(string.Join(", ", columnDefs));
            sb.Append(") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci");

            using (var cmd = new MySqlCommand(sb.ToString(), _connection))
            {
                cmd.ExecuteNonQuery();
            }

            // Index'leri oluştur
            foreach (var column in schema.Columns.Where(c => c.IsIndexed && !c.IsPrimaryKey && !c.IsUnique))
            {
                var indexName = $"IX_{tableName}_{column.ColumnName}";
                var indexSql = $"CREATE INDEX `{indexName}` ON `{tableName}` (`{column.ColumnName}`)";

                try
                {
                    using (var cmd = new MySqlCommand(indexSql, _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                catch (MySqlException)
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
                        ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.MySql, column.MaxLength)
                        : column.DbType;

                    var sb = new StringBuilder();
                    sb.Append($"ALTER TABLE `{tableName}` ADD COLUMN `{column.ColumnName}` {dbType}");

                    if (!column.IsNullable)
                        sb.Append(" NOT NULL");

                    if (column.DefaultValue != null)
                    {
                        sb.Append($" DEFAULT {FormatDefaultValue(column.DefaultValue)}");
                    }

                    using (var cmd = new MySqlCommand(sb.ToString(), _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // Index oluştur
                    if (column.IsIndexed && !column.IsUnique)
                    {
                        var indexName = $"IX_{tableName}_{column.ColumnName}";
                        var indexSql = $"CREATE INDEX `{indexName}` ON `{tableName}` (`{column.ColumnName}`)";

                        try
                        {
                            using (var cmd = new MySqlCommand(indexSql, _connection))
                            {
                                cmd.ExecuteNonQuery();
                            }
                        }
                        catch (MySqlException)
                        {
                            // Index zaten varsa atla
                        }
                    }
                }
                else if (change.ChangeType == SchemaChangeType.AlterColumnType)
                {
                    var column = change.NewColumn;
                    var dbType = string.IsNullOrEmpty(column.DbType)
                        ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.MySql, column.MaxLength)
                        : column.DbType;

                    var sql = $"ALTER TABLE `{tableName}` MODIFY COLUMN `{column.ColumnName}` {dbType}";

                    using (var cmd = new MySqlCommand(sql, _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                else if (change.ChangeType == SchemaChangeType.DropColumn)
                {
                    var sql = $"ALTER TABLE `{tableName}` DROP COLUMN `{change.ColumnName}`";

                    using (var cmd = new MySqlCommand(sql, _connection))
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
                    COLUMN_NAME,
                    DATA_TYPE,
                    IS_NULLABLE,
                    COLUMN_DEFAULT,
                    CHARACTER_MAXIMUM_LENGTH,
                    COLUMN_KEY,
                    EXTRA
                FROM information_schema.columns
                WHERE table_schema = DATABASE() AND table_name = @tableName
                ORDER BY ORDINAL_POSITION";

            using (var cmd = new MySqlCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@tableName", tableName);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var column = new ColumnSchema
                        {
                            ColumnName = reader["COLUMN_NAME"].ToString(),
                            DbType = reader["DATA_TYPE"].ToString(),
                            ClrType = TypeMapper.GetClrType(reader["DATA_TYPE"].ToString(), TypeMapper.DatabaseType.MySql),
                            IsNullable = reader["IS_NULLABLE"].ToString() == "YES",
                            IsPrimaryKey = reader["COLUMN_KEY"].ToString() == "PRI",
                            IsAutoIncrement = reader["EXTRA"].ToString().Contains("auto_increment")
                        };

                        if (reader["CHARACTER_MAXIMUM_LENGTH"] != DBNull.Value)
                        {
                            column.MaxLength = Convert.ToInt32(reader["CHARACTER_MAXIMUM_LENGTH"]);
                        }

                        if (reader["COLUMN_DEFAULT"] != DBNull.Value)
                        {
                            column.DefaultValue = reader["COLUMN_DEFAULT"];
                        }

                        schema.Columns.Add(column);

                        if (column.IsPrimaryKey)
                            schema.PrimaryKeyColumn = column.ColumnName;
                    }
                }
            }

            return schema;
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

            var columnNames = string.Join(", ", columns.Select(c => $"`{c.ColumnName}`"));
            var paramNames = string.Join(", ", columns.Select(c => $"@{c.ColumnName}"));

            var sql = $"INSERT INTO `{tableName}` ({columnNames}) VALUES ({paramNames})";

            using (var cmd = new MySqlCommand(sql, _connection))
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

                    cmd.Parameters.AddWithValue($"@{column.ColumnName}", value ?? DBNull.Value);
                }

                cmd.ExecuteNonQuery();

                if (hasAutoIncrement)
                {
                    var result = cmd.LastInsertedId;
                    SetPrimaryKeyValue(entity, result);
                    return result;
                }
                else
                {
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
            var setClause = string.Join(", ", columns.Select(c => $"`{c.ColumnName}` = @{c.ColumnName}"));

            var sql = $"UPDATE `{tableName}` SET {setClause} WHERE `{pkColumn.ColumnName}` = @pk";

            using (var cmd = new MySqlCommand(sql, _connection))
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

            var sql = $"DELETE FROM `{tableName}` WHERE `{pkColumn.ColumnName}` = @id";

            using (var cmd = new MySqlCommand(sql, _connection))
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

            var sql = $"SELECT * FROM `{tableName}` WHERE `{pkColumn.ColumnName}` = @id";

            using (var cmd = new MySqlCommand(sql, _connection))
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

            var sql = $"SELECT * FROM `{tableName}`";
            var results = new List<T>();

            using (var cmd = new MySqlCommand(sql, _connection))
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

            var sql = $"SELECT COUNT(*) FROM `{tableName}`";

            using (var cmd = new MySqlCommand(sql, _connection))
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

            using (var cmd = new MySqlCommand(query, _connection))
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

            using (var cmd = new MySqlCommand(command, _connection))
            {
                AddParameters(cmd, parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        #region Private Helper Methods

        /// <summary>
        /// DataReader'dan entity oluşturur
        /// </summary>
        private T MapReaderToEntity(MySqlDataReader reader)
        {
            var entity = new T();
            var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanWrite);

            foreach (var prop in properties)
            {
                if (prop.GetCustomAttribute<IgnoreAttribute>() != null)
                    continue;

                var columnAttr = prop.GetCustomAttribute<ColumnAttribute>();
                var columnName = columnAttr?.Name ?? prop.Name;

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
                if (value is bool)
                    return value;
                return Convert.ToInt64(value) != 0;
            }

            return Convert.ChangeType(value, underlyingType);
        }

        /// <summary>
        /// Anonymous object'ten parametre ekler
        /// </summary>
        private void AddParameters(MySqlCommand cmd, object parameters)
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
                if (upperValue == "CURRENT_TIMESTAMP" || upperValue == "NOW()" ||
                    upperValue == "CURRENT_DATE" || upperValue == "CURRENT_TIME")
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
