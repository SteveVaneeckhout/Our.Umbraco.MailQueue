using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Our.Umbraco.MailQueue.Configuration;
using Our.Umbraco.MailQueue.Persistence;
using Our.Umbraco.MailQueue.Sending;

namespace Our.Umbraco.MailQueue.Delivery;

/// <summary>Sends every email that is due, one at a time.</summary>
/// <remarks>
///     No database scope is open while an email is being sent: a slow mail server must not hold a
///     transaction, least of all on SQLite, where that would block every write on the site.
/// </remarks>
public sealed class EmailDeliveryService
{
    private readonly DeliveryFailureClassifier _classifier;
    private readonly ILogger<EmailDeliveryService> _logger;
    private readonly IOptionsMonitor<MailQueueOptions> _options;
    private readonly OriginalEmailSender _original;
    private readonly QueuePause _pause;
    private readonly IEmailStore _store;
    private readonly TimeProvider _timeProvider;

    public EmailDeliveryService(
        IEmailStore store,
        OriginalEmailSender original,
        DeliveryFailureClassifier classifier,
        QueuePause pause,
        IOptionsMonitor<MailQueueOptions> options,
        TimeProvider timeProvider,
        ILogger<EmailDeliveryService> logger)
    {
        _store = store;
        _original = original;
        _classifier = classifier;
        _pause = pause;
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    /// <summary>
    ///     Works until nothing is due or the queue is paused. Stopping the site ends it between two
    ///     emails, never in the middle of one.
    /// </summary>
    public async Task DeliverDueAsync(CancellationToken cancellationToken)
    {
        await _store.ExpireOverdueAsync();

        while (cancellationToken.IsCancellationRequested is false
               && _pause.UntilUtc is null
               && await _store.ClaimNextDueAsync() is { } email)
        {
            await DeliverAsync(email);
        }
    }

    private async Task DeliverAsync(StoredEmail email)
    {
        if (email.ExpiresUtc <= UtcNow)
        {
            await _store.MarkUndeliverableAsync(email, StoredEmailStatus.Expired, email.LastError);
            return;
        }

        if (DeliveryFailureClassifier.FindInvalidAddress(email) is { } reason)
        {
            await RecordFailureAsync(email, DeliveryFailure.Permanent, reason);
            return;
        }

        if (_original.CanDeliver(email.EnableNotification) is false)
        {
            // It was configured when the email was stored, so expect it to come back.
            await RecordFailureAsync(
                email,
                DeliveryFailure.ServerUnavailable,
                "Umbraco has no mail server or pickup directory configured.");
            return;
        }

        try
        {
            await _original.SendAsync(
                EmailMessageMapper.ToMessage(email),
                email.EmailType,
                email.EnableNotification,
                email.ExpiresUtc is null ? null : email.ExpiresUtc.Value - UtcNow);
        }
        catch (Exception exception)
        {
            await RecordFailureAsync(
                email,
                _classifier.Classify(exception),
                $"{exception.GetType().Name}: {exception.Message}",
                exception);
            return;
        }

        _pause.Clear();
        await RecordSentAsync(email);
    }

    /// <summary>
    ///     The one write that must not get lost: without it the email is sent a second time once its lease
    ///     runs out. A locked SQLite database or a short database hiccup should not cause that.
    /// </summary>
    private async Task RecordSentAsync(StoredEmail email)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await _store.MarkSentAsync(email, _options.CurrentValue.SentRetention is not null);
                return;
            }
            catch (Exception exception) when (attempt < 5)
            {
                _logger.LogWarning(
                    exception,
                    "Email {EmailId} in the Mail Queue was sent, but that could not be recorded yet.",
                    email.Id);
                await Task.Delay(TimeSpan.FromSeconds(attempt), _timeProvider);
            }
        }
    }

    private async Task RecordFailureAsync(
        StoredEmail email,
        DeliveryFailure failure,
        string error,
        Exception? exception = null)
    {
        MailQueueOptions options = _options.CurrentValue;

        if (failure == DeliveryFailure.ServerUnavailable)
        {
            _pause.ServerUnreachable();
        }
        else if (exception is not null)
        {
            // It answered, so whatever is wrong with this email is no reason to hold back the others.
            _pause.Clear();
        }

        if (failure == DeliveryFailure.Permanent || UtcNow - email.CreatedUtc >= options.GiveUpAfter)
        {
            _logger.LogError(
                exception,
                "Email {EmailId} in the Mail Queue failed after {Attempts} attempt(s) and will not be tried again: {Error}",
                email.Id,
                email.Attempts,
                error);
            await _store.MarkUndeliverableAsync(email, StoredEmailStatus.Failed, error);
            return;
        }

        DateTime nextAttempt = UtcNow
                               + RetrySchedule.GetDelay(email.Attempts, options.RetryInitialDelay, options.RetryMaxDelay);
        _logger.LogWarning(
            exception,
            "Email {EmailId} in the Mail Queue could not be sent (attempt {Attempts}). Next attempt at {NextAttemptUtc:u}: {Error}",
            email.Id,
            email.Attempts,
            nextAttempt,
            error);
        await _store.MarkForRetryAsync(email, error, nextAttempt);
    }
}
