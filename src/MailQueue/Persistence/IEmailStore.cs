namespace Our.Umbraco.MailQueue.Persistence;

/// <summary>Every read and write of the package's two tables.</summary>
public interface IEmailStore
{
    /// <summary>Stores a new email. Must not be called while a database scope is open.</summary>
    Task AddAsync(StoredEmail email);

    /// <summary>Marks waiting emails whose content is no longer valid. Returns how many.</summary>
    Task<int> ExpireOverdueAsync();

    /// <summary>
    ///     Leases the first email that is due, including its attachments, or returns null when there is
    ///     none. No two callers ever get the same email, on this server or another.
    /// </summary>
    Task<StoredEmail?> ClaimNextDueAsync();

    /// <summary>When the next waiting email is due, or null when nothing is waiting.</summary>
    Task<DateTime?> GetNextDueUtcAsync();

    /// <summary>Records a delivery. Deletes the email instead when no history is kept.</summary>
    Task MarkSentAsync(StoredEmail email, bool keepHistory);

    /// <summary>Records a failed attempt, and releases the email for another one at <paramref name="nextAttemptUtc" />.</summary>
    Task MarkForRetryAsync(StoredEmail email, string error, DateTime nextAttemptUtc);

    /// <summary>Records that the email will not be tried again: failed, or expired.</summary>
    Task MarkUndeliverableAsync(StoredEmail email, StoredEmailStatus status, string? error);

    /// <summary>Deletes emails that were sent before <paramref name="sentBeforeUtc" />. Returns how many.</summary>
    Task<int> DeleteSentAsync(DateTime sentBeforeUtc);

    /// <summary>A page of emails, newest first, without bodies or attachments.</summary>
    Task<(IReadOnlyList<StoredEmail> Items, long Total)> GetPageAsync(EmailFilter filter, int skip, int take);

    /// <summary>One email with its body. Its attachments have a name and a size, but no content.</summary>
    Task<StoredEmail?> GetAsync(long id);

    /// <summary>Makes a waiting or failed email due immediately.</summary>
    Task<EmailActionResult> RetryAsync(long id);

    Task<EmailActionResult> DeleteAsync(long id);

    Task<EmailCounts> GetCountsAsync();
}

/// <summary>Which emails to list.</summary>
public enum EmailFilter
{
    All,
    Waiting,
    Sending,
    Sent,
    Failed,
    Expired,
}

public enum EmailActionResult
{
    Done,
    NotFound,

    /// <summary>The email exists, but its status does not allow the action.</summary>
    NotAllowed,
}

public sealed record EmailCounts(long Waiting, long Sending, long Sent, long Failed, long Expired);
