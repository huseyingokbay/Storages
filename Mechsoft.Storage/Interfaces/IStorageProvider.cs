using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace Mechsoft.Storage.Interfaces
{
    /// <summary>
    /// Tüm storage provider'ların implement etmesi gereken temel interface.
    /// CRUD operasyonları ve schema yönetimi için gerekli metotları tanımlar.
    /// </summary>
    /// <typeparam name="T">Depolanacak entity tipi</typeparam>
    public interface IStorageProvider<T> : IDisposable where T : class, new()
    {
        /// <summary>
        /// Provider'ın benzersiz adı (örn: "SQLite", "MsSQL", "LiteDB")
        /// </summary>
        string ProviderName { get; }

        /// <summary>
        /// Bağlantı durumunu kontrol eder
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// Veritabanına bağlantı açar
        /// </summary>
        void Connect();

        /// <summary>
        /// Veritabanı bağlantısını kapatır
        /// </summary>
        void Disconnect();

        /// <summary>
        /// Tablonun veritabanında var olup olmadığını kontrol eder
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>Tablo varsa true, yoksa false</returns>
        bool TableExists(string tableName);

        /// <summary>
        /// Verilen class yapısına göre tablo oluşturur
        /// </summary>
        /// <param name="tableName">Oluşturulacak tablo adı</param>
        void CreateTable(string tableName);

        /// <summary>
        /// Class'taki değişikliklere göre tabloyu günceller (ALTER)
        /// </summary>
        /// <param name="tableName">Güncellenecek tablo adı</param>
        void AlterTable(string tableName);

        /// <summary>
        /// Tablo yapısını senkronize eder (yoksa oluşturur, değiştiyse alter yapar)
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        void EnsureTable(string tableName);

        /// <summary>
        /// Yeni kayıt ekler
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="entity">Eklenecek entity</param>
        /// <returns>Eklenen kaydın ID'si</returns>
        object Insert(string tableName, T entity);

        /// <summary>
        /// Toplu kayıt ekleme
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="entities">Eklenecek entity listesi</param>
        void InsertBulk(string tableName, IEnumerable<T> entities);

        /// <summary>
        /// Mevcut kaydı günceller
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="entity">Güncellenecek entity</param>
        /// <returns>Güncelleme başarılıysa true</returns>
        bool Update(string tableName, T entity);

        /// <summary>
        /// Kaydı siler
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="id">Silinecek kaydın ID'si</param>
        /// <returns>Silme başarılıysa true</returns>
        bool Delete(string tableName, object id);

        /// <summary>
        /// Koşula göre kayıtları siler
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="predicate">Silme koşulu</param>
        /// <returns>Silinen kayıt sayısı</returns>
        int DeleteWhere(string tableName, Expression<Func<T, bool>> predicate);

        /// <summary>
        /// ID'ye göre tek kayıt getirir
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="id">Kayıt ID'si</param>
        /// <returns>Bulunan entity veya null</returns>
        T GetById(string tableName, object id);

        /// <summary>
        /// Tüm kayıtları getirir
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>Tüm kayıtların listesi</returns>
        IEnumerable<T> GetAll(string tableName);

        /// <summary>
        /// Koşula göre kayıtları getirir
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="predicate">Filtreleme koşulu</param>
        /// <returns>Koşula uyan kayıtların listesi</returns>
        IEnumerable<T> Find(string tableName, Expression<Func<T, bool>> predicate);

        /// <summary>
        /// Kayıt sayısını döndürür
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <returns>Toplam kayıt sayısı</returns>
        long Count(string tableName);

        /// <summary>
        /// Koşula göre kayıt sayısını döndürür
        /// </summary>
        /// <param name="tableName">Tablo adı</param>
        /// <param name="predicate">Sayım koşulu</param>
        /// <returns>Koşula uyan kayıt sayısı</returns>
        long Count(string tableName, Expression<Func<T, bool>> predicate);

        /// <summary>
        /// Ham SQL sorgusu çalıştırır (destekleyen provider'lar için)
        /// </summary>
        /// <param name="query">SQL sorgusu</param>
        /// <param name="parameters">Sorgu parametreleri</param>
        /// <returns>Sorgu sonuçları</returns>
        IEnumerable<T> ExecuteQuery(string query, object parameters = null);

        /// <summary>
        /// Ham SQL komutu çalıştırır (destekleyen provider'lar için)
        /// </summary>
        /// <param name="command">SQL komutu</param>
        /// <param name="parameters">Komut parametreleri</param>
        /// <returns>Etkilenen satır sayısı</returns>
        int ExecuteNonQuery(string command, object parameters = null);

        /// <summary>
        /// Transaction başlatır
        /// </summary>
        void BeginTransaction();

        /// <summary>
        /// Transaction'ı commit eder
        /// </summary>
        void Commit();

        /// <summary>
        /// Transaction'ı rollback eder
        /// </summary>
        void Rollback();
    }
}
