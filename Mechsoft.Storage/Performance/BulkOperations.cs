using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using Mechsoft.Storage.Models;

namespace Mechsoft.Storage.Performance
{
    /// <summary>
    /// Bulk operasyonlar için yardımcı sınıf.
    /// Toplu insert, update ve delete işlemlerini optimize eder.
    /// </summary>
    public static class BulkOperations
    {
        /// <summary>
        /// Varsayılan batch boyutu
        /// </summary>
        public const int DefaultBatchSize = 1000;

        /// <summary>
        /// Entity listesini batch'lere böler
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <param name="source">Kaynak liste</param>
        /// <param name="batchSize">Batch boyutu</param>
        /// <returns>Batch'ler halinde entity listeleri</returns>
        public static IEnumerable<IList<T>> Batch<T>(this IEnumerable<T> source, int batchSize = DefaultBatchSize)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            if (batchSize <= 0)
                batchSize = DefaultBatchSize;

            var batch = new List<T>(batchSize);

            foreach (var item in source)
            {
                batch.Add(item);

                if (batch.Count >= batchSize)
                {
                    yield return batch;
                    batch = new List<T>(batchSize);
                }
            }

            if (batch.Count > 0)
            {
                yield return batch;
            }
        }

        /// <summary>
        /// SQLite için bulk insert SQL'i oluşturur
        /// </summary>
        public static string GenerateSqliteBulkInsert<T>(string tableName, IList<T> entities, TableSchema schema) where T : class
        {
            if (entities == null || entities.Count == 0)
                return null;

            var columns = schema.Columns
                .Where(c => !c.IsAutoIncrement)
                .ToList();

            var columnNames = string.Join(", ", columns.Select(c => $"\"{c.ColumnName}\""));
            var sb = new StringBuilder();

            sb.AppendLine($"INSERT INTO \"{tableName}\" ({columnNames}) VALUES");

            var valueRows = new List<string>();
            foreach (var entity in entities)
            {
                var values = columns.Select(c =>
                {
                    var prop = typeof(T).GetProperty(c.ColumnName);
                    var value = prop?.GetValue(entity);
                    return FormatSqlValue(value, c.ClrType);
                });
                valueRows.Add($"({string.Join(", ", values)})");
            }

            sb.AppendLine(string.Join(",\n", valueRows));
            return sb.ToString();
        }

        /// <summary>
        /// SQL Server için bulk insert SQL'i oluşturur (INSERT INTO ... VALUES ile)
        /// </summary>
        public static string GenerateMsSqlBulkInsert<T>(string tableName, IList<T> entities, TableSchema schema) where T : class
        {
            if (entities == null || entities.Count == 0)
                return null;

            var columns = schema.Columns
                .Where(c => !c.IsAutoIncrement)
                .ToList();

            var columnNames = string.Join(", ", columns.Select(c => $"[{c.ColumnName}]"));
            var sb = new StringBuilder();

            sb.AppendLine($"INSERT INTO [{tableName}] ({columnNames}) VALUES");

            var valueRows = new List<string>();
            foreach (var entity in entities)
            {
                var values = columns.Select(c =>
                {
                    var prop = typeof(T).GetProperty(c.ColumnName);
                    var value = prop?.GetValue(entity);
                    return FormatSqlValue(value, c.ClrType);
                });
                valueRows.Add($"({string.Join(", ", values)})");
            }

            sb.AppendLine(string.Join(",\n", valueRows));
            return sb.ToString();
        }

        /// <summary>
        /// PostgreSQL için bulk insert SQL'i oluşturur
        /// </summary>
        public static string GeneratePostgreSqlBulkInsert<T>(string tableName, IList<T> entities, TableSchema schema) where T : class
        {
            if (entities == null || entities.Count == 0)
                return null;

            var columns = schema.Columns
                .Where(c => !c.IsAutoIncrement)
                .ToList();

            var columnNames = string.Join(", ", columns.Select(c => $"\"{c.ColumnName}\""));
            var sb = new StringBuilder();

            sb.AppendLine($"INSERT INTO \"{tableName}\" ({columnNames}) VALUES");

            var valueRows = new List<string>();
            foreach (var entity in entities)
            {
                var values = columns.Select(c =>
                {
                    var prop = typeof(T).GetProperty(c.ColumnName);
                    var value = prop?.GetValue(entity);
                    return FormatSqlValue(value, c.ClrType);
                });
                valueRows.Add($"({string.Join(", ", values)})");
            }

            sb.AppendLine(string.Join(",\n", valueRows));
            return sb.ToString();
        }

