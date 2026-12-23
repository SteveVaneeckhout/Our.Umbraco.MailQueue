using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Our.Umbraco.MailQueue.Persistence;
using Umbraco.Cms.Core.Configuration.Models;

namespace Our.Umbraco.MailQueue.Delivery;

public enum DeliveryFailure
{
    /// <summary>Trying again cannot help: the mail server refused this email for good.</summary>
    Permanent,

    /// <summary>This email could not be delivered now. Others may be fine.</summary>
    Temporary,

    /// <summary>The mail server itself is the problem, so every other email would fail too.</summary>
    ServerUnavailable,
}

/// <summary>Decides whether an email that could not be sent is worth another attempt.</summary>
/// <remarks>
///     The default is always to try again. Only an answer that is about this very email, and that the
///     server itself calls permanent (a 5xx reply, RFC 5321 section 4.2.1), ends it.
/// </remarks>
public sealed class DeliveryFailureClassifier
{
    private readonly IOptionsMonitor<GlobalSettings> _globalSettings;

    public DeliveryFailureClassifier(IOptionsMonitor<GlobalSettings> globalSettings) => _globalSettings = globalSettings;

    /// <summary>
    ///     Finds an address that can never work, before connecting. Returns null when there is none.
    /// </summary>
    /// <remarks>
    ///     Umbraco makes the same checks while sending, but reports them as an
    ///     <see cref="InvalidOperationException" />, which could just as well be anything else.
    /// </remarks>
    public static string? FindInvalidAddress(StoredEmail email)
    {
        string?[] recipients = EmailMessageMapper.Deserialize(email.ToAddresses) ?? [];
        if (recipients.Any(IsValid) is false)
        {
            return "None of the recipients is a valid email address.";
        }

        return string.IsNullOrEmpty(email.FromAddress) || IsValid(email.FromAddress)
            ? null
            : "The sender is not a valid email address.";
    }

    public DeliveryFailure Classify(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case SmtpCommandException smtp:
                    return Classify(smtp);

                case ProtocolException:
                case AuthenticationException:
                case SslHandshakeException:
                case ServiceNotConnectedException:
                case ServiceNotAuthenticatedException:
                case SocketException:
                case IOException:
                case TimeoutException:
                    return DeliveryFailure.ServerUnavailable;
            }
        }

        return DeliveryFailure.Temporary;
    }

    private DeliveryFailure Classify(SmtpCommandException exception)
    {
        bool isPermanent = (int)exception.StatusCode is >= 500 and < 600;

        return exception.ErrorCode switch
        {
            SmtpErrorCode.RecipientNotAccepted or SmtpErrorCode.MessageNotAccepted =>
                isPermanent ? DeliveryFailure.Permanent : DeliveryFailure.Temporary,

            // The site's own From address being refused is a setting to correct, or an account to
            // unblock. Every email has the same problem, and all of them are fine once it is solved.
            SmtpErrorCode.SenderNotAccepted when IsSitesOwnSender(exception.Mailbox) =>
                DeliveryFailure.ServerUnavailable,
            SmtpErrorCode.SenderNotAccepted =>
                isPermanent ? DeliveryFailure.Permanent : DeliveryFailure.Temporary,

            // Not about an address or a message: the server refuses the connection or the greeting.
            _ => DeliveryFailure.ServerUnavailable,
        };
    }

    private bool IsSitesOwnSender(MailboxAddress? sender) =>
        sender is null
        || (MailboxAddress.TryParse(_globalSettings.CurrentValue.Smtp?.From, out MailboxAddress? configured)
            && string.Equals(configured.Address, sender.Address, StringComparison.OrdinalIgnoreCase));

    private static bool IsValid(string? address) => InternetAddress.TryParse(address, out _);
}
