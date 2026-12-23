namespace Our.Umbraco.MailQueue.Persistence;

/// <summary>One row of <c>mailQueueEmailHistory</c>: an email, and everything known about its delivery.</summary>
/// <remarks>
///     Every date is a UTC <see cref="DateTime" />, not a <see cref="DateTimeOffset" />: EF Core cannot
///     sort or compare the latter on SQLite.
/// </remarks>
public sealed class StoredEmail
{
    public long Id { get; set; }

    public StoredEmailStatus Status { get; set; }

    /// <summary>Umbraco's own label for the kind of email, such as <c>PasswordReset</c>.</summary>
    public string EmailType { get; set; } = string.Empty;

    public string? FromAddress { get; set; }

    /// <summary>JSON array, like the three below. An address can contain any separator one might pick.</summary>
    public string ToAddresses { get; set; } = "[]";

    public string? CcAddresses { get; set; }

    public string? BccAddresses { get; set; }

    public string? ReplyToAddresses { get; set; }

    public string Subject { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public bool IsBodyHtml { get; set; }

    /// <summary>The caller's flag: whether <c>SendEmailNotification</c> is published for this email.</summary>
    public bool EnableNotification { get; set; }

    public DateTime CreatedUtc { get; set; }

    /// <summary>After this moment the email is pointless, for example because the link in it is dead.</summary>
    public DateTime? ExpiresUtc { get; set; }

    public DateTime NextAttemptUtc { get; set; }

    public int Attempts { get; set; }

    public DateTime? LastAttemptUtc { get; set; }

    public string? LastError { get; set; }

    public DateTime? SentUtc { get; set; }

    /// <summary>Set while a server is sending this email. Nobody else touches the row until it passes.</summary>
    public DateTime? LeasedUntilUtc { get; set; }

    /// <summary>Identifies the attempt holding the lease, so an attempt that lost it cannot write a result.</summary>
    public Guid? LeaseId { get; set; }

    public List<StoredEmailAttachment> Attachments { get; set; } = [];
}

/// <summary>One row of <c>mailQueueEmailAttachment</c>.</summary>
public sealed class StoredEmailAttachment
{
    public long Id { get; set; }

    public long EmailId { get; set; }

    public string FileName { get; set; } = string.Empty;

    /// <summary>Stored separately, so listing attachments never has to load their content.</summary>
    public long Size { get; set; }

    public byte[] Content { get; set; } = [];
}
