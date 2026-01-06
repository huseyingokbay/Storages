# CLAUDE.MD - Mechsoft.Storage Project Guide

## Project Overview

**Mechsoft.Storage** is a universal storage library for .NET Framework 4.7.2 that provides a unified interface for working with multiple database and storage providers. The library supports SQL databases (SQLite, MS SQL, MySQL, PostgreSQL, Oracle, Firebird), NoSQL databases (MongoDB, LiteDB, CosmosDB, Redis, DuckDB), and file-based storage.

## Core Architecture

### Design Patterns

1. **Provider Pattern**: Multiple storage implementations behind a common interface (`IStorageProvider`)
2. **Factory Pattern**: Helper methods for creating configured storage managers
3. **Repository Pattern**: `StorageManager<T>` acts as a generic repository
4. **Convention over Configuration**: Smart defaults with attribute-based customization

### Key Components

```
Mechsoft.Storage/
├── Attributes/              # Mapping attributes for entities
│   ├── StorageAttributes.cs # [Table], [PrimaryKey], [Column], [Index], etc.
│   └── ForeignTableAttribute.cs
├── Interfaces/
│   ├── IStorageProvider.cs      # Core provider interface
│   ├── IAsyncStorageProvider.cs # Async operations
│   └── ISchemaManager.cs        # Schema management
├── Models/
│   ├── BaseEntity.cs            # Optional base class
│   └── TableSchema.cs           # Schema metadata
├── Providers/                   # Provider implementations
│   ├── BaseStorageProvider.cs   # Common functionality
│   ├── SqliteStorageProvider.cs
│   ├── MsSqlStorageProvider.cs
│   ├── PostgreSqlStorageProvider.cs
│   ├── MySqlStorageProvider.cs
│   ├── OracleStorageProvider.cs
│   ├── FirebirdStorageProvider.cs
│   ├── MongoDbStorageProvider.cs
│   ├── LiteDbStorageProvider.cs
│   ├── CosmosDbStorageProvider.cs
│   ├── RedisStorageProvider.cs
│   ├── DuckDbStorageProvider.cs
│   ├── InMemoryStorageProvider.cs
│   └── FileStorageProvider.cs
├── Schema/
│   ├── SchemaManager.cs         # Generates schemas from classes
│   └── TypeMapper.cs            # Maps .NET types to DB types
├── Caching/
│   ├── ICacheProvider.cs
│   └── MemoryCacheProvider.cs
├── Performance/
│   ├── BulkOperations.cs
│   ├── BatchOperation.cs
│   ├── ConnectionPool.cs
│   └── PerformanceExtensions.cs
└── StorageManager.cs            # Main API entry point
```

## Development Guidelines

### Adding a New Provider

When implementing a new storage provider:

1. **Inherit from `BaseStorageProvider<T>`** or implement `IStorageProvider<T>`
2. **Implement required methods**:
   - `Connect()` / `Disconnect()`
   - `Insert()`, `Update()`, `Delete()`
   - `GetById()`, `GetAll()`, `Find()`
   - `Count()`, `InsertBulk()`
   - `EnsureTable()` - Schema creation/migration
3. **Use `SchemaManager`** to generate table schema from entity class
4. **Handle provider-specific connection strings**
5. **Add factory method** to `StorageManagerFactory`
6. **Write comprehensive tests** in `Mechsoft.Storage.Test/Providers/`

### Entity Conventions

**Without Attributes:**
- Table name = class name
- Property named `Id` or `{ClassName}Id` becomes primary key
- Reference types (string, class) are nullable
- Value types (int, bool) are non-nullable
- `Nullable<T>` properties are nullable

**With Attributes:**
```csharp
[Table("CustomTableName")]
public class MyEntity
{
    [PrimaryKey(autoIncrement: true)]
    public int Id { get; set; }

    [Column("custom_name", MaxLength = 100)]
    [Index]
    [Unique]
    public string Name { get; set; }

    [Nullable(true)]
    public int? Age { get; set; }

    [DefaultValue(true)]
    public bool IsActive { get; set; }

    [Ignore]  // Not stored in database
    public string ComputedProperty { get; set; }
}
```

### Testing Standards

Each provider should have tests for:
- Connection/disconnection
- CRUD operations (Insert, Update, Delete, GetById, GetAll)
- Querying with LINQ expressions (`Find()`)
- Bulk operations
- Schema creation and migration
- Edge cases (null values, large datasets, concurrent access)

Test structure:
```csharp
[TestClass]
public class MyProviderTests
{
    [TestInitialize]
    public void Setup() { }

    [TestCleanup]
    public void Cleanup() { }

    [TestMethod]
    public void TestInsert() { }

    [TestMethod]
    public void TestBulkInsert() { }
}
```

## Code Style and Conventions

### Naming Conventions
- **Classes**: PascalCase (e.g., `StorageManager`, `SqliteStorageProvider`)
- **Methods**: PascalCase (e.g., `GetById`, `EnsureTable`)
- **Properties**: PascalCase (e.g., `ConnectionString`, `IsConnected`)
- **Private fields**: camelCase with underscore (e.g., `_connection`, `_schemaManager`)
- **Parameters**: camelCase (e.g., `connectionString`, `entity`)

