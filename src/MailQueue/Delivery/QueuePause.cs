using Microsoft.Extensions.Options;
using Our.Umbraco.MailQueue.Configuration;

namespace Our.Umbraco.MailQueue.Delivery;

/// <summary>Stops the whole queue for a moment while the mail server cannot be reached.</summary>
/// <remarks>
///     Every email would fail the same way, and each one can take minutes to time out. One attempt per
///     pause is enough to notice that the server is back. The pause is short, because an outage usually
///     ends long before the retry delay of the individual emails would.
/// </remarks>
public sealed class QueuePause
{
    private static readonly TimeSpan Maximum = TimeSpan.FromMinutes(5);

    private readonly Lock _lock = new();
    private readonly IOptionsMonitor<MailQueueOptions> _options;
    private readonly TimeProvider _timeProvider;
    private int _failures;
    private DateTime? _untilUtc;

    public QueuePause(IOptionsMonitor<MailQueueOptions> options, TimeProvider timeProvider)
    {
        _options = options;
        _timeProvider = timeProvider;
    }

    /// <summary>The end of the current pause, or null when the queue is running.</summary>
    public DateTime? UntilUtc
    {
        get
        {
            lock (_lock)
            {
                return _untilUtc > _timeProvider.GetUtcNow().UtcDateTime ? _untilUtc : null;
            }
        }
    }

    public void ServerUnreachable()
    {
        lock (_lock)
        {
            _failures++;
            _untilUtc = _timeProvider.GetUtcNow().UtcDateTime
                        + RetrySchedule.GetDelay(_failures, _options.CurrentValue.RetryInitialDelay, Maximum);
        }
    }

    /// <summary>The server answered, or somebody asked for an attempt right now.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _failures = 0;
            _untilUtc = null;
        }
    }
}
