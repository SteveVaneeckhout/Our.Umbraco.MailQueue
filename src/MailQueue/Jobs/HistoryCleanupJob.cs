using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Our.Umbraco.MailQueue.Configuration;
using Our.Umbraco.MailQueue.Delivery;
using Our.Umbraco.MailQueue.Persistence;
using Umbraco.Cms.Infrastructure.BackgroundJobs;

namespace Our.Umbraco.MailQueue.Jobs;

/// <summary>Hourly: deletes sent emails that are older than the configured history period.</summary>
/// <remarks>
///     Also runs when no period is configured, which empties a history that was kept before the setting
///     was removed. Emails that were never delivered are not touched, whatever their age.
/// </remarks>
public sealed class HistoryCleanupJob : RecurringBackgroundJobBase
{
    private readonly ILogger<HistoryCleanupJob> _logger;
    private readonly IOptionsMonitor<MailQueueOptions> _options;
    private readonly MailQueueState _state;
    private readonly IEmailStore _store;
    private readonly TimeProvider _timeProvider;

    public HistoryCleanupJob(
        IEmailStore store,
        MailQueueState state,
        IOptionsMonitor<MailQueueOptions> options,
        TimeProvider timeProvider,
        ILogger<HistoryCleanupJob> logger)
        : base(TimeSpan.FromHours(1))
    {
        _store = store;
        _state = state;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public override async Task RunJobAsync(CancellationToken cancellationToken)
    {
        if (_state.IsReady is false)
        {
            return;
        }

        TimeSpan retention = _options.CurrentValue.SentRetention ?? TimeSpan.Zero;
        int deleted = await _store.DeleteSentAsync(_timeProvider.GetUtcNow().UtcDateTime - retention);
        if (deleted > 0)
        {
            _logger.LogInformation("Deleted {Count} sent email(s) from the Mail Queue history.", deleted);
        }
    }
}
