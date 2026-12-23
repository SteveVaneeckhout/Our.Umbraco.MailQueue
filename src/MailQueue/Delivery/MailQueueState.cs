namespace Our.Umbraco.MailQueue.Delivery;

/// <summary>Whether the package's tables exist. Nothing touches the database before they do.</summary>
public sealed class MailQueueState
{
    private volatile bool _isReady;

    public bool IsReady => _isReady;

    public void MarkReady() => _isReady = true;
}