        /// <summary>
        /// MySQL için bulk insert SQL'i oluşturur
        /// </summary>
        public static string GenerateMySqlBulkInsert<T>(string tableName, IList<T> entities, TableSchema schema) where T : class
        {
            if (entities == null || entities.Count == 0)
                return null;

            var columns = schema.Columns
                .Where(c => !c.IsAutoIncrement)
                .ToList();

            var columnNames = string.Join(", ", columns.Select(c => $"`{c.ColumnName}`"));
            var sb = new StringBuilder();

            sb.AppendLine($"INSERT INTO `{tableName}` ({columnNames}) VALUES");

            var valueRows = new List<string>();
            foreach (var entity in entities)
            {
                var values = columns.Select(c =>
                {
                    var prop = typeof(T).GetProperty(c.ColumnName);
                    var value = prop?.GetValue(entity);
                    return FormatSqlValue(value, c.ClrType);
                });
                valueRows.Add($"({string.Join(", ", values)})");
            }

            sb.AppendLine(string.Join(",\n", valueRows));
            return sb.ToString();
        }

        /// <summary>
        /// Değeri SQL formatına dönüştürür
        /// </summary>
        private static string FormatSqlValue(object value, Type type)
        {
            if (value == null)
                return "NULL";

            if (type == typeof(string))
                return $"'{EscapeSqlString(value.ToString())}'";

            if (type == typeof(DateTime) || type == typeof(DateTime?))
            {
                var dt = (DateTime)value;
                return $"'{dt:yyyy-MM-dd HH:mm:ss}'";
            }

            if (type == typeof(bool) || type == typeof(bool?))
                return (bool)value ? "1" : "0";

            if (type == typeof(Guid) || type == typeof(Guid?))
                return $"'{value}'";

            if (type == typeof(decimal) || type == typeof(decimal?) ||
                type == typeof(double) || type == typeof(double?) ||
                type == typeof(float) || type == typeof(float?))
            {
                return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
            }

            if (type == typeof(byte[]))
            {
                var bytes = (byte[])value;
                return $"X'{BitConverter.ToString(bytes).Replace("-", "")}'";
            }

            return value.ToString();
        }

        /// <summary>
        /// SQL string escape işlemi
        /// </summary>
        private static string EscapeSqlString(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            return value.Replace("'", "''");
        }

        /// <summary>
        /// DataTable'dan bulk insert için IDataReader oluşturur
        /// </summary>
        public static DataTable ToDataTable<T>(IEnumerable<T> entities, TableSchema schema) where T : class
        {
            var dataTable = new DataTable();

            // Kolonları ekle
            foreach (var column in schema.Columns.Where(c => !c.IsAutoIncrement))
            {
                var dataType = Nullable.GetUnderlyingType(column.ClrType) ?? column.ClrType;
                dataTable.Columns.Add(column.ColumnName, dataType);
            }

            // Satırları ekle
            foreach (var entity in entities)
            {
                var row = dataTable.NewRow();
                foreach (var column in schema.Columns.Where(c => !c.IsAutoIncrement))
                {
                    var prop = typeof(T).GetProperty(column.ColumnName);
                    var value = prop?.GetValue(entity);
                    row[column.ColumnName] = value ?? DBNull.Value;
                }
                dataTable.Rows.Add(row);
            }

            return dataTable;
        }
    }

    /// <summary>
    /// Bulk işlem sonucu
    /// </summary>
    public class BulkOperationResult
    {
        /// <summary>
        /// İşlem başarılı mı?
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Etkilenen kayıt sayısı
        /// </summary>
        public int AffectedRows { get; set; }

        /// <summary>
        /// İşlem süresi (milisaniye)
        /// </summary>
        public long ElapsedMilliseconds { get; set; }

        /// <summary>
        /// Hata mesajı (varsa)
        /// </summary>
        public string ErrorMessage { get; set; }

        /// <summary>
        /// Batch sayısı
        /// </summary>
        public int BatchCount { get; set; }
    }

    /// <summary>
    /// Bulk işlem seçenekleri
    /// </summary>
    public class BulkOptions
    {
        /// <summary>
        /// Batch boyutu
        /// </summary>
        public int BatchSize { get; set; } = BulkOperations.DefaultBatchSize;

        /// <summary>
        /// Transaction kullanılsın mı?
        /// </summary>
        public bool UseTransaction { get; set; } = true;

        /// <summary>
        /// Timeout (saniye)
        /// </summary>
        public int TimeoutSeconds { get; set; } = 300;

        /// <summary>
        /// Hata durumunda devam edilsin mi?
        /// </summary>
        public bool ContinueOnError { get; set; } = false;

        /// <summary>
        /// İlerleme callback'i
        /// </summary>
        public Action<int, int> ProgressCallback { get; set; }
    }
}
