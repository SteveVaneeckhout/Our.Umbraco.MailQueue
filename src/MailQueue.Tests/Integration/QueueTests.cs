using Microsoft.Extensions.DependencyInjection;
using Our.Umbraco.MailQueue.Delivery;
using Our.Umbraco.MailQueue.Jobs;
using Our.Umbraco.MailQueue.Persistence;
using Our.Umbraco.MailQueue.Sending;
using Our.Umbraco.MailQueue.Tests.Infrastructure;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.Email;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.BackgroundJobs;

namespace Our.Umbraco.MailQueue.Tests.Integration;

[TestClass]
public class QueueTests
{
    private UmbracoSite _site = null!;

    [TestInitialize]
    public async Task InitializeAsync() => _site = await TestSite.GetCleanAsync();

    [TestMethod]
    public void The_queue_is_umbracos_email_sender() =>
        Assert.IsInstanceOfType<QueuedEmailSender>(_site.Services.GetRequiredService<IEmailSender>());

    [TestMethod]
    public async Task An_email_is_delivered_and_then_deleted_when_no_history_is_configured()
    {
        await SendAsync("plain");

        await WaitForDeliveriesAsync(1);
        await WaitForTotalAsync(0);
    }

    [TestMethod]
    public async Task Every_part_of_an_email_survives_the_queue()
    {
        using (var attachment = new MemoryStream("attached text"u8.ToArray()))
        {
            await Sender.SendAsync(
                new EmailMessage(
                    "\"Doe, Jane\" <jane@example.com>",
                    ["one@example.com", "\"Two, Second\" <two@example.com>"],
                    ["cc@example.com"],
                    ["bcc@example.com"],
                    ["reply@example.com"],
                    "Ünïcode subject",
                    "Plain body",
                    false,
                    [new EmailMessageAttachment(attachment, "notes.txt")]),
                "Test",
                false,
                null);
        }

        await WaitForDeliveriesAsync(1);
        var received = _site.Smtp.Received.Single();

        Assert.AreEqual("jane@example.com", received.From);
        CollectionAssert.AreEquivalent(
            new[] { "one@example.com", "two@example.com", "cc@example.com", "bcc@example.com" },
            received.To.ToArray());
        MimeKit.MimeMessage message = Parse(received.Data);
        Assert.AreEqual("Ünïcode subject", message.Subject);
        Assert.AreEqual("Plain body", message.TextBody!.Trim());
        Assert.AreEqual("reply@example.com", message.ReplyTo.Mailboxes.Single().Address);
        Assert.IsFalse(message.ToString().Contains("bcc@example.com"), "Bcc must stay blind.");
        var part = (MimeKit.MimePart)message.Attachments.Single();
        using var content = new MemoryStream();
        await part.Content!.DecodeToAsync(content);
        Assert.AreEqual("notes.txt", part.FileName);
        Assert.AreEqual("attached text", System.Text.Encoding.UTF8.GetString(content.ToArray()));
    }

    [TestMethod]
    public async Task Emails_sent_while_the_server_is_down_arrive_exactly_once_after_it_is_back()
    {
        _site.Smtp.Stop();
        await SendAsync("first");
        await SendAsync("second");
        await WaitAsync(async () => (await AllAsync()).Any(email => email.LastError is not null), "a failed attempt");
        Assert.AreEqual(0, _site.Smtp.Received.Count);

        _site.Smtp.Start();

        await WaitForDeliveriesAsync(2);
        await WaitForTotalAsync(0);
        CollectionAssert.AreEquivalent(new[] { "first", "second" }, Subjects());
    }

    [TestMethod]
    public async Task An_outage_does_not_try_every_email()
    {
        _site.Smtp.Stop();
        PauseWorker();

        for (int i = 0; i < 5; i++)
        {
            await SendAsync($"email {i}");
        }

        await Task.Delay(500);
        Assert.AreEqual(5, (await AllAsync()).Count);
        Assert.IsTrue((await AllAsync()).All(email => email.Attempts == 0));
    }

    [TestMethod]
    public async Task An_unknown_recipient_fails_after_one_attempt()
    {
        _site.Smtp.OnRecipient = _ => "550 5.1.1 No such user";

        await SendAsync("to nobody");

        StoredEmail email = await WaitForStatusAsync(StoredEmailStatus.Failed);
        await Task.Delay(700);
        email = (await _site.Store.GetAsync(email.Id))!;
        Assert.AreEqual(1, email.Attempts);
        StringAssert.Contains(email.LastError, "No such user");
        Assert.AreEqual(0, _site.Smtp.Received.Count);
    }

