namespace Our.Umbraco.MailQueue.Configuration;

/// <summary>
///     Bound from the <c>MailQueue</c> section of appsettings. Every value has a working default, so the
///     package needs no configuration at all.
/// </summary>
public sealed class MailQueueOptions
{
    public const string SectionName = "MailQueue";

    /// <summary>
    ///     When false, new emails are sent directly, exactly as without this package. Emails that were
    ///     already queued are still delivered, so switching it off never loses one.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    ///     How many days an email is kept after it was sent. Not configured, zero or negative means the
    ///     email is deleted as soon as the mail server has accepted it.
    /// </summary>
    public int? SentRetentionDays { get; set; }

    /// <summary>The wait after the first failed attempt. It doubles after every further failure.</summary>
    public TimeSpan RetryInitialDelay { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>The longest wait between two attempts.</summary>
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    ///     How long after it was queued an email is still retried. Not configured means there is no
    ///     limit. Whatever the value, an address the mail server refuses for good is never retried.
    /// </summary>
    public TimeSpan? GiveUpAfter { get; set; }

    /// <summary>The effective history period, or null when sent emails are not kept.</summary>
    internal TimeSpan? SentRetention => SentRetentionDays is > 0 ? TimeSpan.FromDays(SentRetentionDays.Value) : null;
}
