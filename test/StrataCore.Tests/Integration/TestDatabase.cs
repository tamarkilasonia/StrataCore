using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using OrchardCore.Data.Migration;
using OrchardCore.Extensions;
using OrchardCore.Json;
using YesSql;
using YesSql.Indexes;
using YesSql.Provider.Sqlite;
using YesSql.Sql;

namespace StrataCore.Tests.Integration;

/// <summary>
/// A SQLite database file created with the real migrations of the StrataCore modules, and serializing
/// documents with the same JSON options as the Orchard Core host.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _fileName = Path.Combine(Path.GetTempPath(), $"stratacore-{Guid.NewGuid():n}.db");
    private readonly List<ISession> _sessions = [];

    private TestDatabase()
    {
    }

    public IStore Store { get; private set; } = null!;

    /// <summary>
    /// Creates a database, initializes its collections and runs the migrations.
    /// </summary>
    public static async Task<TestDatabase> CreateAsync(
        IEnumerable<string> collections,
        IEnumerable<IIndexProvider> indexProviders,
        IEnumerable<Func<ISchemaBuilder, Task>> migrations)
    {
        var database = new TestDatabase();
        database.Store = await StoreFactory.CreateAndInitializeAsync(
            new Configuration().UseSqLite($"Data Source={database._fileName};Cache=Shared"));

        var jsonOptions = new DocumentJsonSerializerOptions();
        new DocumentJsonSerializerOptionsConfiguration(Options.Create(new JsonDerivedTypesOptions())).Configure(jsonOptions);
        database.Store.Configuration.ContentSerializer = new YesSql.Serialization.DefaultContentJsonSerializer(Options.Create(jsonOptions));

        foreach (var collection in collections)
        {
            await database.Store.InitializeCollectionAsync(collection);
        }

        await using (var session = database.Store.CreateSession())
        {
            var schemaBuilder = new SchemaBuilder(database.Store.Configuration, await session.BeginTransactionAsync());

            foreach (var migration in migrations)
            {
                await migration(schemaBuilder);
            }

            await session.SaveChangesAsync();
        }

        database.Store.RegisterIndexes(indexProviders);

        return database;
    }

    /// <summary>
    /// Runs a migration with the schema builder of the test database.
    /// </summary>
    public static Func<ISchemaBuilder, Task> Migration<TMigration>(Func<TMigration, Task> create)
        where TMigration : DataMigration, new()
        => builder => create(new TMigration { SchemaBuilder = builder });

    /// <summary>
    /// Returns a new session: each session is a separate unit of work, as a request is.
    /// </summary>
    public ISession CreateSession()
    {
        var session = Store.CreateSession();
        _sessions.Add(session);

        return session;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var session in _sessions)
        {
            await session.DisposeAsync();
        }

        Store.Dispose();
        SqliteConnection.ClearAllPools();

        try
        {
            File.Delete(_fileName);
        }
        catch (IOException)
        {
            // The file is in the temporary folder: leaving it behind is harmless.
        }
    }
}