    [TestMethod]
    public async Task An_address_that_is_not_one_fails_without_contacting_the_server()
    {
        await Sender.SendAsync(new EmailMessage(null, "not an address @", "bad", "body", false), "Test", false, null);

        await WaitForStatusAsync(StoredEmailStatus.Failed);
        Assert.AreEqual(0, _site.Smtp.Connections);
    }

    [TestMethod]
    public async Task A_temporary_refusal_is_retried_and_does_not_hold_back_other_emails()
    {
        int refusals = 0;
        _site.Smtp.OnRecipient = recipient =>
            recipient == "busy@example.com" && ++refusals <= 2 ? "451 4.3.0 Try again later" : null;

        await SendAsync("busy", "busy@example.com");
        await SendAsync("fine", "fine@example.com");

        await WaitForDeliveriesAsync(2);
        CollectionAssert.AreEqual(new[] { "fine", "busy" }, Subjects());
        Assert.AreEqual(3, refusals);
    }

    [TestMethod]
    public async Task An_email_that_expired_during_an_outage_is_never_sent()
    {
        _site.Smtp.Stop();
        await Sender.SendAsync(
            new EmailMessage(null, "user@example.com", "reset", "link", false),
            "PasswordReset",
            false,
            TimeSpan.FromSeconds(1));

        await WaitForStatusAsync(StoredEmailStatus.Expired);
        _site.Smtp.Start();
        await SendAsync("another one");
        await WaitForDeliveriesAsync(1);

        CollectionAssert.AreEqual(new[] { "another one" }, Subjects());
    }

    [TestMethod]
    public async Task GiveUpAfter_ends_the_retries()
    {
        _site.Configure("GiveUpAfter", "00:00:01");
        _site.Smtp.OnRecipient = _ => "451 4.3.0 Try again later";

        await SendAsync("hopeless");

        StoredEmail email = await WaitForStatusAsync(StoredEmailStatus.Failed);
        Assert.IsTrue(email.Attempts > 1);
    }

    [TestMethod]
    public async Task A_waiting_email_and_its_attachment_survive_a_restart()
    {
        _site.Smtp.Stop();
        await Sender.SendAsync(
            new EmailMessage(
                null,
                ["user@example.com"],
                null,
                null,
                null,
                "before the restart",
                "body",
                false,
                [new EmailMessageAttachment(new MemoryStream("kept"u8.ToArray()), "kept.txt")]),
            "Test",
            false,
            null);

        _site = await TestSite.RestartAsync(_site.Smtp.Start);

        await WaitForDeliveriesAsync(1);
        Assert.AreEqual("kept.txt", Parse(_site.Smtp.Received.Single().Data).Attachments.Single().ContentDisposition!.FileName);
    }

