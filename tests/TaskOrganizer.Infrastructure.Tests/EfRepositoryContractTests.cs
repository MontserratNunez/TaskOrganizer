using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskOrganizer.Application;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Infrastructure.Persistence;
using TaskOrganizer.TestSupport;

namespace TaskOrganizer.Infrastructure.Tests;

/// <summary>SQLite en memoria con las migraciones reales (incluida FTS5) y el registro de dependencias real.</summary>
internal sealed class SqliteDatabase : IDisposable
{
    private readonly SqliteConnection _keepAlive;
    private readonly ServiceProvider _provider;

    public SqliteDatabase()
    {
        var connectionString = $"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        _keepAlive = new SqliteConnection(connectionString);
        _keepAlive.Open();

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:TaskOrganizer"] = connectionString })
            .Build();

        _provider = new ServiceCollection()
            .AddApplication()
            .AddInfrastructure(configuration)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        _provider.MigrateDatabaseAsync().GetAwaiter().GetResult();
    }

    public IServiceScope CreateServiceScope() => _provider.CreateScope();

    public void Dispose()
    {
        _provider.Dispose();
        _keepAlive.Dispose();
    }
}

internal sealed class EfScope(IServiceScope scope) : IRepositoryScope
{
    public INoteReader NoteReader => Get<INoteReader>();

    public INoteWriter NoteWriter => Get<INoteWriter>();

    public ICalendarEventReader EventReader => Get<ICalendarEventReader>();

    public ICalendarEventWriter EventWriter => Get<ICalendarEventWriter>();

    public IUnitOfWork UnitOfWork => Get<IUnitOfWork>();

    public void Dispose() => scope.Dispose();

    private T Get<T>()
        where T : notnull => scope.ServiceProvider.GetRequiredService<T>();
}

public sealed class EfNoteRepositoryContractTests : NoteRepositoryContract, IDisposable
{
    private readonly SqliteDatabase _database = new();

    public void Dispose() => _database.Dispose();

    protected override IRepositoryScope CreateScope() => new EfScope(_database.CreateServiceScope());
}

public sealed class EfCalendarRepositoryContractTests : CalendarRepositoryContract, IDisposable
{
    private readonly SqliteDatabase _database = new();

    public void Dispose() => _database.Dispose();

    protected override IRepositoryScope CreateScope() => new EfScope(_database.CreateServiceScope());
}

public sealed class SchemaTests : IDisposable
{
    private readonly SqliteDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Model_HasNoPendingChanges_AndExpectedIndexesExist()
    {
        using var scope = _database.CreateServiceScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.Database.HasPendingModelChanges().Should().BeFalse();
        var objects = await db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master").ToListAsync();
        objects.Should().Contain(
        [
            "IX_Notes_Status_Priority_SortPosition",
            "IX_Notes_Status_CompletedAt",
            "IX_CalendarEvents_Start",
            "IX_CalendarEvents_Recurrence",
            "IX_OccurrenceOverrides_Start",
            "NotesFts",
            "Notes_fts_insert",
            "Notes_fts_update",
            "Notes_fts_delete",
        ]);
    }
}
