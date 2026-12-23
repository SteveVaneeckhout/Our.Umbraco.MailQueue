namespace Our.Umbraco.MailQueue.Persistence;

/// <summary>Where a stored email is in its life. The numbers are in the database: never renumber them.</summary>
public enum StoredEmailStatus
{
    /// <summary>Not delivered yet. While an attempt is running, the row also carries a lease.</summary>
    Waiting = 0,

    /// <summary>Accepted by the mail server. Only kept when a history period is configured.</summary>
    Sent = 1,

    /// <summary>Refused for good, for example because the address does not exist.</summary>
    Failed = 2,

    /// <summary>Not delivered before the moment its content stopped being valid.</summary>
    Expired = 3,
}
