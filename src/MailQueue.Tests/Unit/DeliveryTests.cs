using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using Our.Umbraco.MailQueue.Configuration;
using Our.Umbraco.MailQueue.Delivery;
using Our.Umbraco.MailQueue.Persistence;
using Umbraco.Cms.Core.Configuration.Models;

namespace Our.Umbraco.MailQueue.Tests.Unit;

[TestClass]
public class DeliveryTests
{
    private readonly DeliveryFailureClassifier _classifier = new(new Monitor<GlobalSettings>(new GlobalSettings
    {
        Smtp = new SmtpSettings { From = "Site <site@example.com>" },
    }));

    [TestMethod]
    [DataRow(SmtpErrorCode.RecipientNotAccepted, 550, "user@example.com", DeliveryFailure.Permanent)]
    [DataRow(SmtpErrorCode.RecipientNotAccepted, 552, "user@example.com", DeliveryFailure.Permanent)]
    [DataRow(SmtpErrorCode.RecipientNotAccepted, 450, "user@example.com", DeliveryFailure.Temporary)]
    [DataRow(SmtpErrorCode.MessageNotAccepted, 554, null, DeliveryFailure.Permanent)]
    [DataRow(SmtpErrorCode.MessageNotAccepted, 451, null, DeliveryFailure.Temporary)]
    [DataRow(SmtpErrorCode.SenderNotAccepted, 550, "visitor@example.org", DeliveryFailure.Permanent)]
    [DataRow(SmtpErrorCode.SenderNotAccepted, 450, "visitor@example.org", DeliveryFailure.Temporary)]
    [DataRow(SmtpErrorCode.SenderNotAccepted, 550, "SITE@example.com", DeliveryFailure.ServerUnavailable)]
    [DataRow(SmtpErrorCode.UnexpectedStatusCode, 421, null, DeliveryFailure.ServerUnavailable)]
    [DataRow(SmtpErrorCode.UnexpectedStatusCode, 530, null, DeliveryFailure.ServerUnavailable)]
    public void An_smtp_reply_is_classified(SmtpErrorCode code, int status, string? mailbox, DeliveryFailure expected)
    {
        SmtpCommandException exception = mailbox is null
            ? new SmtpCommandException(code, (SmtpStatusCode)status, "reply")
            : new SmtpCommandException(code, (SmtpStatusCode)status, MailboxAddress.Parse(mailbox), "reply");

        Assert.AreEqual(expected, _classifier.Classify(exception));
        Assert.AreEqual(expected, _classifier.Classify(new InvalidOperationException("wrapped", exception)));
    }

    [TestMethod]
    public void Anything_about_the_connection_pauses_the_queue()
    {
        Exception[] exceptions =
        [
            new SocketException(10061), new TimeoutException(), new IOException(), new AuthenticationException(),
            new SslHandshakeException(), new ServiceNotConnectedException(), new SmtpProtocolException(),
        ];

        foreach (Exception exception in exceptions)
        {
            Assert.AreEqual(DeliveryFailure.ServerUnavailable, _classifier.Classify(exception), exception.GetType().Name);
        }
    }

    [TestMethod]
    public void An_unknown_error_is_retried() =>
        Assert.AreEqual(DeliveryFailure.Temporary, _classifier.Classify(new InvalidOperationException("?")));

    [TestMethod]
    [DataRow("[\"user@example.com\"]", null, true)]
    [DataRow("[\"broken @\",\"user@example.com\"]", null, true)]
    [DataRow("[\"broken @\"]", null, false)]
    [DataRow("[]", null, false)]
    [DataRow("[\"user@example.com\"]", "Site <site@example.com>", true)]
    [DataRow("[\"user@example.com\"]", "broken @", false)]
    public void Only_an_email_that_can_never_be_sent_is_refused_up_front(string to, string? from, bool isValid)
    {
        var email = new StoredEmail
        {
            EmailType = "Test",
            ToAddresses = to,
            FromAddress = from,
            Subject = "subject",
            Body = "body",
        };

        Assert.AreEqual(isValid, DeliveryFailureClassifier.FindInvalidAddress(email) is null);
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(2, 2)]
    [DataRow(3, 4)]
    [DataRow(6, 32)]
    [DataRow(7, 60)]
    [DataRow(int.MaxValue, 60)]
    public void The_delay_doubles_up_to_an_hour(int failures, int expectedMinutes) => Assert.AreEqual(
        TimeSpan.FromMinutes(expectedMinutes),
        RetrySchedule.GetDelay(failures, TimeSpan.FromMinutes(1), TimeSpan.FromHours(1)));

    [TestMethod]
    [DataRow(0, 60)]
    [DataRow(60, 0)]
    [DataRow(-1, -1)]
    public void A_delay_that_makes_no_sense_does_not_hammer_the_server(int initial, int maximum) => Assert.AreEqual(
        TimeSpan.FromMinutes(1),
        RetrySchedule.GetDelay(1, TimeSpan.FromSeconds(initial), TimeSpan.FromSeconds(maximum)));

    [TestMethod]
    public void The_pause_grows_to_five_minutes_and_ends_when_the_server_answers()
    {
        var clock = new Clock();
        var pause = new QueuePause(new Monitor<MailQueueOptions>(new MailQueueOptions()), clock);
        Assert.IsNull(pause.UntilUtc);

        foreach (int minutes in new[] { 1, 2, 4, 5, 5 })
        {
            pause.ServerUnreachable();
            Assert.AreEqual(clock.Now.UtcDateTime.AddMinutes(minutes), pause.UntilUtc);
        }

        clock.Now = clock.Now.AddMinutes(5);
        Assert.IsNull(pause.UntilUtc);

        pause.ServerUnreachable();
        pause.Clear();
        Assert.IsNull(pause.UntilUtc);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Monitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;

        public T Get(string? name) => value;

        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
