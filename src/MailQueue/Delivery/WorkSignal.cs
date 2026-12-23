namespace Our.Umbraco.MailQueue.Delivery;

/// <summary>Wakes the worker, so an email leaves right away instead of at the next poll.</summary>
public sealed class WorkSignal
{
    /// <summary>Capped at one: ten new emails are still a single reason to look.</summary>
    private readonly SemaphoreSlim _semaphore = new(0, 1);

    public void Set()
    {
        try
        {
            _semaphore.Release();
        }
        catch (SemaphoreFullException)
        {
            // Already signalled.
        }
    }

    /// <summary>Returns when signalled or after <paramref name="timeout" />, whichever comes first.</summary>
    public Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) =>
        _semaphore.WaitAsync(timeout, cancellationToken);
}
