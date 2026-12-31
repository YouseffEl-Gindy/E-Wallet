using System.Data.Common;
using System.Diagnostics;
using EWallet.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace EWallet.Integration.Tests;

/// <summary>TDR-012: several modules save together in one database transaction. Two small test modules stand in for real ones.</summary>
public sealed class UnitOfWorkTests(UnitOfWorkTests.Tables tables) : IClassFixture<UnitOfWorkTests.Tables>, IAsyncLifetime
{
    private const string SavedRows = "SELECT Name FROM dbo.FirstRows UNION ALL SELECT Name FROM dbo.SecondRows ORDER BY 1";

    private readonly LostCommit _lostCommit = new();
    private readonly TestDatabase _database = tables.Database;
    private ServiceProvider _services = null!;
    private AsyncServiceScope _scope;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private UnitOfWork Unit => _scope.ServiceProvider.GetRequiredService<UnitOfWork>();

    private FirstContext First => _scope.ServiceProvider.GetRequiredService<FirstContext>();

    private SecondContext Second => _scope.ServiceProvider.GetRequiredService<SecondContext>();

    public async ValueTask InitializeAsync()
    {
        await _database.QueryAsync("TRUNCATE TABLE dbo.FirstRows; TRUNCATE TABLE dbo.SecondRows;");
        _services = new ServiceCollection()
            .AddModuleDatabase<FirstContext>(_database.ConnectionString, "first")
            .AddModuleDatabase<SecondContext>(_database.ConnectionString, "second")
            .ConfigureDbContext<FirstContext>(options => options.AddInterceptors(_lostCommit))
            .BuildServiceProvider();
        _scope = _services.CreateAsyncScope();
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _services.DisposeAsync();
    }

    [Fact(DisplayName = "T002-AC-06: two DbContexts save together")]
    public async Task Saves_both()
    {
        await Unit.ExecuteAsync(() => SaveAsync("a", "b"), Cancellation);

        Assert.Equal(["a", "b"], await _database.QueryAsync(SavedRows));
    }

    [Fact(DisplayName = "T002-AC-06: when the second DbContext fails, nothing from the first is saved")]
    public async Task Failure_in_the_second_saves_nothing_from_the_first()
    {
        await Unit.ExecuteAsync(() => SaveAsync("a", "b"), Cancellation);

        // "b" is already there, and the second table refuses a repeated name.
        await Assert.ThrowsAsync<DbUpdateException>(() => Unit.ExecuteAsync(() => SaveAsync("c", "b"), Cancellation));

        Assert.Equal(["a", "b"], await _database.QueryAsync(SavedRows));
    }

    [Fact(DisplayName = "TDR-012: after a failed unit of work, the same scope works again and brings nothing back")]
    public async Task Scope_works_after_a_failure()
    {
        await Assert.ThrowsAsync<NotSupportedException>(() => Unit.ExecuteAsync(() =>
        {
            First.Rows.Add(new() { Name = "left over" });
            throw new NotSupportedException();
        }, Cancellation));

        await Unit.ExecuteAsync(() => SaveAsync("a", "b"), Cancellation);
        Second.Rows.Add(new() { Name = "c" });
        await Second.SaveChangesAsync(Cancellation);

        Assert.Equal(["a", "b", "c"], await _database.QueryAsync(SavedRows));
    }

    [Fact(DisplayName = "TDR-009 §8: after a short database problem the whole unit runs again, and everything is saved once")]
    public async Task Retries_the_whole_unit()
    {
        var attempts = 0;

        await Unit.ExecuteAsync(async () =>
        {
            await SaveAsync("a", "b");
            if (++attempts == 1)
            {
                throw new TimeoutException("A short database problem.");
            }
        }, Cancellation);

        Assert.Equal(2, attempts);
        Assert.Equal(["a", "b"], await _database.QueryAsync(SavedRows));
    }

    [Fact(DisplayName = "TDR-009 §8: when the connection is lost in the middle, the whole unit runs again, and everything is saved once")]
    public async Task Retries_after_a_lost_connection()
    {
        var attempts = 0;

        await Unit.ExecuteAsync(async () =>
        {
            attempts++;
            First.Rows.Add(new() { Name = "a" });
            await First.SaveChangesAsync(Cancellation);
            if (attempts == 1)
            {
                await LoseConnectionAsync();
            }

            Second.Rows.Add(new() { Name = "b" });
            await Second.SaveChangesAsync(Cancellation);
        }, Cancellation);

        Assert.Equal(2, attempts);
        Assert.Equal(["a", "b"], await _database.QueryAsync(SavedRows));
    }

    [Fact(DisplayName = "TDR-012: the work sees the rows as they are now, not as this scope loaded them earlier")]
    public async Task Work_reads_current_rows()
    {
        await Unit.ExecuteAsync(() => SaveAsync("old", "b"), Cancellation);
        await First.Rows.SingleAsync(Cancellation);
        await _database.QueryAsync("UPDATE dbo.FirstRows SET Name = 'new'");
        var seen = "";

        await Unit.ExecuteAsync(async () => seen = (await First.Rows.SingleAsync(Cancellation)).Name, Cancellation);

        Assert.Equal("new", seen);
    }

