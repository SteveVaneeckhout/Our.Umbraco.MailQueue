using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Our.Umbraco.MailQueue.Configuration;
using Our.Umbraco.MailQueue.Delivery;
using Our.Umbraco.MailQueue.Persistence;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.Email;
using Umbraco.Cms.Core.Scoping;

namespace Our.Umbraco.MailQueue.Sending;

/// <summary>Replaces Umbraco's email sender: stores the email and lets <see cref="MailQueueWorker" /> deliver it.</summary>
/// <remarks>
///     <para>
///         Whenever the email cannot be stored, it is sent directly instead. Having this package installed
///         must never be a reason for an email not to go out.
///     </para>
///     <para>
///         <b>The email is never stored inside the caller's database scope.</b> Umbraco sends a password
///         reset inside a scope that has read but not written, and on SQLite such a scope often cannot
///         write anymore, see <see cref="EmailStore" />. On SQL Server, a failure would undo the caller's
///         own work. So the email waits in memory until that scope is committed.
///     </para>
/// </remarks>
public sealed class QueuedEmailSender : IEmailSender
{
    private readonly AfterCommit _afterCommit;
    private readonly ILogger<QueuedEmailSender> _logger;
    private readonly IOptionsMonitor<MailQueueOptions> _options;
    private readonly OriginalEmailSender _original;
    private readonly ICoreScopeProvider _scopeProvider;
    private readonly WorkSignal _signal;
    private readonly MailQueueState _state;
    private readonly IEmailStore _store;
    private readonly TimeProvider _timeProvider;

    public QueuedEmailSender(
        OriginalEmailSender original,
        IEmailStore store,
        MailQueueState state,
        WorkSignal signal,
        AfterCommit afterCommit,
        ICoreScopeProvider scopeProvider,
        IOptionsMonitor<MailQueueOptions> options,
        TimeProvider timeProvider,
        ILogger<QueuedEmailSender> logger)
    {
        _original = original;
        _store = store;
        _state = state;
        _signal = signal;
        _afterCommit = afterCommit;
        _scopeProvider = scopeProvider;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    /// <remarks>Returns before the email is sent. An SMTP error therefore never reaches the caller.</remarks>
    public async Task SendAsync(
        EmailMessage message,
        string emailType,
        bool enableNotification = false,
        TimeSpan? expires = null)
    {
        // Without a transport Umbraco drops the email. Storing it would send it months later, on the day
        // somebody configures SMTP.
        if (_options.CurrentValue.Enabled is false
            || _state.IsReady is false
            || _original.CanDeliver(enableNotification) is false)
        {
            await _original.SendAsync(message, emailType, enableNotification, expires);
            return;
        }

        // Also makes a copy of the attachments. The caller may dispose them as soon as this returns.
        StoredEmail email = await EmailMessageMapper.ToStoredEmailAsync(
            message,
            emailType,
            enableNotification,
            expires,
            _timeProvider.GetUtcNow().UtcDateTime);

        if (_scopeProvider.Context is not { } callersContext)
        {
            await StoreAsync(email, expires);
            return;
        }

        callersContext.Enlist($"MailQueue.{Guid.NewGuid()}", isCommitted =>
        {
            if (isCommitted)
            {
                _afterCommit.Run(() => StoreAsync(email, expires));
            }
            else
            {
                _logger.LogWarning(
                    "An email of type {EmailType} is not sent, because the database scope it was sent in was rolled back.",
                    emailType);
            }
        });
    }

    private async Task StoreAsync(StoredEmail email, TimeSpan? expires)
    {
        try
        {
            await _store.AddAsync(email);
            _signal.Set();
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "An email of type {EmailType} could not be stored in the Mail Queue. It is sent directly instead.",
                email.EmailType);

            await _original.SendAsync(
                EmailMessageMapper.ToMessage(email),
                email.EmailType,
                email.EnableNotification,
                expires);
        }
    }

    /// <inheritdoc />
    public bool IsEmailConfigured() => _original.IsEmailConfigured();

    /// <inheritdoc />
    /// <remarks>
    ///     Deliberately does not ask whether the mail server can be reached. Umbraco refuses a password
    ///     reset when this is false, and an unreachable server is exactly what the queue is for.
    /// </remarks>
    public Task<bool> IsEmailAvailableAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(IsEmailConfigured());
}
