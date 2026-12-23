using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Our.Umbraco.MailQueue.Configuration;
using Our.Umbraco.MailQueue.Delivery;
using Our.Umbraco.MailQueue.Persistence;
using Our.Umbraco.MailQueue.Sending;
using Our.Umbraco.MailQueue.ViewModels;
using Umbraco.Cms.Core.Mail;

namespace Our.Umbraco.MailQueue.Controllers;

/// <summary>What the dashboard shows above the list.</summary>
[ApiVersion("1.0")]
[ApiExplorerSettings(GroupName = "MailQueue")]
public class StatusApiController : MailQueueApiControllerBase
{
    private readonly IEmailSender _emailSender;
    private readonly IOptionsMonitor<MailQueueOptions> _options;
    private readonly QueuePause _pause;
    private readonly MailQueueState _state;
    private readonly IEmailStore _store;

    public StatusApiController(
        IEmailStore store,
        MailQueueState state,
        QueuePause pause,
        IEmailSender emailSender,
        IOptionsMonitor<MailQueueOptions> options)
    {
        _store = store;
        _state = state;
        _pause = pause;
        _emailSender = emailSender;
        _options = options;
    }

    /// <summary>Counts per state, the history period, and anything that keeps the queue from working.</summary>
    [HttpGet("status")]
    [ProducesResponseType<QueueStatusResponseModel>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus()
    {
        EmailCounts counts = _state.IsReady ? await _store.GetCountsAsync() : new EmailCounts(0, 0, 0, 0, 0);
        MailQueueOptions options = _options.CurrentValue;

        return Ok(new QueueStatusResponseModel
        {
            Waiting = counts.Waiting,
            Sending = counts.Sending,
            Sent = counts.Sent,
            Failed = counts.Failed,
            Expired = counts.Expired,
            SentRetentionDays = options.SentRetention is null ? null : options.SentRetentionDays,
            IsQueueing = options.Enabled && _state.IsReady,
            IsEmailConfigured = _emailSender.CanSendRequiredEmail(),
            IsBypassed = _emailSender is not QueuedEmailSender,
            PausedUntilUtc = _pause.UntilUtc,
        });
    }
}
