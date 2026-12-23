namespace Our.Umbraco.MailQueue.ViewModels;

/// <summary>The status as an Administrator sees it: unlike the stored one, it knows about "sending".</summary>
public enum EmailState
{
    Waiting,
    Sending,
    Sent,
    Failed,
    Expired,
}

/// <summary>One line of the list. Never carries the body.</summary>
public class EmailListItemResponseModel
{
    public required long Id { get; init; }

    public required EmailState State { get; init; }

    public required string EmailType { get; init; }

    public required IEnumerable<string> To { get; init; }

    public required string Subject { get; init; }

    public required DateTime CreatedUtc { get; init; }

    /// <summary>Only for a waiting email.</summary>
    public DateTime? NextAttemptUtc { get; init; }

    public DateTime? SentUtc { get; init; }

    public required int Attempts { get; init; }

    public string? LastError { get; init; }
}

/// <summary>
///     One email in full. The body is untrusted: it can contain whatever a visitor typed into a form, so
///     a client must never put it into its own page.
/// </summary>
public class EmailResponseModel
{
    public required long Id { get; init; }

    public required EmailState State { get; init; }

    public required string EmailType { get; init; }

    /// <summary>Null when the sender comes from Umbraco's SMTP settings.</summary>
    public string? From { get; init; }

    public required IEnumerable<string> To { get; init; }

    public required IEnumerable<string> Cc { get; init; }

    public required IEnumerable<string> Bcc { get; init; }

    public required IEnumerable<string> ReplyTo { get; init; }

    public required string Subject { get; init; }

    public required string Body { get; init; }

    public required bool IsBodyHtml { get; init; }

    public required DateTime CreatedUtc { get; init; }

    public DateTime? ExpiresUtc { get; init; }

    /// <summary>Only for a waiting email.</summary>
    public DateTime? NextAttemptUtc { get; init; }

    public DateTime? LastAttemptUtc { get; init; }

    public DateTime? SentUtc { get; init; }

    public required int Attempts { get; init; }

    public string? LastError { get; init; }

    public required IEnumerable<EmailAttachmentResponseModel> Attachments { get; init; }
}

public class EmailAttachmentResponseModel
{
    public required string FileName { get; init; }

    public required long Size { get; init; }
}

public class QueueStatusResponseModel
{
    public required long Waiting { get; init; }

    public required long Sending { get; init; }

    public required long Sent { get; init; }

    public required long Failed { get; init; }

    public required long Expired { get; init; }

    /// <summary>Null when sent emails are deleted immediately.</summary>
    public int? SentRetentionDays { get; init; }

    /// <summary>False when the tables could not be created, or <c>MailQueue:Enabled</c> is off.</summary>
    public required bool IsQueueing { get; init; }

    /// <summary>False when Umbraco has nowhere to send emails to.</summary>
    public required bool IsEmailConfigured { get; init; }

    /// <summary>True when something else has replaced the queue as Umbraco's email sender.</summary>
    public required bool IsBypassed { get; init; }

    /// <summary>Set while this server waits before contacting an unreachable mail server again.</summary>
    public DateTime? PausedUntilUtc { get; init; }
}
