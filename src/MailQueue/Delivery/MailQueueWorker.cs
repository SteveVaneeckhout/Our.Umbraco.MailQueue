using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Our.Umbraco.MailQueue.Persistence;
using Our.Umbraco.MailQueue.Sending;

namespace Our.Umbraco.MailQueue.Delivery;

/// <summary>Runs <see cref="EmailDeliveryService" /> whenever there is, or may be, something to send.</summary>
/// <remarks>
///     Runs on every server of a load-balanced site. The lease on each email is what prevents sending it
///     twice, so any server can deliver what any other one stored.
/// </remarks>
public sealed class MailQueueWorker : BackgroundService
{
    /// <summary>Finds what no signal announces: emails that another server stored, or stopped working on.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan MinimumWait = TimeSpan.FromMilliseconds(100);

    private readonly AfterCommit _afterCommit;
    private readonly EmailDeliveryService _delivery;
    private readonly ILogger<MailQueueWorker> _logger;
    private readonly QueuePause _pause;
    private readonly WorkSignal _signal;
    private readonly MailQueueState _state;
    private readonly IEmailStore _store;
    private readonly TimeProvider _timeProvider;

    public MailQueueWorker(
        EmailDeliveryService delivery,
        IEmailStore store,
        QueuePause pause,
        MailQueueState state,
        WorkSignal signal,
        AfterCommit afterCommit,
        TimeProvider timeProvider,
        ILogger<MailQueueWorker> logger)
    {
        _delivery = delivery;
        _store = store;
        _pause = pause;
        _state = state;
        _signal = signal;
        _afterCommit = afterCommit;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await _afterCommit.WhenDoneAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (stoppingToken.IsCancellationRequested is false)
        {
            TimeSpan wait = PollInterval;

            if (_state.IsReady)
            {
                try
                {
                    await _delivery.DeliverDueAsync(stoppingToken);
                    wait = await GetWaitAsync();
                }
                catch (Exception exception)
                {
                    // Most likely the database. The emails are safe in there; look again at the next poll.
                    _logger.LogError(exception, "The Mail Queue could not process its emails. Trying again shortly.");
                }
            }

            try
            {
                await _signal.WaitAsync(wait, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task<TimeSpan> GetWaitAsync()
    {
        DateTime? next = await _store.GetNextDueUtcAsync();
        if (next is null)
        {
            return PollInterval;
        }

        if (_pause.UntilUtc is { } pausedUntil && pausedUntil > next)
        {
            next = pausedUntil;
        }

        TimeSpan wait = next.Value - _timeProvider.GetUtcNow().UtcDateTime;
        return wait < MinimumWait ? MinimumWait : wait > PollInterval ? PollInterval : wait;
    }
}
