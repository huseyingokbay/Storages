using Mechsoft.Storage.Attributes;

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

using Mechsoft.Storage.Models;
using Mechsoft.Storage.Schema;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// Microsoft SQL Server için storage provider implementasyonu.
    /// System.Data.SqlClient kütüphanesini kullanır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class MsSqlStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private SqlConnection _connection;

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "MsSQL";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _connection != null && _connection.State == ConnectionState.Open;

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">SQL Server bağlantı string'i</param>
        public MsSqlStorageProvider(string connectionString) : base(connectionString)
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

            _connection = new SqlConnection(ConnectionString);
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

            var sql = @"SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES
                        WHERE TABLE_NAME = @tableName";

            using (var cmd = new SqlCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@tableName", tableName);
                var result = Convert.ToInt32(cmd.ExecuteScalar());
                return result > 0;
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
            sb.Append($"IF NOT EXISTS (SELECT * FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = '{tableName}') ");
            sb.Append($"CREATE TABLE [{tableName}] (");

            var columnDefs = new List<string>();

            foreach (var column in schema.Columns)
            {
                var colDef = new StringBuilder();
                colDef.Append($"[{column.ColumnName}] ");

                // Veritabanı tipini belirle
                var dbType = string.IsNullOrEmpty(column.DbType)
                    ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.MsSql, column.MaxLength)
                    : column.DbType;
                colDef.Append(dbType);

                // Primary key ve identity
                if (column.IsPrimaryKey)
                {
                    if (column.IsAutoIncrement)
                        colDef.Append(" IDENTITY(1,1)");
                    colDef.Append(" PRIMARY KEY");
                }
                else
                {
                    // Nullable
                    colDef.Append(column.IsNullable ? " NULL" : " NOT NULL");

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
            sb.Append(")");

            using (var cmd = new SqlCommand(sb.ToString(), _connection))
            {
                cmd.ExecuteNonQuery();
            }

            // Index'leri oluştur
            foreach (var column in schema.Columns.Where(c => c.IsIndexed && !c.IsPrimaryKey))
            {
                CreateIndexIfNotExists(tableName, column);
            }
        }

        /// <summary>
        /// Index oluşturur (yoksa)
        /// </summary>
        private void CreateIndexIfNotExists(string tableName, ColumnSchema column)
        {
            var indexName = $"IX_{tableName}_{column.ColumnName}";
            var unique = column.IsUnique ? "UNIQUE " : "";

            var sql = $@"
                IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = '{indexName}' AND object_id = OBJECT_ID('{tableName}'))
                CREATE {unique}INDEX [{indexName}] ON [{tableName}] ([{column.ColumnName}])";

            using (var cmd = new SqlCommand(sql, _connection))
            {
                cmd.ExecuteNonQuery();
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
                switch (change.ChangeType)
                {
                    case SchemaChangeType.AddColumn:
                        AddColumn(tableName, change.NewColumn);
                        break;

                    case SchemaChangeType.AlterColumnType:
                    case SchemaChangeType.AlterColumnNullable:
                        AlterColumn(tableName, change.NewColumn);
                        break;
                }
            }
        }

        /// <summary>
        /// Tabloya yeni sütun ekler
        /// </summary>
        private void AddColumn(string tableName, ColumnSchema column)
        {
            var dbType = string.IsNullOrEmpty(column.DbType)
                ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.MsSql, column.MaxLength)
                : column.DbType;

            var sb = new StringBuilder();
            sb.Append($"ALTER TABLE [{tableName}] ADD [{column.ColumnName}] {dbType}");

            // Yeni eklenen sütunlar NULL olmalı veya default değeri olmalı
            if (column.DefaultValue != null)
            {
                sb.Append($" DEFAULT {FormatDefaultValue(column.DefaultValue)}");
                if (!column.IsNullable)
                    sb.Append(" NOT NULL");
            }
            else
            {
                sb.Append(" NULL");
            }

            using (var cmd = new SqlCommand(sb.ToString(), _connection))
            {
                cmd.ExecuteNonQuery();
            }

            // Index oluştur
            if (column.IsIndexed)
            {
                CreateIndexIfNotExists(tableName, column);
            }
        }

        /// <summary>
        /// Mevcut sütunu değiştirir
        /// </summary>
        private void AlterColumn(string tableName, ColumnSchema column)
        {
            var dbType = string.IsNullOrEmpty(column.DbType)
                ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.MsSql, column.MaxLength)
                : column.DbType;

            var nullable = column.IsNullable ? "NULL" : "NOT NULL";

            var sql = $"ALTER TABLE [{tableName}] ALTER COLUMN [{column.ColumnName}] {dbType} {nullable}";

            using (var cmd = new SqlCommand(sql, _connection))
            {
                cmd.ExecuteNonQuery();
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
                    c.IS_NULLABLE,
                    c.CHARACTER_MAXIMUM_LENGTH,
                    c.COLUMN_DEFAULT,
                    CASE WHEN pk.COLUMN_NAME IS NOT NULL THEN 1 ELSE 0 END AS IS_PRIMARY_KEY,
                    COLUMNPROPERTY(OBJECT_ID(c.TABLE_SCHEMA + '.' + c.TABLE_NAME), c.COLUMN_NAME, 'IsIdentity') AS IS_IDENTITY
                FROM INFORMATION_SCHEMA.COLUMNS c
                LEFT JOIN (
                    SELECT ku.TABLE_NAME, ku.COLUMN_NAME
                    FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS tc
                    JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE ku ON tc.CONSTRAINT_NAME = ku.CONSTRAINT_NAME
                    WHERE tc.CONSTRAINT_TYPE = 'PRIMARY KEY'
                ) pk ON c.TABLE_NAME = pk.TABLE_NAME AND c.COLUMN_NAME = pk.COLUMN_NAME
                WHERE c.TABLE_NAME = @tableName
                ORDER BY c.ORDINAL_POSITION";

            using (var cmd = new SqlCommand(sql, _connection))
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
                            ClrType = TypeMapper.GetClrType(reader["DATA_TYPE"].ToString(), TypeMapper.DatabaseType.MsSql),
                            IsNullable = reader["IS_NULLABLE"].ToString().Equals("YES", StringComparison.OrdinalIgnoreCase),
                            IsPrimaryKey = Convert.ToInt32(reader["IS_PRIMARY_KEY"]) == 1,
                            IsAutoIncrement = Convert.ToInt32(reader["IS_IDENTITY"]) == 1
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

            // Entity'yi insert için hazırla (CreatedDate otomatik set edilir)
            PrepareEntityForInsert(entity);

            var schema = EntitySchema;
            var columns = schema.Columns.Where(c => !c.IsAutoIncrement).ToList();

            var columnNames = string.Join(", ", columns.Select(c => $"[{c.ColumnName}]"));
            var paramNames = string.Join(", ", columns.Select(c => $"@{c.ColumnName}"));

            var hasIdentity = schema.Columns.Any(c => c.IsAutoIncrement);
            var sql = hasIdentity
                ? $"INSERT INTO [{tableName}] ({columnNames}) OUTPUT INSERTED.* VALUES ({paramNames})"
                : $"INSERT INTO [{tableName}] ({columnNames}) VALUES ({paramNames})";

            using (var cmd = new SqlCommand(sql, _connection))
            {
                foreach (var column in columns)
                {
                    var prop = typeof(T).GetProperty(column.ColumnName);
                    var value = prop?.GetValue(entity) ?? DBNull.Value;
                    cmd.Parameters.AddWithValue($"@{column.ColumnName}", value ?? DBNull.Value);
                }

                if (hasIdentity)
                {
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
                            if (pkColumn != null)
                            {
                                var result = reader[pkColumn.ColumnName];
                                SetPrimaryKeyValue(entity, result);
                                return result;
                            }
                        }
                    }
                }
                else
                {
                    cmd.ExecuteNonQuery();
                }

                return GetPrimaryKeyValue(entity);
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
                    var schema = EntitySchema;
                    var columns = schema.Columns.Where(c => !c.IsAutoIncrement).ToList();

                    var columnNames = string.Join(", ", columns.Select(c => $"[{c.ColumnName}]"));
                    var paramNames = string.Join(", ", columns.Select(c => $"@{c.ColumnName}"));

                    var hasIdentity = schema.Columns.Any(c => c.IsAutoIncrement);
                    var sql = hasIdentity
                        ? $"INSERT INTO [{tableName}] ({columnNames}) OUTPUT INSERTED.* VALUES ({paramNames})"
                        : $"INSERT INTO [{tableName}] ({columnNames}) VALUES ({paramNames})";

                    foreach (var entity in entities)
                    {
                        using (var cmd = new SqlCommand(sql, _connection, transaction))
                        {
                            foreach (var column in columns)
                            {
                                var prop = typeof(T).GetProperty(column.ColumnName);
                                var value = prop?.GetValue(entity) ?? DBNull.Value;
                                cmd.Parameters.AddWithValue($"@{column.ColumnName}", value ?? DBNull.Value);
                            }

                            if (hasIdentity)
                            {
                                using (var reader = cmd.ExecuteReader())
                                {
                                    if (reader.Read())
                                    {
                                        var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
                                        if (pkColumn != null)
                                        {
                                            var result = reader[pkColumn.ColumnName];
                                            SetPrimaryKeyValue(entity, result);
                                        }
                                    }
                                }
                            }
                            else
                            {
                                cmd.ExecuteNonQuery();
                            }
                        }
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

            // Entity'yi update için hazırla (UpdatedDate otomatik set edilir)
            PrepareEntityForUpdate(entity);

            var schema = EntitySchema;
            var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey);

            if (pkColumn == null)
                throw new InvalidOperationException("Primary key tanımlı değil.");

            var pkValue = GetPrimaryKeyValue(entity);
            if (pkValue == null)
                throw new InvalidOperationException("Primary key değeri null.");

            var columns = schema.Columns.Where(c => !c.IsPrimaryKey).ToList();
            var setClause = string.Join(", ", columns.Select(c => $"[{c.ColumnName}] = @{c.ColumnName}"));

            var sql = $"UPDATE [{tableName}] SET {setClause} WHERE [{pkColumn.ColumnName}] = @pk";

            using (var cmd = new SqlCommand(sql, _connection))
            {
                foreach (var column in columns)
                {
                    var prop = typeof(T).GetProperty(column.ColumnName);
                    var value = prop?.GetValue(entity) ?? DBNull.Value;
                    cmd.Parameters.AddWithValue($"@{column.ColumnName}", value ?? DBNull.Value);
                }

                cmd.Parameters.AddWithValue("@pk", pkValue);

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

            var sql = $"DELETE FROM [{tableName}] WHERE [{pkColumn.ColumnName}] = @id";

            using (var cmd = new SqlCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@id", id);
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

            var sql = $"SELECT * FROM [{tableName}] WHERE [{pkColumn.ColumnName}] = @id";

            using (var cmd = new SqlCommand(sql, _connection))
            {
                cmd.Parameters.AddWithValue("@id", id);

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

            var sql = $"SELECT * FROM [{tableName}]";
            var results = new List<T>();

            using (var cmd = new SqlCommand(sql, _connection))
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

            var sql = $"SELECT COUNT(*) FROM [{tableName}]";

            using (var cmd = new SqlCommand(sql, _connection))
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

            using (var cmd = new SqlCommand(query, _connection))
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

            using (var cmd = new SqlCommand(command, _connection))
            {
                AddParameters(cmd, parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        #region Private Helper Methods

        /// <summary>
        /// DataReader'dan entity oluşturur
        /// </summary>
        private T MapReaderToEntity(SqlDataReader reader)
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
                    // Sütun bulunamadı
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

            if (underlyingType == typeof(Guid) && value is Guid)
                return value;

            if (underlyingType == typeof(Guid))
                return Guid.Parse(value.ToString());

            if (underlyingType.IsEnum)
                return Enum.ToObject(underlyingType, Convert.ToInt32(value));

            return Convert.ChangeType(value, underlyingType);
        }

        /// <summary>
        /// Anonymous object'ten parametre ekler
        /// </summary>
        private void AddParameters(SqlCommand cmd, object parameters)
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
                return $"N'{strValue.Replace("'", "''")}'";

            if (value is bool boolValue)
                return boolValue ? "1" : "0";

            if (value is DateTime dtValue)
                return $"'{dtValue:yyyy-MM-dd HH:mm:ss}'";

            if (value is Guid guidValue)
                return $"'{guidValue}'";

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
