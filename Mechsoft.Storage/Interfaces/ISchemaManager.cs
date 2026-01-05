using System;
using System.Collections.Generic;
using Mechsoft.Storage.Models;

namespace Mechsoft.Storage.Interfaces
{
    /// <summary>
    /// Schema yönetimi için interface.
    /// Tablo oluşturma, değiştirme ve senkronizasyon işlemlerini yönetir.
    /// </summary>
    public interface ISchemaManager
    {
        /// <summary>
        /// Verilen tip için tablo şemasını çıkarır
        /// </summary>
        /// <typeparam name="T">Entity tipi</typeparam>
        /// <returns>Tablo şema bilgisi</returns>
        TableSchema GetSchema<T>() where T : class;

        /// <summary>
        /// Verilen tip için tablo şemasını çıkarır
        /// </summary>
        /// <param name="type">Entity tipi</param>
        /// <returns>Tablo şema bilgisi</returns>
        TableSchema GetSchema(Type type);

        /// <summary>
        /// İki şema arasındaki farkları tespit eder
        /// </summary>
        /// <param name="currentSchema">Mevcut tablo şeması</param>
        /// <param name="targetSchema">Hedef tablo şeması</param>
        /// <returns>Şema değişiklikleri listesi</returns>
        IEnumerable<SchemaChange> CompareSchemas(TableSchema currentSchema, TableSchema targetSchema);

        /// <summary>
        /// Veritabanındaki mevcut tablo şemasını okur
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>Mevcut tablo şeması veya null</returns>
        TableSchema GetCurrentTableSchema(string tableName);
    }
}
