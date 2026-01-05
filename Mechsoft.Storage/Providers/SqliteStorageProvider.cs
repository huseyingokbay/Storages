using Mechsoft.Storage.Attributes;

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;

using Mechsoft.Storage.Models;
using Mechsoft.Storage.Schema;

namespace Mechsoft.Storage.Providers
{
    /// <summary>
    /// SQLite veritabanı için storage provider implementasyonu.
    /// System.Data.SQLite kütüphanesini kullanır.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public class SqliteStorageProvider<T> : BaseStorageProvider<T> where T : class, new()
    {
        private SQLiteConnection _connection;
        private SQLiteTransaction _transaction;

        /// <summary>
        /// Provider adı
        /// </summary>
        public override string ProviderName => "SQLite";

        /// <summary>
        /// Bağlantı durumu
        /// </summary>
        public override bool IsConnected => _connection != null && _connection.State == ConnectionState.Open;

        /// <summary>
        /// Yapıcı metot
        /// </summary>
        /// <param name="connectionString">SQLite bağlantı string'i (örn: "Data Source=database.db")</param>
        public SqliteStorageProvider(string connectionString) : base(connectionString)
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

            _connection = new SQLiteConnection(ConnectionString);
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

            var sql = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=@tableName";
            using (var cmd = CreateCommand(sql))
            {
                cmd.Parameters.AddWithValue("@tableName", tableName);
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
            sb.Append($"CREATE TABLE IF NOT EXISTS [{tableName}] (");

            var columnDefs = new List<string>();

            foreach (var column in schema.Columns.OrderBy(c => c.Order))
            {
                var colDef = new StringBuilder();
                colDef.Append($"[{column.ColumnName}] ");

                // Veritabanı tipini belirle
                var dbType = string.IsNullOrEmpty(column.DbType)
                    ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.SQLite, column.MaxLength)
                    : column.DbType;
                colDef.Append(dbType);

                // Primary key ve autoincrement
                if (column.IsPrimaryKey)
                {
                    colDef.Append(" PRIMARY KEY");
                    if (column.IsAutoIncrement)
                        colDef.Append(" AUTOINCREMENT");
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
            sb.Append(")");

            using (var cmd = CreateCommand(sb.ToString()))
            {
                cmd.ExecuteNonQuery();
            }

            // Index'leri oluştur
            foreach (var column in schema.Columns.Where(c => c.IsIndexed && !c.IsPrimaryKey))
            {
                var indexName = $"IX_{tableName}_{column.ColumnName}";
                var unique = column.IsUnique ? "UNIQUE " : "";
                var indexSql = $"CREATE {unique}INDEX IF NOT EXISTS [{indexName}] ON [{tableName}] ([{column.ColumnName}])";

                using (var cmd = CreateCommand(indexSql))
                {
                    cmd.ExecuteNonQuery();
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
                        ? TypeMapper.GetDbType(column.ClrType, TypeMapper.DatabaseType.SQLite, column.MaxLength)
                        : column.DbType;

                    var sb = new StringBuilder();
                    sb.Append($"ALTER TABLE [{tableName}] ADD COLUMN [{column.ColumnName}] {dbType}");

                    // SQLite'da ALTER TABLE ile sadece NULL veya default value olan sütunlar eklenebilir
                    if (column.DefaultValue != null)
                    {
                        sb.Append($" DEFAULT {FormatDefaultValue(column.DefaultValue)}");
                    }

                    using (var cmd = CreateCommand(sb.ToString()))
                    {
                        cmd.ExecuteNonQuery();
                    }

                    // Index oluştur
                    if (column.IsIndexed)
                    {
                        var indexName = $"IX_{tableName}_{column.ColumnName}";
                        var unique = column.IsUnique ? "UNIQUE " : "";
                        var indexSql = $"CREATE {unique}INDEX IF NOT EXISTS [{indexName}] ON [{tableName}] ([{column.ColumnName}])";

                        using (var cmd = CreateCommand(indexSql))
                        {
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
                // SQLite tip değişikliği ve sütun silme için tablo yeniden oluşturma gerekir
                // Bu karmaşık operasyon şimdilik desteklenmiyor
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

            var sql = $"PRAGMA table_info([{tableName}])";
            using (var cmd = CreateCommand(sql))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    var column = new ColumnSchema
                    {
                        ColumnName = reader["name"].ToString(),
                        DbType = reader["type"].ToString(),
                        ClrType = TypeMapper.GetClrType(reader["type"].ToString(), TypeMapper.DatabaseType.SQLite),
                        IsNullable = Convert.ToInt32(reader["notnull"]) == 0,
                        IsPrimaryKey = Convert.ToInt32(reader["pk"]) == 1
                    };

                    if (reader["dflt_value"] != DBNull.Value)
                    {
                        column.DefaultValue = reader["dflt_value"];
                    }

                    schema.Columns.Add(column);

                    if (column.IsPrimaryKey)
                        schema.PrimaryKeyColumn = column.ColumnName;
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
            var pkColumn = schema.Columns.FirstOrDefault(c => c.IsPrimaryKey);
            var hasAutoIncrement = pkColumn != null && pkColumn.IsAutoIncrement;

            // Sadece entity'de gerçekten property olarak var olan sütunları dahil et
            // Bu, SchemaManager tarafından eklenen sanal sütunları (Status, CreatedDate vb.) filtreler
            var entityProperties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead)
                .Select(p => 
                {
                    var columnAttr = p.GetCustomAttribute<ColumnAttribute>();
                    return columnAttr?.Name ?? p.Name;
                })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Auto increment olmayan primary key'ler dahil edilmeli
            var columns = hasAutoIncrement
                ? schema.Columns.Where(c => !c.IsAutoIncrement && entityProperties.Contains(c.ColumnName)).ToList()
                : schema.Columns.Where(c => entityProperties.Contains(c.ColumnName)).ToList();

            var columnNames = string.Join(", ", columns.Select(c => $"[{c.ColumnName}]"));
            var paramNames = string.Join(", ", columns.Select(c => $"@{c.ColumnName}"));

            // Auto increment varsa last_insert_rowid kullan, yoksa sadece INSERT yap
            var sql = hasAutoIncrement
                ? $"INSERT INTO [{tableName}] ({columnNames}) VALUES ({paramNames}); SELECT last_insert_rowid();"
                : $"INSERT INTO [{tableName}] ({columnNames}) VALUES ({paramNames})";

            using (var cmd = new SQLiteCommand(sql, _connection))
            {
                foreach (var column in columns)
                {
                    var prop = typeof(T).GetProperty(column.ColumnName);
                    var value = prop?.GetValue(entity);

                    // Guid'i string olarak kaydet (SQLite TEXT tipinde saklar)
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

                if (hasAutoIncrement)
                {
                    var result = cmd.ExecuteScalar();
                    // Auto increment ID'yi entity'ye set et
                    if (result != null)
                    {
                        SetPrimaryKeyValue(entity, result);
                    }
                    return result;
                }
                else
                {
                    cmd.ExecuteNonQuery();
                    // Auto increment olmayan primary key için mevcut değeri döndür
                    return GetPrimaryKeyValue(entity);
                }
            }
        }

        /// <summary>
        /// Toplu kayıt ekleme (Bulk SQL ile)
        /// </summary>
        public override void InsertBulk(string tableName, IEnumerable<T> entities)
        {
            EnsureConnected();

            // Liste boşsa işlem yapma
            var entityList = entities as IList<T> ?? entities.ToList();
            if (entityList.Count == 0)
                return;

            // Her 1000 kayıtlık batch'ler halinde işle
            // SQLite'ın değişken sınırı (999) var, bu yüzden batch size önemli
            // BulkOperations default 1000 ama biz entity özellik sayısına göre hesaplayacağız
            
            // Entity özelliklerini al
            var schema = EntitySchema;
            var insertableColumns = schema.Columns.Where(c => !c.IsAutoIncrement).ToList();
            int columnCount = insertableColumns.Count;
            
            // Eğer kolon yoksa (sadece auto-inc PK varsa?) 
            if (columnCount == 0)
            {
                // Fallback to loop
                base.InsertBulk(tableName, entityList);
                return;
            }

            // SQLite max variable limit usually 999 or 32766 depending on version/compile options
            // Güvenli taraf için 500 parametre sınırı koyalım (veya max 500 satır)
            // Aslında BulkOperations GenerateSqliteBulkInsert parametre kullanmıyor, string birleştiriyor (Values (...), (...))
            // Bu yüzden variable limitine takılmayız ama string uzunluk limitine takılabiliriz.
            // 500'erli gruplar güvenli.

            const int batchSize = 500;
            var performance = new Mechsoft.Storage.Performance.BulkOptions { BatchSize = batchSize };
            
            // Prepare entities (CreatedDate vs)
            foreach (var entity in entityList)
            {
                PrepareEntityForInsert(entity);
            }

            using (var transaction = _connection.BeginTransaction())
            {
                try
                {
                    // Batch'lere böl
                    foreach (var batch in Mechsoft.Storage.Performance.BulkOperations.Batch(entityList, batchSize))
                    {
                        var sql = Mechsoft.Storage.Performance.BulkOperations.GenerateSqliteBulkInsert(tableName, batch, schema);
                        
                        if (!string.IsNullOrEmpty(sql))
                        {
                            using (var cmd = new SQLiteCommand(sql, _connection))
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

            // Sadece entity'de gerçekten property olarak var olan sütunları dahil et
            var entityProperties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead)
                .Select(p => 
                {
                    var columnAttr = p.GetCustomAttribute<ColumnAttribute>();
                    return columnAttr?.Name ?? p.Name;
                })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var columns = schema.Columns.Where(c => !c.IsPrimaryKey && entityProperties.Contains(c.ColumnName)).ToList();
            var setClause = string.Join(", ", columns.Select(c => $"[{c.ColumnName}] = @{c.ColumnName}"));

            var sql = $"UPDATE [{tableName}] SET {setClause} WHERE [{pkColumn.ColumnName}] = @pk";

            using (var cmd = CreateCommand(sql))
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

                // Primary key Guid ise string'e çevir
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

            var sql = $"DELETE FROM [{tableName}] WHERE [{pkColumn.ColumnName}] = @id";

            using (var cmd = CreateCommand(sql))
            {
                // Guid ise string'e çevir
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

            var sql = $"SELECT * FROM [{tableName}] WHERE [{pkColumn.ColumnName}] = @id";

            using (var cmd = CreateCommand(sql))
            {
                // Guid ise string'e çevir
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

            var sql = $"SELECT * FROM [{tableName}]";
            var results = new List<T>();

            using (var cmd = CreateCommand(sql))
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
        /// Not: Basit ifadeler desteklenir, karmaşık LINQ ifadeleri için in-memory filtreleme yapılır
        /// </summary>
        public override IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate)
        {
            EnsureConnected();

            // Basit bir yaklaşım: tüm verileri çek ve in-memory filtrele
            // Daha gelişmiş bir implementasyon için expression visitor kullanılabilir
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

            using (var cmd = CreateCommand(sql))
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

            using (var cmd = CreateCommand(query))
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

            using (var cmd = CreateCommand(command))
            {
                AddParameters(cmd, parameters);
                return cmd.ExecuteNonQuery();
            }
        }

        #region Private Helper Methods

        /// <summary>
        /// DataReader'dan entity oluşturur
        /// </summary>
        private T MapReaderToEntity(SQLiteDataReader reader)
        {
            var entity = new T();
            var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanWrite);

            foreach (var prop in properties)
            {
                // Ignore attribute kontrolü
                if (prop.GetCustomAttribute<IgnoreAttribute>() != null)
                    continue;

                // Sütun adını belirle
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

            // Guid dönüşümü
            if (underlyingType == typeof(Guid))
            {
                return Guid.Parse(value.ToString());
            }

            // DateTime dönüşümü
            if (underlyingType == typeof(DateTime))
            {
                if (value is string strValue)
                    return DateTime.Parse(strValue);
                return Convert.ToDateTime(value);
            }

            // Enum dönüşümü
            if (underlyingType.IsEnum)
            {
                return Enum.ToObject(underlyingType, Convert.ToInt32(value));
            }

            // Boolean dönüşümü (SQLite'da INTEGER olarak saklanır)
            if (underlyingType == typeof(bool))
            {
                return Convert.ToInt64(value) != 0;
            }

            return Convert.ChangeType(value, underlyingType);
        }

        /// <summary>
        /// Anonymous object'ten parametre ekler
        /// </summary>
        private void AddParameters(SQLiteCommand cmd, object parameters)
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
                // SQL fonksiyonlarını tırnak içine alma
                var upperValue = strValue.ToUpperInvariant();
                if (upperValue == "CURRENT_TIMESTAMP" || upperValue == "CURRENT_DATE" || 
                    upperValue == "CURRENT_TIME" || upperValue.StartsWith("DATETIME(") ||
                    upperValue.StartsWith("DATE(") || upperValue.StartsWith("TIME("))
                {
                    return strValue;  // SQL fonksiyonu olarak döndür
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

        #region Transaction Support

        public override void BeginTransaction()
        {
            EnsureConnected();
            if (_transaction != null)
                throw new InvalidOperationException("Transaction zaten başlamış durumda.");

            _transaction = _connection.BeginTransaction();
        }

        public override void Commit()
        {
            if (_transaction == null)
                throw new InvalidOperationException("Aktif transaction yok.");

            try
            {
                _transaction.Commit();
            }
            finally
            {
                _transaction.Dispose();
                _transaction = null;
            }
        }

        public override void Rollback()
        {
            if (_transaction == null)
                return;

            try
            {
                _transaction.Rollback();
            }
            finally
            {
                _transaction.Dispose();
                _transaction = null;
            }
        }

        private SQLiteCommand CreateCommand(string sql)
        {
            var cmd = new SQLiteCommand(sql, _connection);
            if (_transaction != null)
                cmd.Transaction = _transaction;
            return cmd;
        }

        #endregion

        /// <summary>
        /// Kaynakları serbest bırakır
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _transaction?.Dispose();
                Disconnect();
            }
            base.Dispose(disposing);
        }
    }
}