### Error Handling
- Use descriptive exception messages
- Don't swallow exceptions without logging
- Provider-specific exceptions should be caught and wrapped in meaningful errors
- Use `using` statements for disposable resources

### Performance Considerations
- Use connection pooling where applicable (`ConnectionPool.cs`)
- Implement `InsertBulk` efficiently (batch operations, transactions)
- Consider caching for frequently accessed data
- Use async methods for I/O-bound operations

## Key Implementation Details

### Schema Management

The `SchemaManager` uses reflection to:
1. Analyze entity classes and their attributes
2. Generate `TableSchema` with columns, indexes, constraints
3. Compare with existing database schema
4. Generate ALTER TABLE statements for migrations

### Type Mapping

`TypeMapper` maps .NET types to database-specific types:
- `int` → `INTEGER` (SQLite), `INT` (SQL Server), `NUMBER` (Oracle)
- `string` → `TEXT`, `VARCHAR`, `NVARCHAR`
- `DateTime` → `DATETIME`, `TIMESTAMP`
- `bool` → `BIT`, `BOOLEAN`, `NUMBER(1)`

Each provider may override type mappings in `GetDbType()`.

### LINQ Expression Translation

The `Find(Expression<Func<T, bool>>)` method:
1. Parses LINQ expression trees
2. Converts to provider-specific query syntax
3. SQL providers: Generate WHERE clauses
4. NoSQL providers: Use native query mechanisms
5. File/Memory providers: Execute in-memory filtering

### Connection Management

- SQL providers use ADO.NET connections (`IDbConnection`)
- NoSQL providers use native client libraries
- All providers implement `IDisposable` for proper cleanup
- Connection pooling available for high-throughput scenarios

## Working with the Codebase

### Building the Project

```bash
dotnet restore
dotnet build
```

### Running Tests

```bash
dotnet test
```

Or run specific provider tests:
```bash
dotnet test --filter FullyQualifiedName~SqliteStorageProviderTests
```

### Adding Dependencies

Update `Mechsoft.Storage.csproj`:
```xml
<PackageReference Include="PackageName" Version="x.x.x" />
```

### Common Tasks

**Add a new attribute:**
1. Add to `Attributes/StorageAttributes.cs`
2. Update `SchemaManager` to parse the attribute
3. Update `TableSchema` if needed
4. Update provider implementations to honor the attribute

**Add a new method to StorageManager:**
1. Add to `IStorageProvider` interface
2. Implement in `BaseStorageProvider` if possible (default implementation)
3. Override in specific providers if needed
4. Add tests for each provider

**Optimize a query:**
1. Profile with actual databases to identify bottlenecks
2. Consider adding indexes via attributes
3. Use bulk operations for multiple inserts
4. Implement caching if appropriate

## Provider-Specific Notes

### SQL Providers (SQLite, MS SQL, MySQL, PostgreSQL, Oracle, Firebird)
- Use parameterized queries to prevent SQL injection
- Support transactions for bulk operations
- Generate provider-specific SQL syntax

### NoSQL Providers (MongoDB, LiteDB, CosmosDB, Redis)
- Schema is flexible but still validated
- May not support all SQL-like operations
- Use native query capabilities

### File/Memory Providers
- Serialize entities to JSON
- In-memory operations for querying
- Useful for testing and prototyping

## Migration and Compatibility

### Schema Migrations
- `EnsureTable()` automatically creates or updates tables
- Compares class structure with database schema
- Generates ALTER TABLE for new/modified columns
- **Note**: Column deletion is not automatic (requires manual intervention)

### Data Migration
Use `MigrateData()` to transfer between providers:
```csharp
sqliteManager.MigrateData(postgresManager);
```

## Troubleshooting

### Common Issues

1. **Connection string errors**: Check provider-specific format
2. **Type mapping issues**: Verify `TypeMapper` supports the .NET type
3. **Schema sync failures**: Check database permissions for ALTER TABLE
4. **Performance issues**: Use `InsertBulk()` for large datasets, consider indexing
5. **LINQ expression not supported**: Some complex expressions may not translate to all providers

### Debugging Tips

- Enable SQL logging for SQL providers to see generated queries
- Use in-memory or file providers for quick testing
- Check provider-specific logs and error messages
- Verify connection strings with native tools first

## Future Enhancements

Potential areas for improvement:
- Add more async methods across all providers
- Implement query result pagination
- Add support for complex relationships (foreign keys, joins)
- Enhance caching strategies
- Add migration history tracking
- Support for database-specific features (stored procedures, views)
- Add distributed caching support

## Resources

- **Main Entry Point**: `StorageManager<T>` class
- **Provider Interface**: `IStorageProvider<T>` interface
- **Schema System**: `SchemaManager` and `TableSchema` classes
- **Attributes**: `Mechsoft.Storage.Attributes` namespace
- **Tests**: `Mechsoft.Storage.Test` project for examples

## Questions to Ask When Modifying Code

1. Does this change affect all providers or just one?
2. Do I need to update the interface or just the implementation?
3. Have I added tests for this functionality?
4. Is this change backward compatible?
5. Have I updated the schema manager if adding new attributes?
6. Does this work with both sync and async operations?

## License

MIT License - See README.md for details
