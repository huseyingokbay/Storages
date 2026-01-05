using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

using DuckDB.NET.Data;

using Mechsoft.Storage.Attributes;

using Mechsoft.Storage.Models;
using Mechsoft.Storage.Schema;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// DuckDB analitik veritabanı için storage provider implementasyonu.
    /// DuckDB.NET kütüphanesini kullanır.
    /// DuckDB özellikle analitik sorgular için optimize edilmiştir.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class DuckDbStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private DuckDBConnection _connection;

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "DuckDB";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _connection != null && _connection.State == ConnectionState.Open;

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">DuckDB bağlantı string'i (örn: "Data Source=database.duckdb" veya ":memory:")</param>
        public DuckDbStorageProvider(string connectionString) : base(connectionString)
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

            _connection = new DuckDBConnection(ConnectionString);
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
                        WHERE table_name = @tableName";

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.Parameters.Add(new DuckDBParameter("tableName", tableName));
                var result = Convert.ToInt64(cmd.ExecuteScalar());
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
            sb.Append($"CREATE TABLE IF NOT EXISTS \"{tableName}\" (");

            var columnDefs = new List<string>();

            foreach (var column in schema.Columns)
            {
                var colDef = new StringBuilder();
                colDef.Append($"\"{column.ColumnName}\" ");

                // Veritabanı tipini belirle
                var dbType = string.IsNullOrEmpty(column.DbType)
                    ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.DuckDb, column.MaxLength)
                    : column.DbType;

                // DuckDB'de auto increment için BIGINT + SEQUENCE kullanılır
                // Ancak basit kullanım için INTEGER PRIMARY KEY yeterli
                if (column.IsPrimaryKey && column.IsAutoIncrement)
                {
                    // DuckDB'de auto increment için sequence kullanılır
                    // Basit yaklaşım: BIGINT kullan ve uygulama tarafında yönet
                    colDef.Append("BIGINT PRIMARY KEY");
                }
                else
                {
                    colDef.Append(dbType);

                    if (column.IsPrimaryKey)
                        colDef.Append(" PRIMARY KEY");
                    else if (!column.IsNullable)
                        colDef.Append(" NOT NULL");

                    if (column.IsUnique && !column.IsPrimaryKey)
                        colDef.Append(" UNIQUE");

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

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sb.ToString();
                cmd.ExecuteNonQuery();
            }

            // Sequence oluştur (auto increment için)
            var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey && c.IsAutoIncrement);
            if (pkColumn != null)
            {
                var seqName = $"seq_{tableName}_{pkColumn.ColumnName}";
                var seqSql = $"CREATE SEQUENCE IF NOT EXISTS \"{seqName}\" START 1";
                using (var cmd = _connection.CreateCommand())
                {
                    cmd.CommandText = seqSql;
                    try
                    {
                        cmd.ExecuteNonQuery();
                    }
                    catch
                    {
                        // Sequence zaten var olabilir
                    }
                }
            }

            // Index'leri oluştur
            foreach (var column in schema.Columns.Where(c => c.IsIndexed && !c.IsPrimaryKey))
            {
                CreateIndex(tableName, column);
            }
        }

        /// <summary>
        /// Index oluşturur
        /// </summary>
        private void CreateIndex(string tableName, ColumnSchema column)
        {
            var indexName = $"idx_{tableName}_{column.ColumnName}";
            var unique = column.IsUnique ? "UNIQUE " : "";
            var sql = $"CREATE {unique}INDEX IF NOT EXISTS \"{indexName}\" ON \"{tableName}\" (\"{column.ColumnName}\")";

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;
                try
                {
                    cmd.ExecuteNonQuery();
                }
                catch
                {
                    // Index zaten var olabilir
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
                        ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.DuckDb, column.MaxLength)
                        : column.DbType;

                    var sql = $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{column.ColumnName}\" {dbType}";

                    using (var cmd = _connection.CreateCommand())
                    {
                        cmd.CommandText = sql;
                        cmd.ExecuteNonQuery();
                    }

                    if (column.IsIndexed)
                    {
                        CreateIndex(tableName, column);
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

            var sql = @"SELECT column_name, data_type, is_nullable
                        FROM information_schema.columns
                        WHERE table_name = @tableName
                        ORDER BY ordinal_position";

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.Parameters.Add(new DuckDBParameter("tableName", tableName));

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        var column = new ColumnSchema
                        {
                            ColumnName = reader["column_name"].ToString(),
                            DbType = reader["data_type"].ToString(),
                            ClrType = TypeMapper.GetClrType(reader["data_type"].ToString(), TypeMapper.DatabaseType.DuckDb),
                            IsNullable = reader["is_nullable"].ToString().Equals("YES", StringComparison.OrdinalIgnoreCase)
                        };

                        schema.Columns.Add(column);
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
            var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey && c.IsAutoIncrement);

            // Auto increment için sequence değeri al
            if (pkColumn != null)
            {
                var seqName = $"seq_{tableName}_{pkColumn.ColumnName}";
                using (var seqCmd = _connection.CreateCommand())
                {
                    seqCmd.CommandText = $"SELECT nextval('\"{seqName}\"')";
                    try
                    {
                        var nextVal = Convert.ToInt64(seqCmd.ExecuteScalar());
                        SetPrimaryKeyValue(entity, nextVal);
                    }
                    catch
                    {
                        // Sequence yoksa, mevcut max değer + 1 kullan
                        seqCmd.CommandText = $"SELECT COALESCE(MAX(\"{pkColumn.ColumnName}\"), 0) + 1 FROM \"{tableName}\"";
                        var nextVal = Convert.ToInt64(seqCmd.ExecuteScalar());
                        SetPrimaryKeyValue(entity, nextVal);
                    }
                }
            }

            var columns = schema.Columns.ToList();
            var columnNames = string.Join(", ", columns.Select(c => $"\"{c.ColumnName}\""));
            var paramNames = string.Join(", ", columns.Select((c, i) => $"${i + 1}"));

            var sql = $"INSERT INTO \"{tableName}\" ({columnNames}) VALUES ({paramNames})";

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;

                int paramIndex = 1;
                foreach (var column in columns)
                {
                    var prop = typeof(T).GetProperty(column.ColumnName);
                    var value = prop?.GetValue(entity);
                    cmd.Parameters.Add(new DuckDBParameter($"${paramIndex}", value ?? DBNull.Value));
                    paramIndex++;
                }

                cmd.ExecuteNonQuery();
            }

            return GetPrimaryKeyValue(entity);
        }

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        public override void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            // DuckDB için transaction kullan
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
            var setClauses = columns.Select((c, i) => $"\"{c.ColumnName}\" = ${i + 1}").ToList();
            var setClause = string.Join(", ", setClauses);

            var sql = $"UPDATE \"{tableName}\" SET {setClause} WHERE \"{pkColumn.ColumnName}\" = ${columns.Count + 1}";

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;

                int paramIndex = 1;
                foreach (var column in columns)
                {
                    var prop = typeof(T).GetProperty(column.ColumnName);
                    var value = prop?.GetValue(entity);
                    cmd.Parameters.Add(new DuckDBParameter($"${paramIndex}", value ?? DBNull.Value));
                    paramIndex++;
                }

                cmd.Parameters.Add(new DuckDBParameter($"${paramIndex}", pkValue));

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

            var sql = $"DELETE FROM \"{tableName}\" WHERE \"{pkColumn.ColumnName}\" = $1";

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.Parameters.Add(new DuckDBParameter("$1", id));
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

            var sql = $"SELECT * FROM \"{tableName}\" WHERE \"{pkColumn.ColumnName}\" = $1";

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;
                cmd.Parameters.Add(new DuckDBParameter("$1", id));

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

            var sql = $"SELECT * FROM \"{tableName}\"";
            var results = new List<T>();

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;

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
        /// Koşula göre kayıtları getirir
        /// </summary>
        public override IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            // DuckDB için de in-memory filtreleme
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

            var sql = $"SELECT COUNT(*) FROM \"{tableName}\"";

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = sql;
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

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = query;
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

            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = command;
                AddParameters(cmd, parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        #region Private Helper Methods

        /// <summary>
        /// DataReader'dan entity oluşturur
        /// </summary>
        private T MapReaderToEntity(IDataReader reader)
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

            if (underlyingType == typeof(Guid))
            {
                if (value is Guid)
                    return value;
                return Guid.Parse(value.ToString());
            }

            if (underlyingType.IsEnum)
                return Enum.ToObject(underlyingType, Convert.ToInt32(value));

            if (underlyingType == typeof(bool))
            {
                if (value is bool)
                    return value;
                return Convert.ToBoolean(value);
            }

            return Convert.ChangeType(value, underlyingType);
        }

        /// <summary>
        /// Anonymous object'ten parametre ekler
        /// </summary>
        private void AddParameters(DuckDBCommand cmd, object parameters)
        {
            if (parameters == null)
                return;

            var props = parameters.GetType().GetProperties();
            int index = 1;
            foreach (var prop in props)
            {
                var value = prop.GetValue(parameters) ?? DBNull.Value;
                cmd.Parameters.Add(new DuckDBParameter($"${index}", value));
                index++;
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
                return $"'{strValue.Replace("'", "''")}'";

            if (value is bool boolValue)
                return boolValue ? "true" : "false";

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
