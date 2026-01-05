using Mechsoft.Storage.Attributes;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Mechsoft.Storage.Interfaces;
using Mechsoft.Storage.Models;

namespace Mechsoft.Storage.Schema
{
    /// <summary>
    /// Schema yönetimini gerçekleştiren sınıf.
    /// Class yapısından tablo şeması çıkarır ve şema karşılaştırması yapar.
    /// </summary>
    public class SchemaManager : ISchemaManager
    {
        /// <summary>
        /// Verilen tip için tablo şemasını çıkarır
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <returns>Tablo şema bilgisi</returns>
        public TableSchema GetSchema<T>() where T : class
        {
            return GetSchema(typeof(T));
        }

        /// <summary>
        /// Verilen tip için tablo şemasını çıkarır
        /// </summary>
        /// <param name="type">Entity tipi</param>
        /// <returns>Tablo şema bilgisi</returns>
        public TableSchema GetSchema(Type type)
        {
            if (type == null)
                throw new ArgumentNullException(nameof(type));

            var schema = new TableSchema();

            // Tablo adını belirle
            var tableAttr = type.GetCustomAttribute<TableAttribute>();
            schema.TableName = tableAttr != null ? tableAttr.Name : type.Name;

            // Property'leri işle
            var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite);

            foreach (var prop in properties)
            {
                // Ignore attribute'u varsa atla
                if (prop.GetCustomAttribute<IgnoreAttribute>() != null)
                    continue;

                var column = CreateColumnSchema(prop);
                schema.Columns.Add(column);

                if (column.IsPrimaryKey)
                    schema.PrimaryKeyColumn = column.ColumnName;
            }

            // Primary key yoksa "Id" veya "{TypeName}Id" ara
            if (string.IsNullOrEmpty(schema.PrimaryKeyColumn))
            {
                var idColumn = schema.Columns.FirstOrDefault(c =>
                    c.ColumnName.Equals("Id", StringComparison.OrdinalIgnoreCase) ||
                    c.ColumnName.Equals(type.Name + "Id", StringComparison.OrdinalIgnoreCase));

                if (idColumn != null)
                {
                    idColumn.IsPrimaryKey = true;
                    idColumn.IsAutoIncrement = true;
                    schema.PrimaryKeyColumn = idColumn.ColumnName;
                }
            }

            // Standart alanları otomatik ekle (eğer yoksa)
            EnsureStandardColumns(schema, type);

            return schema;
        }

        /// <summary>
        /// Property'den sütun şeması oluşturur
        /// </summary>
        /// <param name="property">Property bilgisi</param>
        /// <returns>Sütun şeması</returns>
        private ColumnSchema CreateColumnSchema(PropertyInfo property)
        {
            var column = new ColumnSchema();

            // Sütun adını belirle
            var columnAttr = property.GetCustomAttribute<ColumnAttribute>();
            column.ColumnName = columnAttr?.Name ?? property.Name;
            column.Order = columnAttr?.Order ?? 0;

            // CLR tipini ayarla
            column.ClrType = property.PropertyType;

            // Nullable kontrolü
            var nullableAttr = property.GetCustomAttribute<NullableAttribute>();
            if (nullableAttr != null)
            {
                column.IsNullable = nullableAttr.AllowNull;
            }
            else
            {
                // Nullable<T> veya reference type ise nullable kabul et
                column.IsNullable = IsNullableType(property.PropertyType);
            }

            // Primary key kontrolü
            var pkAttr = property.GetCustomAttribute<PrimaryKeyAttribute>();
            if (pkAttr != null)
            {
                column.IsPrimaryKey = true;
                column.IsAutoIncrement = pkAttr.AutoIncrement;
                column.IsNullable = false;
            }

            // Max length
            if (columnAttr != null && columnAttr.MaxLength > 0)
            {
                column.MaxLength = columnAttr.MaxLength;
            }

            // DbType override
            if (columnAttr != null && !string.IsNullOrEmpty(columnAttr.DbType))
            {
                column.DbType = columnAttr.DbType;
            }

            // Default value
            var defaultAttr = property.GetCustomAttribute<DefaultValueAttribute>();
            if (defaultAttr != null)
            {
                column.DefaultValue = defaultAttr.Value;
            }

            // Index
            var indexAttr = property.GetCustomAttribute<IndexAttribute>();
            if (indexAttr != null)
            {
                column.IsIndexed = true;
                column.IsUnique = indexAttr.IsUnique;
            }

            // Unique
            if (property.GetCustomAttribute<UniqueAttribute>() != null)
            {
                column.IsUnique = true;
            }

            return column;
        }

