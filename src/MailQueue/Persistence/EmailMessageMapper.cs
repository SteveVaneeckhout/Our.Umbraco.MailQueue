using System.Text.Json;
using Umbraco.Cms.Core.Models.Email;

namespace Our.Umbraco.MailQueue.Persistence;

/// <summary>Turns an <see cref="EmailMessage" /> into a row and back, without losing anything.</summary>
internal static class EmailMessageMapper
{
    public static async Task<StoredEmail> ToStoredEmailAsync(
        EmailMessage message,
        string emailType,
        bool enableNotification,
        TimeSpan? expires,
        DateTime nowUtc)
    {
        var email = new StoredEmail
        {
            Status = StoredEmailStatus.Waiting,
            EmailType = emailType,
            FromAddress = message.From,
            ToAddresses = JsonSerializer.Serialize(message.To),
            CcAddresses = Serialize(message.Cc),
            BccAddresses = Serialize(message.Bcc),
            ReplyToAddresses = Serialize(message.ReplyTo),
            Subject = message.Subject ?? string.Empty,
            Body = message.Body ?? string.Empty,
            IsBodyHtml = message.IsBodyHtml,
            EnableNotification = enableNotification,
            CreatedUtc = nowUtc,
            NextAttemptUtc = nowUtc,
            // Zero or less is not a moment to wait for: such an email is sent without an expiry, not dropped.
            ExpiresUtc = expires > TimeSpan.Zero ? nowUtc + expires.Value : null,
        };

        foreach (EmailMessageAttachment attachment in message.Attachments ?? [])
        {
            // Copied now: the caller is free to dispose its streams as soon as SendAsync returns.
            using var buffer = new MemoryStream();
            await attachment.Stream.CopyToAsync(buffer);

            email.Attachments.Add(new StoredEmailAttachment
            {
                FileName = attachment.FileName,
                Content = buffer.ToArray(),
                Size = buffer.Length,
            });
        }

        return email;
    }

    public static EmailMessage ToMessage(StoredEmail email) =>
        new(
            email.FromAddress,
            Deserialize(email.ToAddresses) ?? [],
            Deserialize(email.CcAddresses),
            Deserialize(email.BccAddresses),
            Deserialize(email.ReplyToAddresses),
            email.Subject,
            email.Body,
            email.IsBodyHtml,
            email.Attachments.Count == 0
                ? null
                : email.Attachments
                    .OrderBy(attachment => attachment.Id)
                    .Select(attachment => new EmailMessageAttachment(new MemoryStream(attachment.Content), attachment.FileName)));

    public static string[]? Deserialize(string? addresses) =>
        addresses is null ? null : JsonSerializer.Deserialize<string[]>(addresses);

    private static string? Serialize(string[]? addresses) =>
        addresses is null ? null : JsonSerializer.Serialize(addresses);
}
