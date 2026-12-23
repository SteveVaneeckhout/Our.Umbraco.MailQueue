using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Our.Umbraco.MailQueue.Delivery;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;

namespace Our.Umbraco.MailQueue.Persistence;

/// <summary>Creates or updates the package's tables once Umbraco is up, and then opens the queue.</summary>
/// <remarks>
///     <para>
///         Not a <c>PackageMigrationPlan</c>: those are built on NPoco, which Umbraco is removing.
///     </para>
///     <para>
///         Umbraco publishes the notification again after an installation or a background upgrade, so a
///         start at any other runtime level simply waits for that one. Until the tables are there,
///         <see cref="MailQueueState.IsReady" /> is false and emails are sent directly.
///     </para>
/// </remarks>
public sealed class MailQueueSchemaMigrator : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    /// <summary>
    ///     A process killed halfway through a SQLite migration leaves EF Core's migration lock behind, and
    ///     EF Core waits for that lock forever. The site has to start regardless.
    /// </summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    private readonly IDbContextFactory<MailQueueDbContext> _contextFactory;
    private readonly ILogger<MailQueueSchemaMigrator> _logger;
    private readonly IRuntimeState _runtimeState;
    private readonly WorkSignal _signal;
    private readonly MailQueueState _state;

    public MailQueueSchemaMigrator(
        IDbContextFactory<MailQueueDbContext> contextFactory,
        IRuntimeState runtimeState,
        MailQueueState state,
        WorkSignal signal,
        ILogger<MailQueueSchemaMigrator> logger)
    {
        _contextFactory = contextFactory;
        _runtimeState = runtimeState;
        _state = state;
        _signal = signal;
        _logger = logger;
    }

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken)
    {
        if (_runtimeState.Level != RuntimeLevel.Run || _state.IsReady)
        {
            return;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);

            await using MailQueueDbContext? context = await CreateMigrationContextAsync(timeout.Token);
            if (context is null)
            {
                _logger.LogWarning(
                    "Mail Queue supports SQL Server and SQLite only. Emails are sent directly, without a queue.");
                return;
            }

            // Asked first because MigrateAsync takes a database-wide lock even when there is nothing to do.
            if ((await context.Database.GetPendingMigrationsAsync(timeout.Token)).Any())
            {
                await context.Database.MigrateAsync(timeout.Token);
                _logger.LogInformation("The Mail Queue tables were created or updated.");
            }

            _state.MarkReady();
            _signal.Set();
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "The Mail Queue tables could not be created or updated. Emails are sent directly, without a queue, until the site restarts.");
        }
    }

    /// <summary>The context that owns the migrations for the database Umbraco itself is using.</summary>
    private async Task<MailQueueDbContext?> CreateMigrationContextAsync(CancellationToken cancellationToken)
    {
        await using MailQueueDbContext context = await _contextFactory.CreateDbContextAsync(cancellationToken);
        string connectionString = context.Database.GetConnectionString() ?? string.Empty;

        if (context.Database.IsSqlite())
        {
            return new SqliteMailQueueDbContext(SqliteMailQueueDbContext.CreateOptions(connectionString));
        }

        return context.Database.IsSqlServer()
            ? new SqlServerMailQueueDbContext(SqlServerMailQueueDbContext.CreateOptions(connectionString))
            : null;
    }
}
