using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Our.Umbraco.MailQueue.Sending;

/// <summary>Runs work that had to wait for somebody else's database scope to end.</summary>
public sealed class AfterCommit
{
    private readonly ILogger<AfterCommit> _logger;
    private readonly ConcurrentDictionary<Task, byte> _running = new();

    public AfterCommit(ILogger<AfterCommit> logger) => _logger = logger;

    /// <summary>
    ///     Starts the work without anything ambient, so it cannot end up in a scope of the caller after
    ///     all. The caller does not wait for it, and must not: a scope ends in a synchronous Dispose.
    /// </summary>
    public void Run(Func<Task> work)
    {
        Task task;
        using (ExecutionContext.IsFlowSuppressed() ? default(AsyncFlowControl?) : ExecutionContext.SuppressFlow())
        {
            task = Task.Run(async () =>
            {
                try
                {
                    await work();
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "An email could neither be stored in the Mail Queue nor sent directly.");
                }
            });
        }

        _running.TryAdd(task, 0);
        task.ContinueWith(completed => _running.TryRemove(completed, out _), TaskScheduler.Default);
    }

    /// <summary>For a site that is stopping: these emails exist only in memory.</summary>
    public Task WhenDoneAsync(CancellationToken cancellationToken) =>
        Task.WhenAll(_running.Keys).WaitAsync(cancellationToken);
}
