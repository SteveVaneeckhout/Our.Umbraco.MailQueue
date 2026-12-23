using System.ComponentModel.DataAnnotations;
using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Our.Umbraco.MailQueue.Delivery;
using Our.Umbraco.MailQueue.Persistence;
using Our.Umbraco.MailQueue.ViewModels;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Core.Security;

namespace Our.Umbraco.MailQueue.Controllers;

/// <summary>The queue and the history: list, inspect, retry, delete.</summary>
[ApiVersion("1.0")]
[ApiExplorerSettings(GroupName = "MailQueue")]
public class EmailsApiController : MailQueueApiControllerBase
{
    private const int MaxTake = 500;

    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<EmailsApiController> _logger;
    private readonly QueuePause _pause;
    private readonly WorkSignal _signal;
    private readonly MailQueueState _state;
    private readonly IEmailStore _store;
    private readonly TimeProvider _timeProvider;

    public EmailsApiController(
        IEmailStore store,
        MailQueueState state,
        QueuePause pause,
        WorkSignal signal,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        TimeProvider timeProvider,
        ILogger<EmailsApiController> logger)
    {
        _store = store;
        _state = state;
        _pause = pause;
        _signal = signal;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>Emails, newest first, optionally only those in one state. Bodies are not included.</summary>
    [HttpGet("emails")]
    [ProducesResponseType<PagedViewModel<EmailListItemResponseModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEmails(
        EmailState? state = null,
        [Range(0, int.MaxValue)] int skip = 0,
        [Range(1, MaxTake)] int take = 50)
    {
        if (_state.IsReady is false)
        {
            return Ok(new PagedViewModel<EmailListItemResponseModel>());
        }

        (IReadOnlyList<StoredEmail> items, long total) = await _store.GetPageAsync(ToFilter(state), skip, take);

        return Ok(new PagedViewModel<EmailListItemResponseModel>
        {
            Total = total,
            Items = items.Select(email => new EmailListItemResponseModel
            {
                Id = email.Id,
                State = ToState(email),
                EmailType = email.EmailType,
                To = EmailMessageMapper.Deserialize(email.ToAddresses) ?? [],
                Subject = email.Subject,
                CreatedUtc = email.CreatedUtc,
                NextAttemptUtc = ToNextAttempt(email),
                SentUtc = email.SentUtc,
                Attempts = email.Attempts,
                LastError = email.LastError,
            }),
        });
    }

    /// <summary>One email, including its body.</summary>
    [HttpGet("emails/{id:long}")]
    [ProducesResponseType<EmailResponseModel>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEmail(long id)
    {
        StoredEmail? email = _state.IsReady ? await _store.GetAsync(id) : null;
        if (email is null)
        {
            return EmailNotFound();
        }

        return Ok(new EmailResponseModel
        {
            Id = email.Id,
            State = ToState(email),
            EmailType = email.EmailType,
            From = email.FromAddress,
            To = EmailMessageMapper.Deserialize(email.ToAddresses) ?? [],
            Cc = EmailMessageMapper.Deserialize(email.CcAddresses) ?? [],
            Bcc = EmailMessageMapper.Deserialize(email.BccAddresses) ?? [],
            ReplyTo = EmailMessageMapper.Deserialize(email.ReplyToAddresses) ?? [],
            Subject = email.Subject,
            Body = email.Body,
            IsBodyHtml = email.IsBodyHtml,
            CreatedUtc = email.CreatedUtc,
            ExpiresUtc = email.ExpiresUtc,
            NextAttemptUtc = ToNextAttempt(email),
            LastAttemptUtc = email.LastAttemptUtc,
            SentUtc = email.SentUtc,
            Attempts = email.Attempts,
            LastError = email.LastError,
            Attachments = email.Attachments.Select(attachment => new EmailAttachmentResponseModel
            {
                FileName = attachment.FileName,
                Size = attachment.Size,
            }),
        });
    }

    /// <summary>Tries a waiting or failed email again right now.</summary>
    [HttpPut("emails/{id:long}/retry")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RetryEmail(long id)
    {
        EmailActionResult result = _state.IsReady ? await _store.RetryAsync(id) : EmailActionResult.NotFound;
        if (result == EmailActionResult.Done)
        {
            _pause.Clear();
            _signal.Set();
            LogAction("requested a retry of", id);
        }

        return ToActionResult(result, "Only an email that is waiting or has failed can be retried.");
    }

    /// <summary>Deletes an email. One that was not sent yet will not be sent.</summary>
    [HttpDelete("emails/{id:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteEmail(long id)
    {
        EmailActionResult result = _state.IsReady ? await _store.DeleteAsync(id) : EmailActionResult.NotFound;
        if (result == EmailActionResult.Done)
        {
            LogAction("deleted", id);
        }

        return ToActionResult(result, "The email is being sent right now.");
    }

    private static EmailFilter ToFilter(EmailState? state) => state switch
    {
        null => EmailFilter.All,
        EmailState.Waiting => EmailFilter.Waiting,
        EmailState.Sending => EmailFilter.Sending,
        EmailState.Sent => EmailFilter.Sent,
        EmailState.Failed => EmailFilter.Failed,
        EmailState.Expired => EmailFilter.Expired,
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    private EmailState ToState(StoredEmail email) => email.Status switch
    {
        StoredEmailStatus.Sent => EmailState.Sent,
        StoredEmailStatus.Failed => EmailState.Failed,
        StoredEmailStatus.Expired => EmailState.Expired,
        _ => email.LeasedUntilUtc > _timeProvider.GetUtcNow().UtcDateTime ? EmailState.Sending : EmailState.Waiting,
    };

    /// <summary>An email can be due while the whole queue is paused. It leaves when the pause ends.</summary>
    private DateTime? ToNextAttempt(StoredEmail email)
    {
        if (ToState(email) != EmailState.Waiting)
        {
            return null;
        }

        return _pause.UntilUtc is { } pausedUntil && pausedUntil > email.NextAttemptUtc
            ? pausedUntil
            : email.NextAttemptUtc;
    }

    private IActionResult ToActionResult(EmailActionResult result, string conflict) => result switch
    {
        EmailActionResult.Done => NoContent(),
        EmailActionResult.NotFound => EmailNotFound(),
        _ => Problem(statusCode: StatusCodes.Status409Conflict, title: "Not possible", detail: conflict),
    };

    private ObjectResult EmailNotFound() => Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Not found",
        detail: "This email does not exist, or no longer does.");

    /// <summary>Somebody making an email disappear should be traceable, but without its content.</summary>
    private void LogAction(string action, long id) => _logger.LogInformation(
        "User {UserKey} {Action} email {EmailId} in the Mail Queue.",
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key,
        action,
        id);
}
