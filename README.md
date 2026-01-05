# UniversalStorage

Çoklu veritabanı desteğine sahip .NET 4.8 için universal storage kütüphanesi.

## Özellikler

- **Çoklu Provider Desteği**: SQLite, MS SQL Server, LiteDB, DuckDB ve FileStorage (JSON)
- **Otomatik Şema Yönetimi**: Class yapısından otomatik tablo oluşturma
- **Şema Senkronizasyonu**: Class değişikliklerinde otomatik ALTER TABLE
- **Attribute Tabanlı Mapping**: Primary key, index, unique, nullable vb. attribute'lar
- **Convention Over Configuration**: Attribute olmadan da çalışır (Id convention)
- **LINQ Desteği**: Find metodu ile lambda expression filtreleme
- **Toplu İşlemler**: InsertBulk ile performanslı toplu ekleme
- **Factory Pattern**: Kolay provider oluşturma için factory helper'lar

## Desteklenen Provider'lar

| Provider | Açıklama | Connection String Örneği |
|----------|----------|-------------------------|
| SQLite | Hafif, dosya tabanlı SQL veritabanı | `Data Source=database.db;Version=3;` |
| MsSQL | Microsoft SQL Server | `Server=localhost;Database=MyDb;...` |
| LiteDB | NoSQL doküman veritabanı | `database.db` |
| DuckDB | Analitik veritabanı | `DataSource=database.duckdb` |
| FileStorage | JSON dosya tabanlı | `C:\Data\Storage` (klasör yolu) |

## Kurulum

NuGet paketlerini yükleyin:

```
Install-Package System.Data.SQLite.Core
Install-Package LiteDB
Install-Package DuckDB.NET.Data
Install-Package Newtonsoft.Json
```

## Kullanım

### 1. Entity Tanımlama

```csharp
using Mechsoft.Storage.Attributes;

[Table("Users")]
public class User
{
    [PrimaryKey(autoIncrement: true)]
    public int Id { get; set; }

    [Column(MaxLength = 100)]
    [Index]
    public string Username { get; set; }

    [Unique]
    public string Email { get; set; }

    [Nullable(true)]
    public int? Age { get; set; }

    [DefaultValue(true)]
    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }
}
```

### 2. StorageManager Kullanımı

```csharp
using Mechsoft.Storage;

// SQLite ile
using (var manager = new StorageManager<User>(
    StorageProviderType.SQLite,
    "Data Source=users.db;Version=3;"))
{
    manager.Connect();
    manager.EnsureTable(); // Tablo yoksa oluştur, değiştiyse güncelle

    // Insert
    var user = new User
    {
        Username = "johndoe",
        Email = "john@example.com",
        Age = 30,
        CreatedAt = DateTime.Now
    };
    var id = manager.Insert(user);

    // GetById
    var retrieved = manager.GetById(id);

    // Update
    retrieved.Age = 31;
    manager.Update(retrieved);

    // Find
    var activeUsers = manager.Find(u => u.IsActive);
    var adults = manager.Find(u => u.Age >= 18);

    // GetAll
    var allUsers = manager.GetAll();

    // Count
    var totalCount = manager.Count();
    var activeCount = manager.Count(u => u.IsActive);

    // Delete
    manager.Delete(id);

    // DeleteWhere
    manager.DeleteWhere(u => !u.IsActive);
}
```

### 3. Factory Kullanımı

```csharp
using Mechsoft.Storage;

// SQLite
var sqliteManager = StorageManagerFactory.CreateSqlite<User>("users.db");

// LiteDB
var liteDbManager = StorageManagerFactory.CreateLiteDb<User>("users.litedb");

// FileStorage
var fileManager = StorageManagerFactory.CreateFileStorage<User>("C:\\Data\\Users");

// DuckDB
var duckManager = StorageManagerFactory.CreateDuckDb<User>("analytics.duckdb");

// MS SQL
var mssqlManager = StorageManagerFactory.CreateMsSql<User>(
    "Server=localhost;Database=MyDb;Integrated Security=true;");
```

### 4. Toplu Ekleme

```csharp
var users = Enumerable.Range(1, 1000)
    .Select(i => new User
    {
        Username = $"user{i}",
        Email = $"user{i}@example.com",
        CreatedAt = DateTime.Now
    })
    .ToList();

manager.InsertBulk(users);
```

### 5. Provider Değiştirme ve Veri Taşıma

```csharp
// SQLite'dan LiteDB'ye veri taşıma
using (var sqliteManager = StorageManagerFactory.CreateSqlite<User>("old.db"))
using (var liteDbManager = StorageManagerFactory.CreateLiteDb<User>("new.litedb"))
{
    sqliteManager.Connect();
    liteDbManager.Connect();

    sqliteManager.MigrateData(liteDbManager);
}
```

## Attribute'lar

| Attribute | Kullanım | Açıklama |
|-----------|----------|----------|
| `[Table("name")]` | Class | Tablo adını belirler |
| `[PrimaryKey(autoIncrement)]` | Property | Primary key işaretler |
| `[Column("name", MaxLength)]` | Property | Sütun adı ve uzunluk |
| `[Nullable(bool)]` | Property | NULL değer izni |
| `[Index]` | Property | Index oluşturur |
| `[Unique]` | Property | Unique constraint |
| `[DefaultValue(value)]` | Property | Varsayılan değer |
| `[Ignore]` | Property | Veritabanına dahil etmez |

## Convention'lar

Attribute kullanılmadığında:
- Tablo adı = Class adı
- `Id` veya `{ClassName}Id` property'si otomatik primary key olur
- Reference type'lar nullable, value type'lar non-nullable
- Nullable<T> property'ler nullable

## Proje Yapısı

```
UniversalStorage/
├── Mechsoft.Storage/
│   ├── Attributes/          # Mapping attribute'ları
│   ├── Interfaces/          # IStorageProvider, ISchemaManager
│   ├── Models/              # TableSchema, ColumnSchema
│   ├── Providers/           # Provider implementasyonları
│   │   ├── BaseStorageProvider.cs
│   │   ├── SqliteStorageProvider.cs
│   │   ├── MsSqlStorageProvider.cs
│   │   ├── LiteDbStorageProvider.cs
│   │   ├── DuckDbStorageProvider.cs
│   │   └── FileStorageProvider.cs
│   ├── Schema/              # SchemaManager, TypeMapper
│   └── StorageManager.cs    # Ana yönetici sınıf
└── UniversalStorage.Tests/  # Unit testler
```

## Lisans

MIT License
