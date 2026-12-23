using System.Net;
using System.Text.Json;
using Our.Umbraco.MailQueue.Persistence;
using Our.Umbraco.MailQueue.Tests.Infrastructure;

namespace Our.Umbraco.MailQueue.Tests.Integration;

[TestClass]
public class ApiTests
{
    private const string Api = "/umbraco/mailqueue/api/v1";

    private HttpClient _client = null!;
    private UmbracoSite _site = null!;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _site = await TestSite.GetCleanAsync();
        _client = await Callers.CreateClientAsync(_site, Caller.AdministratorWithCookie);
    }

    [TestCleanup]
    public void Cleanup() => _client.Dispose();

    [TestMethod]
    public async Task The_list_is_paged_newest_first_and_never_contains_a_body()
    {
        for (int i = 0; i < 3; i++)
        {
            await StoreAsync(StoredEmailStatus.Failed, $"email {i}", DateTime.UtcNow.AddMinutes(i - 10));
        }

        string json = await _client.GetStringAsync($"{Api}/emails?skip=1&take=1");

        JsonElement page = JsonDocument.Parse(json).RootElement;
        Assert.AreEqual(3, page.GetProperty("total").GetInt64());
        JsonElement item = page.GetProperty("items").EnumerateArray().Single();
        Assert.AreEqual("email 1", item.GetProperty("subject").GetString());
        Assert.AreEqual("Failed", item.GetProperty("state").GetString());
        Assert.AreEqual("user@example.com", item.GetProperty("to")[0].GetString());
        StringAssert.EndsWith(item.GetProperty("createdUtc").GetString(), "Z");
        Assert.IsFalse(json.Contains("the body"));
    }

    [TestMethod]
    [DataRow("Failed", 1)]
    [DataRow("Expired", 2)]
    [DataRow("Sent", 0)]
    [DataRow("Waiting", 0)]
    [DataRow("Sending", 0)]
    public async Task The_list_can_be_filtered(string state, int expected)
    {
        await StoreAsync(StoredEmailStatus.Failed);
        await StoreAsync(StoredEmailStatus.Expired);
        await StoreAsync(StoredEmailStatus.Expired);

        JsonElement page = await GetAsync($"emails?state={state}");

        Assert.AreEqual(expected, page.GetProperty("total").GetInt64());
        Assert.AreEqual(expected, page.GetProperty("items").GetArrayLength());
    }

    [TestMethod]
    [DataRow("take=501")]
    [DataRow("take=0")]
    [DataRow("skip=-1")]
    [DataRow("state=Nonsense")]
    [DataRow("state=99")]
    public async Task Nonsense_is_a_bad_request(string query)
    {
        using HttpResponseMessage response = await _client.GetAsync($"{Api}/emails?{query}");

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task One_email_comes_with_its_body_and_must_not_be_cached()
    {
        long id = await StoreAsync(StoredEmailStatus.Failed);

        using HttpResponseMessage response = await _client.GetAsync($"{Api}/emails/{id}");

        JsonElement email = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.AreEqual("the body", email.GetProperty("body").GetString());
        Assert.AreEqual("notes.txt", email.GetProperty("attachments")[0].GetProperty("fileName").GetString());
        Assert.AreEqual(3, email.GetProperty("attachments")[0].GetProperty("size").GetInt64());
        Assert.IsTrue(response.Headers.CacheControl!.NoStore);
    }

    [TestMethod]
    public async Task A_failed_email_can_be_retried()
    {
        long id = await StoreAsync(StoredEmailStatus.Failed);

        using HttpResponseMessage response = await _client.PutAsync($"{Api}/emails/{id}/retry", null);

        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        await UmbracoSite.WaitAsync(() => Task.FromResult(_site.Smtp.Received.Count == 1), "the email to be sent");
    }

    [TestMethod]
    [DataRow(StoredEmailStatus.Sent)]
    [DataRow(StoredEmailStatus.Expired)]
    public async Task A_sent_or_expired_email_cannot_be_retried(StoredEmailStatus status)
    {
        long id = await StoreAsync(status);

        using HttpResponseMessage response = await _client.PutAsync($"{Api}/emails/{id}/retry", null);

        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
        Assert.AreEqual(status, (await _site.Store.GetAsync(id))!.Status);
    }

    [TestMethod]
    public async Task An_email_can_be_deleted_except_while_it_is_being_sent()
    {
        long id = await StoreAsync(StoredEmailStatus.Failed);
        long sending = await StoreAsync(StoredEmailStatus.Waiting, leasedUntil: DateTime.UtcNow.AddMinutes(1));

        using HttpResponseMessage deleted = await _client.DeleteAsync($"{Api}/emails/{id}");
        using HttpResponseMessage refused = await _client.DeleteAsync($"{Api}/emails/{sending}");
        using HttpResponseMessage again = await _client.DeleteAsync($"{Api}/emails/{id}");
        JsonElement status = await GetAsync("status");

        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, again.StatusCode);
        Assert.IsNull(await _site.Store.GetAsync(id));
        Assert.AreEqual(1, status.GetProperty("sending").GetInt64());
        Assert.AreEqual(0, status.GetProperty("waiting").GetInt64());

        await _site.Store.MarkSentAsync(new StoredEmail { Id = sending, LeaseId = Lease }, keepHistory: false);
    }

    [TestMethod]
    public async Task An_unknown_email_is_not_found()
    {
        using HttpResponseMessage get = await _client.GetAsync($"{Api}/emails/{long.MaxValue}");
        using HttpResponseMessage retry = await _client.PutAsync($"{Api}/emails/{long.MaxValue}/retry", null);

        Assert.AreEqual(HttpStatusCode.NotFound, get.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, retry.StatusCode);
    }

    [TestMethod]
    public async Task The_status_reports_counts_and_settings()
    {
        _site.Configure("SentRetentionDays", "14");
        await StoreAsync(StoredEmailStatus.Failed);

        JsonElement status = await GetAsync("status");

        Assert.AreEqual(1, status.GetProperty("failed").GetInt64());
        Assert.AreEqual(14, status.GetProperty("sentRetentionDays").GetInt32());
        Assert.IsTrue(status.GetProperty("isQueueing").GetBoolean());
        Assert.IsTrue(status.GetProperty("isEmailConfigured").GetBoolean());
        Assert.IsFalse(status.GetProperty("isBypassed").GetBoolean());
    }

    [TestMethod]
    public async Task The_openapi_document_has_unique_operations()
    {
        string json = await _client.GetStringAsync(OpenApi.DocumentPath);

        string[] operations = JsonDocument.Parse(json).RootElement
            .GetProperty("paths")
            .EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject())
            .Select(operation => operation.Value.GetProperty("operationId").GetString()!)
            .ToArray();

        Assert.AreEqual(5, operations.Length);
        Assert.AreEqual(5, operations.Distinct().Count(), string.Join(", ", operations));
    }

    private static readonly Guid Lease = Guid.NewGuid();

    private async Task<JsonElement> GetAsync(string path) =>
        JsonDocument.Parse(await _client.GetStringAsync($"{Api}/{path}")).RootElement;

    private async Task<long> StoreAsync(
        StoredEmailStatus status,
        string subject = "subject",
        DateTime? created = null,
        DateTime? leasedUntil = null)
    {
        var email = new StoredEmail
        {
            Status = status,
            EmailType = "Test",
            ToAddresses = "[\"user@example.com\"]",
            Subject = subject,
            Body = "the body",
            CreatedUtc = created ?? DateTime.UtcNow,
            NextAttemptUtc = DateTime.UtcNow,
            SentUtc = status == StoredEmailStatus.Sent ? DateTime.UtcNow : null,
            LeasedUntilUtc = leasedUntil,
            LeaseId = leasedUntil is null ? null : Lease,
            Attachments = [new StoredEmailAttachment { FileName = "notes.txt", Size = 3, Content = [1, 2, 3] }],
        };
        await _site.Store.AddAsync(email);
        return email.Id;
    }
}
