using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Models;
using Mechsoft.Storage.Schema;
using Oracle.ManagedDataAccess.Client;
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
    /// Oracle veritabanı için storage provider implementasyonu.
    /// Oracle.ManagedDataAccess kütüphanesini kullanır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class OracleStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private OracleConnection _connection;

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "Oracle";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _connection != null && _connection.State == ConnectionState.Open;

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">Oracle bağlantı string'i (örn: "Data Source=localhost:1521/XE;User Id=user;Password=pass")</param>
        public OracleStorageProvider(string connectionString) : base(connectionString)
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

            _connection = new OracleConnection(ConnectionString);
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

            var sql = "SELECT COUNT(*) FROM user_tables WHERE table_name = :tableName";

            using (var cmd = new OracleCommand(sql, _connection))
            {
                cmd.Parameters.Add(":tableName", tableName.ToUpper());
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

            // Önce sequence oluştur (auto increment için)
            var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey && c.IsAutoIncrement);
            if (pkColumn != null)
            {
                var sequenceName = $"SEQ_{upperTableName}";
                var sequenceSql = $"CREATE SEQUENCE {sequenceName} START WITH 1 INCREMENT BY 1 NOCACHE NOCYCLE";

                try
                {
                    using (var cmd = new OracleCommand(sequenceSql, _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                catch (OracleException ex) when (ex.Number == 955) // Sequence zaten var
                {
                    // Atla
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
                    ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.Oracle, column.MaxLength)
                    : column.DbType;
                colDef.Append(dbType);

                // Nullable
                if (!column.IsNullable && !column.IsPrimaryKey)
                    colDef.Append(" NOT NULL");

                // Default value (auto increment olmayan kolonlar için)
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

            using (var cmd = new OracleCommand(sb.ToString(), _connection))
            {
                cmd.ExecuteNonQuery();
            }

            // Trigger oluştur (auto increment için)
            if (pkColumn != null)
            {
                var triggerName = $"TRG_{upperTableName}";
                var sequenceName = $"SEQ_{upperTableName}";
                var triggerSql = $@"
                    CREATE OR REPLACE TRIGGER {triggerName}
                    BEFORE INSERT ON {upperTableName}
                    FOR EACH ROW
                    BEGIN
                        IF :NEW.{pkColumn.ColumnName.ToUpper()} IS NULL THEN
                            SELECT {sequenceName}.NEXTVAL INTO :NEW.{pkColumn.ColumnName.ToUpper()} FROM DUAL;
                        END IF;
                    END;";

                using (var cmd = new OracleCommand(triggerSql, _connection))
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
                    using (var cmd = new OracleCommand(indexSql, _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                catch (OracleException)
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
                        ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.Oracle, column.MaxLength)
                        : column.DbType;

                    var sb = new StringBuilder();
                    sb.Append($"ALTER TABLE {tableName.ToUpper()} ADD {column.ColumnName.ToUpper()} {dbType}");

                    if (column.DefaultValue != null)
                    {
                        sb.Append($" DEFAULT {FormatDefaultValue(column.DefaultValue)}");
                    }

                    using (var cmd = new OracleCommand(sb.ToString(), _connection))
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
                            using (var cmd = new OracleCommand(indexSql, _connection))
                            {
                                cmd.ExecuteNonQuery();
                            }
                        }
                        catch (OracleException)
                        {
                            // Index zaten varsa atla
                        }
                    }
                }
                else if (change.ChangeType == SchemaChangeType.AlterColumnType)
                {
                    var column = change.NewColumn;
                    var dbType = string.IsNullOrEmpty(column.DbType)
                        ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.Oracle, column.MaxLength)
                        : column.DbType;

                    var sql = $"ALTER TABLE {tableName.ToUpper()} MODIFY {column.ColumnName.ToUpper()} {dbType}";

                    using (var cmd = new OracleCommand(sql, _connection))
                    {
                        cmd.ExecuteNonQuery();
                    }
                }
                else if (change.ChangeType == SchemaChangeType.DropColumn)
                {
                    var sql = $"ALTER TABLE {tableName.ToUpper()} DROP COLUMN {change.ColumnName.ToUpper()}";

                    using (var cmd = new OracleCommand(sql, _connection))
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
                    c.COLUMN_NAME,
                    c.DATA_TYPE,
                    c.NULLABLE,
                    c.DATA_DEFAULT,
                    c.DATA_LENGTH,
                    c.DATA_PRECISION,
                    c.DATA_SCALE,
                    CASE WHEN pk.COLUMN_NAME IS NOT NULL THEN 'Y' ELSE 'N' END AS IS_PK
                FROM user_tab_columns c
                LEFT JOIN (
                    SELECT cols.COLUMN_NAME
                    FROM user_constraints cons
                    JOIN user_cons_columns cols ON cons.CONSTRAINT_NAME = cols.CONSTRAINT_NAME
                    WHERE cons.TABLE_NAME = :tableName AND cons.CONSTRAINT_TYPE = 'P'
                ) pk ON c.COLUMN_NAME = pk.COLUMN_NAME
                WHERE c.TABLE_NAME = :tableName
                ORDER BY c.COLUMN_ID";

            using (var cmd = new OracleCommand(sql, _connection))
            {
                cmd.Parameters.Add(":tableName", tableName.ToUpper());

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var column = new ColumnSchema
                        {
                            ColumnName = reader["COLUMN_NAME"].ToString(),
                            DbType = reader["DATA_TYPE"].ToString(),
                            ClrType = TypeMapper.GetClrType(reader["DATA_TYPE"].ToString(), TypeMapper.DatabaseType.Oracle),
                            IsNullable = reader["NULLABLE"].ToString() == "Y",
                            IsPrimaryKey = reader["IS_PK"].ToString() == "Y"
                        };

                        if (reader["DATA_LENGTH"] != DBNull.Value)
                        {
                            column.MaxLength = Convert.ToInt32(reader["DATA_LENGTH"]);
                        }

                        if (reader["DATA_DEFAULT"] != DBNull.Value)
                        {
                            column.DefaultValue = reader["DATA_DEFAULT"];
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

            var columnNames = string.Join(", ", columns.Select(c => c.ColumnName.ToUpper()));
            var paramNames = string.Join(", ", columns.Select(c => $":{c.ColumnName}"));

            string sql;
            if (hasAutoIncrement)
            {
                sql = $"INSERT INTO {tableName.ToUpper()} ({columnNames}) VALUES ({paramNames}) RETURNING {pkColumn.ColumnName.ToUpper()} INTO :newId";
            }
            else
            {
                sql = $"INSERT INTO {tableName.ToUpper()} ({columnNames}) VALUES ({paramNames})";
            }

            using (var cmd = new OracleCommand(sql, _connection))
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
                    // Bool'u int olarak kaydet (Oracle'da BIT yok)
                    else if (value is bool boolValue)
                    {
                        value = boolValue ? 1 : 0;
                    }

                    cmd.Parameters.Add($":{column.ColumnName}", value ?? DBNull.Value);
                }

                if (hasAutoIncrement)
                {
                    var newIdParam = new OracleParameter(":newId", OracleDbType.Decimal)
                    {
                        Direction = ParameterDirection.Output
                    };
                    cmd.Parameters.Add(newIdParam);

                    cmd.ExecuteNonQuery();

                    var result = Convert.ToInt64(newIdParam.Value.ToString());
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
            var setClause = string.Join(", ", columns.Select(c => $"{c.ColumnName.ToUpper()} = :{c.ColumnName}"));

            var sql = $"UPDATE {tableName.ToUpper()} SET {setClause} WHERE {pkColumn.ColumnName.ToUpper()} = :pk";

            using (var cmd = new OracleCommand(sql, _connection))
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

                    cmd.Parameters.Add($":{column.ColumnName}", value ?? DBNull.Value);
                }

                var pkParam = pkValue is Guid pkGuid ? pkGuid.ToString() : pkValue;
                cmd.Parameters.Add(":pk", pkParam);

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

            var sql = $"DELETE FROM {tableName.ToUpper()} WHERE {pkColumn.ColumnName.ToUpper()} = :id";

            using (var cmd = new OracleCommand(sql, _connection))
            {
                var idParam = id is Guid guidId ? guidId.ToString() : id;
                cmd.Parameters.Add(":id", idParam);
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

            var sql = $"SELECT * FROM {tableName.ToUpper()} WHERE {pkColumn.ColumnName.ToUpper()} = :id";

            using (var cmd = new OracleCommand(sql, _connection))
            {
                var idParam = id is Guid guidId ? guidId.ToString() : id;
                cmd.Parameters.Add(":id", idParam);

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

            using (var cmd = new OracleCommand(sql, _connection))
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

            using (var cmd = new OracleCommand(sql, _connection))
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

            using (var cmd = new OracleCommand(query, _connection))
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

            using (var cmd = new OracleCommand(command, _connection))
            {
                AddParameters(cmd, parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        #region Private Helper Methods

        /// <summary>
        /// DataReader'dan entity oluşturur
        /// </summary>
        private T MapReaderToEntity(OracleDataReader reader)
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
        private void AddParameters(OracleCommand cmd, object parameters)
        {
            if (parameters == null)
                return;

            var props = parameters.GetType().GetProperties();
            foreach (var prop in props)
            {
                var value = prop.GetValue(parameters) ?? DBNull.Value;
                cmd.Parameters.Add($":{prop.Name}", value);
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
                if (upperValue == "SYSDATE" || upperValue == "SYSTIMESTAMP" ||
                    upperValue == "CURRENT_TIMESTAMP" || upperValue == "CURRENT_DATE")
                {
                    return strValue;
                }
                return $"'{strValue.Replace("'", "''")}'";
            }

            if (value is bool boolValue)
                return boolValue ? "1" : "0";

            if (value is DateTime dtValue)
                return $"TO_DATE('{dtValue:yyyy-MM-dd HH:mm:ss}', 'YYYY-MM-DD HH24:MI:SS')";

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