        /// <summary>
        /// Tipin nullable olup olmadığını kontrol eder
        /// </summary>
        /// <param name="type">Kontrol edilecek tip</param>
        /// <returns>Nullable ise true</returns>
        private bool IsNullableType(Type type)
        {
            // Nullable<T> kontrolü
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>))
                return true;

            // Value type ise nullable değil (Nullable<T> hariç)
            if (type.IsValueType)
                return false;

            // Reference type ise nullable
            return true;
        }

        /// <summary>
        /// İki şema arasındaki farkları tespit eder
        /// </summary>
        /// <param name="currentSchema">Mevcut tablo şeması (veritabanındaki)</param>
        /// <param name="targetSchema">Hedef tablo şeması (class'tan çıkarılan)</param>
        /// <returns>Şema değişiklikleri listesi</returns>
        public IEnumerable<SchemaChange> CompareSchemas(TableSchema currentSchema, TableSchema targetSchema)
        {
            var changes = new List<SchemaChange>();

            if (currentSchema == null)
                throw new ArgumentNullException(nameof(currentSchema));
            if (targetSchema == null)
                throw new ArgumentNullException(nameof(targetSchema));

            // Hedef şemadaki her sütunu kontrol et
            foreach (var targetColumn in targetSchema.Columns)
            {
                var currentColumn = currentSchema.Columns
                    .FirstOrDefault(c => c.ColumnName.Equals(targetColumn.ColumnName, StringComparison.OrdinalIgnoreCase));

                if (currentColumn == null)
                {
                    // Yeni sütun eklenmeli
                    changes.Add(new SchemaChange
                    {
                        ChangeType = SchemaChangeType.AddColumn,
                        ColumnName = targetColumn.ColumnName,
                        NewColumn = targetColumn,
                        Description = $"Yeni sütun ekleniyor: {targetColumn.ColumnName}"
                    });
                }
                else
                {
                    // Sütun tipi değişmiş mi?
                    if (!AreTypesCompatible(currentColumn.ClrType, targetColumn.ClrType))
                    {
                        changes.Add(new SchemaChange
                        {
                            ChangeType = SchemaChangeType.AlterColumnType,
                            ColumnName = targetColumn.ColumnName,
                            OldColumn = currentColumn,
                            NewColumn = targetColumn,
                            Description = $"Sütun tipi değiştiriliyor: {targetColumn.ColumnName}"
                        });
                    }

                    // Nullable durumu değişmiş mi?
                    if (currentColumn.IsNullable != targetColumn.IsNullable)
                    {
                        changes.Add(new SchemaChange
                        {
                            ChangeType = SchemaChangeType.AlterColumnNullable,
                            ColumnName = targetColumn.ColumnName,
                            OldColumn = currentColumn,
                            NewColumn = targetColumn,
                            Description = $"Sütun nullable durumu değiştiriliyor: {targetColumn.ColumnName}"
                        });
                    }
                }
            }

            // Mevcut şemada olup hedefte olmayan sütunlar (silme adayları)
            // Not: Güvenlik açısından otomatik silme yapmıyoruz, sadece raporluyoruz
            foreach (var currentColumn in currentSchema.Columns)
            {
                var targetColumn = targetSchema.Columns
                    .FirstOrDefault(c => c.ColumnName.Equals(currentColumn.ColumnName, StringComparison.OrdinalIgnoreCase));

                if (targetColumn == null)
                {
                    changes.Add(new SchemaChange
                    {
                        ChangeType = SchemaChangeType.DropColumn,
                        ColumnName = currentColumn.ColumnName,
                        OldColumn = currentColumn,
                        Description = $"Sütun class'ta bulunamadı (silinebilir): {currentColumn.ColumnName}"
                    });
                }
            }

            return changes;
        }

        /// <summary>
        /// İki CLR tipinin uyumlu olup olmadığını kontrol eder
        /// </summary>
        /// <param name="type1">İlk tip</param>
        /// <param name="type2">İkinci tip</param>
        /// <returns>Uyumlu ise true</returns>
        private bool AreTypesCompatible(Type type1, Type type2)
        {
            if (type1 == null || type2 == null)
                return false;

            // Nullable wrapper'ları kaldır
            var underlyingType1 = Nullable.GetUnderlyingType(type1) ?? type1;
            var underlyingType2 = Nullable.GetUnderlyingType(type2) ?? type2;

            return underlyingType1 == underlyingType2;
        }

        /// <summary>
        /// Standart alanların (ID, Name, Status, CreatedDate, UpdatedDate, DeletedDate) 
        /// şemada olup olmadığını kontrol eder ve eksik olanları ekler
        /// </summary>
        /// <param name="schema">Tablo şeması</param>
        /// <param name="type">Entity tipi</param>
        private void EnsureStandardColumns(TableSchema schema, Type type)
        {
            // ID alanı kontrolü - Primary key yoksa ekle
            if (string.IsNullOrEmpty(schema.PrimaryKeyColumn))
            {
                var idColumn = new ColumnSchema
                {
                    ColumnName = "Id",
                    ClrType = typeof(int),
                    IsPrimaryKey = true,
                    IsAutoIncrement = true,
                    IsNullable = false
                };
                schema.Columns.Insert(0, idColumn);
                schema.PrimaryKeyColumn = "Id";
            }

            // Name alanı kontrolü
            if (!schema.Columns.Any(c => c.ColumnName.Equals("Name", StringComparison.OrdinalIgnoreCase)))
            {
                var nameColumn = new ColumnSchema
                {
                    ColumnName = "Name",
                    ClrType = typeof(string),
                    IsNullable = true,
                    MaxLength = 255
                };
                schema.Columns.Add(nameColumn);
            }

            // Status alanı kontrolü (aktif/pasif durumu için boolean)
            if (!schema.Columns.Any(c => c.ColumnName.Equals("Status", StringComparison.OrdinalIgnoreCase)))
            {
                var statusColumn = new ColumnSchema
                {
                    ColumnName = "Status",
                    ClrType = typeof(bool),
                    IsNullable = false,
                    DefaultValue = true  // Varsayılan olarak aktif (1)
                };
                schema.Columns.Add(statusColumn);
            }

            // CreatedDate alanı kontrolü
            // SQLite için CURRENT_TIMESTAMP kullanıyoruz
            if (!schema.Columns.Any(c => c.ColumnName.Equals("CreatedDate", StringComparison.OrdinalIgnoreCase)))
            {
                var createdDateColumn = new ColumnSchema
                {
                    ColumnName = "CreatedDate",
                    ClrType = typeof(DateTime),
                    IsNullable = false,
                    DefaultValue = "CURRENT_TIMESTAMP"  // SQLite uyumlu varsayılan değer
                };
                schema.Columns.Add(createdDateColumn);
            }

            // UpdatedDate alanı kontrolü
            if (!schema.Columns.Any(c => c.ColumnName.Equals("UpdatedDate", StringComparison.OrdinalIgnoreCase)))
            {
                var updatedDateColumn = new ColumnSchema
                {
                    ColumnName = "UpdatedDate",
                    ClrType = typeof(DateTime?),
                    IsNullable = true
                };
                schema.Columns.Add(updatedDateColumn);
            }

            // DeletedDate alanı kontrolü
            if (!schema.Columns.Any(c => c.ColumnName.Equals("DeletedDate", StringComparison.OrdinalIgnoreCase)))
            {
                var deletedDateColumn = new ColumnSchema
                {
                    ColumnName = "DeletedDate",
                    ClrType = typeof(DateTime?),
                    IsNullable = true
                };
                schema.Columns.Add(deletedDateColumn);
            }
        }

        /// <summary>
        /// Veritabanındaki mevcut tablo şemasını okur
        /// Not: Bu metot provider'a özgü olduğundan base implementasyon null döner
        /// Provider'lar bu metodu override etmelidir
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>Mevcut tablo şeması veya null</returns>
        public virtual TableSchema GetCurrentTableSchema(string tableName)
        {
            // Bu metot her provider tarafından override edilmelidir
            return null;
        }
    }
}