    [TestMethod]
    public async Task Two_workers_never_send_the_same_email()
    {
        _site.Services.GetRequiredService<QueuePause>().Clear();
        _site.Smtp.Delay = TimeSpan.FromMilliseconds(20);
        const int count = 25;
        for (int i = 0; i < count; i++)
        {
            await _site.Store.AddAsync(NewEmail($"email {i}"));
        }

        // The site's own worker is a fourth one as soon as it wakes up.
        var delivery = _site.Services.GetRequiredService<EmailDeliveryService>();
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Task.Run(() => delivery.DeliverDueAsync(CancellationToken.None))));

        await WaitForTotalAsync(0);
        Assert.AreEqual(count, _site.Smtp.Received.Count);
        Assert.AreEqual(count, Subjects().Distinct().Count());
    }

    /// <summary>
    ///     On SQL Server, looking for the next email and deleting a sent one can deadlock, and then the
    ///     server ends one of the two. That must not reach the worker or the dashboard.
    /// </summary>
    [TestMethod]
    public async Task Working_on_many_emails_at_once_never_fails_on_a_deadlock()
    {
        const int count = 200;
        _site.Smtp.Stop();
        _site.Services.GetRequiredService<QueuePause>().ServerUnreachable();
        for (int i = 0; i < count; i++)
        {
            await _site.Store.AddAsync(NewEmail($"email {i}"));
        }

        int claimed = 0;
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            while (await _site.Store.ClaimNextDueAsync() is { } email)
            {
                Interlocked.Increment(ref claimed);
                await _site.Store.GetCountsAsync();
                await _site.Store.MarkSentAsync(email, keepHistory: false);
            }
        })));

        Assert.AreEqual(count, claimed);
        await WaitForTotalAsync(0);
    }

    [TestMethod]
    public async Task An_attempt_that_lost_its_lease_cannot_record_a_result()
    {
        PauseWorker();
        await _site.Store.AddAsync(NewEmail("leased"));
        StoredEmail claimed = (await _site.Store.ClaimNextDueAsync())!;
        var stale = new StoredEmail { Id = claimed.Id, LeaseId = Guid.NewGuid() };

        await _site.Store.MarkSentAsync(stale, keepHistory: false);

        Assert.IsNotNull(await _site.Store.GetAsync(claimed.Id));
        Assert.AreEqual(EmailActionResult.NotAllowed, await _site.Store.DeleteAsync(claimed.Id));
        Assert.AreEqual(EmailActionResult.NotAllowed, await _site.Store.RetryAsync(claimed.Id));
        await _site.Store.MarkSentAsync(claimed, keepHistory: false);
        Assert.IsNull(await _site.Store.GetAsync(claimed.Id));
    }

    [TestMethod]
    public async Task An_email_sent_inside_a_scope_leaves_when_the_scope_ends()
    {
        using (ICoreScope scope = ScopeProvider.CreateCoreScope())
        {
            WriteSomething();
            await SendAsync("committed");
            await Task.Delay(300);
            Assert.AreEqual(0, _site.Smtp.Received.Count, "Sent before the scope had ended.");
            scope.Complete();
        }

        // Well inside the worker's 30 second poll, so this also proves that storing it wakes the worker.
        await WaitForDeliveriesAsync(1);
    }

    [TestMethod]
    public async Task An_email_sent_inside_a_scope_is_also_sent_when_the_scope_rolls_back()
    {
        using (ScopeProvider.CreateCoreScope())
        {
            WriteSomething();
            await SendAsync("rolled back");
        }

        await WaitForDeliveriesAsync(1);
        CollectionAssert.AreEqual(new[] { "rolled back" }, Subjects());
    }

    /// <summary>
    ///     What a password reset does during an outage: Umbraco has read the user in an open scope, and the
    ///     queue records a failed delivery before the email is sent. On SQLite, that scope cannot write anymore.
    /// </summary>
    [TestMethod]
    public async Task An_email_sent_inside_a_scope_that_has_read_is_not_held_up_by_another_write()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        using (ICoreScope scope = ScopeProvider.CreateCoreScope())
        {
            _site.Services.GetRequiredService<IKeyValueService>().GetValue("MailQueueTests");
            Task otherWrite;
            using (ExecutionContext.SuppressFlow())
            {
                otherWrite = Task.Run(() => _site.Store.AddAsync(NewEmail("already waiting")));
            }

            await otherWrite;
            await SendAsync("password reset");
            scope.Complete();
        }

        await WaitForDeliveriesAsync(2);
        CollectionAssert.AreEquivalent(new[] { "already waiting", "password reset" }, Subjects());
        Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(10), $"Took {watch.Elapsed}.");
    }

    /// <summary>Umbraco's password reset can hang for minutes in a scope that has already sent its email.</summary>
    [TestMethod]
    public async Task An_email_does_not_wait_forever_for_a_scope_that_stays_open()
    {
        using ICoreScope scope = ScopeProvider.CreateCoreScope();
        _site.Services.GetRequiredService<IKeyValueService>().GetValue("MailQueueTests");
        await SendAsync("scope still open");

        await WaitForDeliveriesAsync(1);
        scope.Complete();
    }

    /// <summary>On SQLite the email cannot be stored before this scope ends. On SQL Server it can.</summary>
    [TestMethod]
    public async Task An_email_from_a_scope_that_writes_for_a_long_time_is_sent_once()
    {
        using (ICoreScope scope = ScopeProvider.CreateCoreScope())
        {
            WriteSomething();
            await SendAsync("long scope");
            await Task.Delay(QueuedEmailSender.MaxScopeWait + TimeSpan.FromSeconds(2));
            scope.Complete();
        }

        await WaitForDeliveriesAsync(1);
        await WaitForTotalAsync(0);
        await Task.Delay(500);
        CollectionAssert.AreEqual(new[] { "long scope" }, Subjects());
    }

    [TestMethod]
    public async Task An_email_that_cannot_be_stored_is_sent_directly_and_the_callers_scope_survives()
    {
        string key = $"MailQueueTests.{Guid.NewGuid()}";
        var keyValues = _site.Services.GetRequiredService<IKeyValueService>();

        using (ICoreScope scope = ScopeProvider.CreateCoreScope())
        {
            keyValues.SetValue(key, "kept");

            // An email type of null violates the table's NOT NULL constraint.
            await Sender.SendAsync(new EmailMessage(null, "user@example.com", "direct", "body", false), null!, false, null);
            scope.Complete();
        }

        await WaitForDeliveriesAsync(1);
        CollectionAssert.AreEqual(new[] { "direct" }, Subjects());
        Assert.AreEqual("kept", keyValues.GetValue(key));
    }

    [TestMethod]
    public async Task Switched_off_the_email_is_sent_directly_and_errors_reach_the_caller()
    {
        _site.Configure("Enabled", "false");
        await SendAsync("direct");
        CollectionAssert.AreEqual(new[] { "direct" }, Subjects());

        _site.Smtp.Stop();
        await Assert.ThrowsAsync<Exception>(() => SendAsync("fails"));
        Assert.AreEqual(0, (await AllAsync()).Count);
    }

    [TestMethod]
    public async Task History_is_kept_for_the_configured_period_and_emptied_when_the_setting_is_removed()
    {
        _site.Configure("SentRetentionDays", "7");
        await SendAsync("kept");
        StoredEmail email = await WaitForStatusAsync(StoredEmailStatus.Sent);
        Assert.IsNotNull(email.SentUtc);
        Assert.AreEqual(DateTimeKind.Utc, email.SentUtc.Value.Kind);

        await CleanUpAsync();
        Assert.AreEqual(1, (await AllAsync()).Count);
        Assert.AreEqual(0, await _site.Store.DeleteSentAsync(DateTime.UtcNow.AddDays(-7)));

        _site.Configure("SentRetentionDays", null);
        await CleanUpAsync();
        Assert.AreEqual(0, (await AllAsync()).Count);
    }

    [TestMethod]
    public async Task Cleaning_up_never_touches_an_email_that_was_not_sent()
    {
        _site.Smtp.OnRecipient = _ => "550 5.1.1 No such user";
        await SendAsync("failed");
        await WaitForStatusAsync(StoredEmailStatus.Failed);

        await CleanUpAsync();

        Assert.AreEqual(1, (await AllAsync()).Count);
    }

    [TestMethod]
    public async Task Email_counts_as_available_while_the_server_is_down()
    {
        // Umbraco refuses to start a password reset when this is false.
        _site.Smtp.Stop();

        Assert.IsTrue(await Sender.IsEmailAvailableAsync());
    }

    private Task CleanUpAsync() => _site.Services
        .GetServices<IRecurringBackgroundJob>()
        .OfType<HistoryCleanupJob>()
        .Single()
        .RunJobAsync(CancellationToken.None);

    /// <summary>Keeps the site's own worker away for the best part of a minute.</summary>
    private void PauseWorker()
    {
        for (int i = 0; i < 9; i++)
        {
            _site.Services.GetRequiredService<QueuePause>().ServerUnreachable();
        }
    }

    private IEmailSender Sender => _site.Services.GetRequiredService<IEmailSender>();

    private ICoreScopeProvider ScopeProvider => _site.Services.GetRequiredService<ICoreScopeProvider>();

    private static Task WaitAsync(Func<Task<bool>> condition, string what) => UmbracoSite.WaitAsync(condition, what);

    private static MimeKit.MimeMessage Parse(string data) =>
        MimeKit.MimeMessage.Load(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(data)));

    private static StoredEmail NewEmail(string subject) => new()
    {
        EmailType = "Test",
        ToAddresses = "[\"user@example.com\"]",
        Subject = subject,
        Body = "body",
        CreatedUtc = DateTime.UtcNow,
        NextAttemptUtc = DateTime.UtcNow,
    };

    private Task SendAsync(string subject, string to = "user@example.com") =>
        Sender.SendAsync(new EmailMessage(null, to, subject, "body", false), "Test", false, null);

    /// <summary>Makes the open scope hold a real write transaction, which is what a second connection would hit.</summary>
    private void WriteSomething() =>
        _site.Services.GetRequiredService<IKeyValueService>().SetValue("MailQueueTests", Guid.NewGuid().ToString());

    private async Task<IReadOnlyList<StoredEmail>> AllAsync() =>
        (await _site.Store.GetPageAsync(EmailFilter.All, 0, 500)).Items;

    private string[] Subjects() => _site.Smtp.Received.Select(email => Parse(email.Data).Subject!).ToArray();

    private Task WaitForDeliveriesAsync(int count) =>
        WaitAsync(() => Task.FromResult(_site.Smtp.Received.Count >= count), $"{count} delivered email(s)");

    private Task WaitForTotalAsync(int count) =>
        WaitAsync(async () => (await AllAsync()).Count == count, $"{count} stored email(s)");

    private async Task<StoredEmail> WaitForStatusAsync(StoredEmailStatus status)
    {
        await WaitAsync(async () => (await AllAsync()).Any(email => email.Status == status), $"an email that is {status}");
        return (await AllAsync()).First(email => email.Status == status);
    }
}
