using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.Email;
using Umbraco.Cms.Infrastructure.Mail;

namespace Our.Umbraco.MailQueue.Sending;

/// <summary>The <see cref="IEmailSender" /> that was registered before this package wrapped it.</summary>
/// <remarks>
///     Usually Umbraco's own, but it may be a site's or another package's, with any lifetime. That is why
///     it is resolved from a fresh service scope for every call.
/// </remarks>
public sealed class OriginalEmailSender
{
    /// <summary>The key the original registration is moved to.</summary>
    internal const string ServiceKey = "Our.Umbraco.MailQueue.OriginalEmailSender";

    private readonly IOptionsMonitor<GlobalSettings> _globalSettings;
    private readonly IServiceScopeFactory _scopeFactory;

    public OriginalEmailSender(IServiceScopeFactory scopeFactory, IOptionsMonitor<GlobalSettings> globalSettings)
    {
        _scopeFactory = scopeFactory;
        _globalSettings = globalSettings;
    }

    public async Task SendAsync(EmailMessage message, string emailType, bool enableNotification, TimeSpan? expires)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        await Resolve(scope).SendAsync(message, emailType, enableNotification, expires);
    }

    public bool IsEmailConfigured()
    {
        using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        return Resolve(scope).CanSendRequiredEmail();
    }

    /// <summary>Whether sending an email with this flag would do anything at all.</summary>
    /// <remarks>
    ///     Umbraco's sender returns normally when it has nowhere to send to, and the queue would then
    ///     report an email as sent that went nowhere. <see cref="IEmailSender.CanSendRequiredEmail" /> alone
    ///     does not tell: it is also true when only a <c>SendEmailNotification</c> handler exists, which
    ///     never sees an email that was sent without <paramref name="enableNotification" />.
    /// </remarks>
    public bool CanDeliver(bool enableNotification)
    {
        using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        IEmailSender sender = Resolve(scope);

        if (sender is EmailSender && enableNotification is false)
        {
            GlobalSettings settings = _globalSettings.CurrentValue;
            return settings.IsSmtpServerConfigured || settings.IsPickupDirectoryLocationConfigured;
        }

        return sender.CanSendRequiredEmail();
    }

    private static IEmailSender Resolve(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredKeyedService<IEmailSender>(ServiceKey);
}