    [Fact(DisplayName = "TDR-012: a unit of work doesn't start with unsaved changes, because running again would lose them")]
    public async Task Refuses_to_start_with_unsaved_changes()
    {
        Second.Rows.Add(new() { Name = "added too early" });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Unit.ExecuteAsync(() => SaveAsync("a", "b"), Cancellation));

        Assert.Contains("unsaved changes", error.Message);
        Assert.Empty(await _database.QueryAsync(SavedRows));
    }

    [Fact(DisplayName = "TDR-009 §8: when the answer to the commit is lost, the unit isn't run again, so money can't move twice")]
    public async Task Does_not_retry_a_lost_commit()
    {
        _lostCommit.Enabled = true;

        await Assert.ThrowsAsync<CommitResultUnknownException>(() => Unit.ExecuteAsync(() => SaveAsync("a", "b"), Cancellation));

        Assert.Equal(["a", "b"], await _database.QueryAsync(SavedRows));
    }

    [Fact(DisplayName = "TDR-012: a unit of work inside another one is refused")]
    public async Task Refuses_a_unit_inside_a_unit()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Unit.ExecuteAsync(() => Unit.ExecuteAsync(() => SaveAsync("a", "b"), Cancellation), Cancellation));

        Assert.Empty(await _database.QueryAsync(SavedRows));
    }

    [Fact(DisplayName = "TDR-012: a module with a different connection string is refused, and the error doesn't show the string")]
    public void Refuses_a_second_connection_string()
    {
        var services = new ServiceCollection().AddModuleDatabase<FirstContext>("Server=one", "first");

        var error = Assert.Throws<InvalidOperationException>(() => services.AddModuleDatabase<SecondContext>("Server=two", "second"));

        Assert.DoesNotContain("Server=", error.Message);
    }

    /// <summary>
    /// Ends this scope's session on the server, and waits until its connection is really gone. It looks for the
    /// connection's own ID, because SQL Server gives the number of an ended session to the next one.
    /// </summary>
    private async Task LoseConnectionAsync()
    {
        var session = (await First.Database.SqlQueryRaw<int>("SELECT CAST(@@SPID AS int) AS Value").ToListAsync(Cancellation))[0];
        var connection = (await First.Database.SqlQueryRaw<Guid>(
            "SELECT connection_id AS Value FROM sys.dm_exec_connections WHERE session_id = @@SPID").ToListAsync(Cancellation))[0];
        await TestDatabase.QueryServerAsync($"KILL {session}");

        var time = Stopwatch.StartNew();
        while ((await TestDatabase.QueryServerAsync(
            $"SELECT connection_id FROM sys.dm_exec_connections WHERE connection_id = '{connection}'")).Count > 0)
        {
            Assert.True(time.Elapsed < TimeSpan.FromSeconds(10), "SQL Server didn't end the connection within 10 seconds.");
            await Task.Delay(20, Cancellation);
        }
    }

    private async Task SaveAsync(string first, string second)
    {
        First.Rows.Add(new() { Name = first });
        await First.SaveChangesAsync(Cancellation);
        Second.Rows.Add(new() { Name = second });
        await Second.SaveChangesAsync(Cancellation);
    }

    /// <summary>One database for all these tests. Each test starts with empty tables.</summary>
    public sealed class Tables : IAsyncLifetime
    {
        private TestDatabase? _created;

        public TestDatabase Database => _created ?? throw new InvalidOperationException("The database isn't created.");

        public async ValueTask InitializeAsync()
        {
            _created = await TestDatabase.CreateAsync();
            await Database.QueryAsync("""
                CREATE TABLE dbo.FirstRows (Id int IDENTITY PRIMARY KEY, Name nvarchar(50) NOT NULL);
                CREATE TABLE dbo.SecondRows (Id int IDENTITY PRIMARY KEY, Name nvarchar(50) NOT NULL UNIQUE);
                """);
        }

        // xUnit also calls this when the creation failed.
        public ValueTask DisposeAsync() => _created?.DisposeAsync() ?? ValueTask.CompletedTask;
    }

    private sealed class Row
    {
        public int Id { get; init; }

        public required string Name { get; init; }
    }

    private sealed class FirstContext(DbContextOptions<FirstContext> options) : DbContext(options)
    {
        public DbSet<Row> Rows => Set<Row>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Row>().ToTable("FirstRows");
    }

    private sealed class SecondContext(DbContextOptions<SecondContext> options) : DbContext(options)
    {
        public DbSet<Row> Rows => Set<Row>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<Row>().ToTable("SecondRows");
    }

    /// <summary>The commit reaches the database, but the connection drops before the answer comes back.</summary>
    private sealed class LostCommit : DbTransactionInterceptor
    {
        public bool Enabled { get; set; }

        public override Task TransactionCommittedAsync(
            DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken = default) =>
            Enabled ? throw new TimeoutException("The answer to the commit was lost.") : Task.CompletedTask;
    }
}
