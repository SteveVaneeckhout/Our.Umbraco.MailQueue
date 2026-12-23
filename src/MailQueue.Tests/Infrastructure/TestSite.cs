using Microsoft.Extensions.DependencyInjection;
using Our.Umbraco.MailQueue.Delivery;
using Our.Umbraco.MailQueue.Testing;

namespace Our.Umbraco.MailQueue.Tests.Infrastructure;

/// <summary>One site for the whole run: installing Umbraco takes far longer than any test.</summary>
[TestClass]
public static class TestSite
{
    public const string Password = "Test-password-1234";

    private static readonly SemaphoreSlim StartLock = new(1, 1);
    private static readonly string Directory = Path.Combine(Path.GetTempPath(), $"MailQueueTests_{Guid.NewGuid():N}");
    private static readonly FakeSmtpServer Smtp = new();
    private static TestDatabase? _database;
    private static UmbracoSite? _site;

    /// <summary>The running site, with a mail server that accepts everything and an empty queue.</summary>
    public static async Task<UmbracoSite> GetCleanAsync()
    {
        await StartLock.WaitAsync();
        try
        {
            _site ??= await StartAsync();
        }
        finally
        {
            StartLock.Release();
        }

        Smtp.Reset();
        Smtp.Start();
        _site.Configure("Enabled", "true");
        _site.Configure("SentRetentionDays", null);
        _site.Configure("GiveUpAfter", null);
        _site.Services.GetRequiredService<QueuePause>().Clear();
        await UmbracoSite.WaitAsync(DeleteAllAsync, "an empty queue");
        Smtp.Reset();
        return _site;
    }

    /// <summary>Stops the site and starts it again on the same database.</summary>
    public static async Task<UmbracoSite> RestartAsync(Action whileStopped)
    {
        await _site!.DisposeAsync();
        whileStopped();
        return _site = await StartAsync();
    }

    [AssemblyCleanup]
    public static async Task CleanupAsync()
    {
        if (_site is not null)
        {
            await _site.DisposeAsync();
        }

        Smtp.Dispose();
        _database?.Dispose();

        try
        {
            await Serilog.Log.CloseAndFlushAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            System.IO.Directory.Delete(Directory, recursive: true);
        }
        catch (IOException)
        {
            // A log file that is still open. It is in the temp directory, so it goes away eventually.
        }
    }

    private static Task<UmbracoSite> StartAsync()
    {
        System.IO.Directory.CreateDirectory(Directory);
        _database ??= new TestDatabase(Directory);
        return new UmbracoSite(Directory, _database, Smtp).StartAsync();
    }

    private static async Task<bool> DeleteAllAsync()
    {
        foreach (var email in (await _site!.Store.GetPageAsync(Persistence.EmailFilter.All, 0, 500)).Items)
        {
            await _site.Store.DeleteAsync(email.Id);
        }

        return (await _site.Store.GetPageAsync(Persistence.EmailFilter.All, 0, 1)).Total == 0;
    }
}
