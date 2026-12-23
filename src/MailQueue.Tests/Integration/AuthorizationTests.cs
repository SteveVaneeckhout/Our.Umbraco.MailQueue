using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Our.Umbraco.MailQueue.Composers;
using Our.Umbraco.MailQueue.Persistence;
using Our.Umbraco.MailQueue.Tests.Infrastructure;
using Umbraco.Cms.Web.Common.Authorization;
using UmbConstants = Umbraco.Cms.Core.Constants;

namespace Our.Umbraco.MailQueue.Tests.Integration;

/// <summary>Only Administrators may use the API, whatever the endpoint and however they are logged in.</summary>
/// <remarks>
///     The endpoints come from the running site, not from a list in here, so a new one is tested without
///     anybody having to remember it.
/// </remarks>
[TestClass]
public class AuthorizationTests
{
    private const string Secret = "https://example.com/reset?code=very-secret";

    private UmbracoSite _site = null!;

    [TestInitialize]
    public async Task InitializeAsync() => _site = await TestSite.GetCleanAsync();

    [TestMethod]
    [DataRow(Caller.Anonymous, HttpStatusCode.Unauthorized)]
    [DataRow(Caller.InvalidToken, HttpStatusCode.Unauthorized)]
    [DataRow(Caller.InvalidCookie, HttpStatusCode.Unauthorized)]
    [DataRow(Caller.WebsiteMember, HttpStatusCode.Unauthorized)]
    [DataRow(Caller.EditorWithCookie, HttpStatusCode.Forbidden)]
    [DataRow(Caller.EditorWithToken, HttpStatusCode.Forbidden)]
    [DataRow(Caller.AllSectionsWithCookie, HttpStatusCode.Forbidden)]
    [DataRow(Caller.AllSectionsWithToken, HttpStatusCode.Forbidden)]
    public async Task Everybody_else_is_refused_on_every_endpoint_and_changes_nothing(Caller caller, HttpStatusCode expected)
    {
        StoredEmail before = await StoreFailedEmailAsync();
        using HttpClient client = await Callers.CreateClientAsync(_site, caller);

        foreach (RouteEndpoint endpoint in Endpoints())
        {
            using HttpResponseMessage response = await SendAsync(client, endpoint, before.Id);
            string content = await response.Content.ReadAsStringAsync();

            Assert.AreEqual(expected, response.StatusCode, Describe(endpoint));
            Assert.IsFalse(content.Contains("secret", StringComparison.OrdinalIgnoreCase), Describe(endpoint));
        }

        StoredEmail? after = await _site.Store.GetAsync(before.Id);
        Assert.IsNotNull(after);
        Assert.AreEqual(StoredEmailStatus.Failed, after.Status);
        Assert.AreEqual(before.NextAttemptUtc, after.NextAttemptUtc);
        Assert.AreEqual(before.Attempts, after.Attempts);
    }

    [TestMethod]
    [DataRow(Caller.AdministratorWithCookie)]
    [DataRow(Caller.AdministratorWithToken)]
    public async Task An_administrator_can_use_every_endpoint(Caller caller)
    {
        using HttpClient client = await Callers.CreateClientAsync(_site, caller);

        foreach (RouteEndpoint endpoint in Endpoints())
        {
            StoredEmail email = await StoreFailedEmailAsync();
            using HttpResponseMessage response = await SendAsync(client, endpoint, email.Id);

            Assert.IsTrue(response.IsSuccessStatusCode, $"{Describe(endpoint)}: {response.StatusCode}");
        }
    }

    /// <summary>Without this, a test caller that was never logged in at all would also "pass" with a 401 or 403.</summary>
    [TestMethod]
    [DataRow(Caller.EditorWithCookie)]
    [DataRow(Caller.EditorWithToken)]
    [DataRow(Caller.AllSectionsWithCookie)]
    [DataRow(Caller.AllSectionsWithToken)]
    public async Task The_refused_users_really_are_logged_in(Caller caller)
    {
        using HttpClient client = await Callers.CreateClientAsync(_site, caller);

        using HttpResponseMessage response = await client.GetAsync("/umbraco/management/api/v1/user/current");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task The_refused_member_really_is_logged_in_with_a_role_called_admin()
    {
        using HttpClient client = await Callers.CreateClientAsync(_site, Caller.WebsiteMember);
        using IServiceScope scope = _site.Services.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Scheme = "https";
        context.Request.Headers.Cookie = client.DefaultRequestHeaders.GetValues("Cookie").Single();

        AuthenticateResult result = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);

        Assert.IsTrue(result.Succeeded);
        Assert.IsTrue(result.Principal!.HasClaim(ClaimTypes.Role, UmbConstants.Security.AdminGroupAlias));
    }

    [TestMethod]
    public void Every_endpoint_requires_an_administrator_and_none_allows_anonymous()
    {
        IReadOnlyList<RouteEndpoint> endpoints = Endpoints();

        Assert.AreEqual(5, endpoints.Count, string.Join("\n", endpoints.Select(Describe)));
        foreach (RouteEndpoint endpoint in endpoints)
        {
            Assert.IsNull(endpoint.Metadata.GetMetadata<IAllowAnonymous>(), Describe(endpoint));
            Assert.IsTrue(
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                    .Any(authorize => authorize.Policy == AuthorizationPolicies.RequireAdminAccess),
                Describe(endpoint));
        }
    }

    /// <summary>See the remarks on <c>MailQueueApiControllerBase</c>: this is the cross-site request defence.</summary>
    [TestMethod]
    public void No_endpoint_accepts_a_request_another_website_can_send_without_a_preflight()
    {
        foreach (RouteEndpoint endpoint in Endpoints())
        {
            CollectionAssert.IsSubsetOf(new[] { Method(endpoint) }, new[] { "GET", "PUT", "DELETE" }, Describe(endpoint));
        }
    }

    [TestMethod]
    public async Task A_get_request_changes_nothing()
    {
        StoredEmail before = await StoreFailedEmailAsync();
        using HttpClient client = await Callers.CreateClientAsync(_site, Caller.AdministratorWithCookie);

        foreach (RouteEndpoint endpoint in Endpoints().Where(endpoint => Method(endpoint) == "GET"))
        {
            (await SendAsync(client, endpoint, before.Id)).Dispose();
        }

        StoredEmail after = (await _site.Store.GetAsync(before.Id))!;
        Assert.AreEqual(before.Status, after.Status);
        Assert.AreEqual(before.NextAttemptUtc, after.NextAttemptUtc);
    }

    private IReadOnlyList<RouteEndpoint> Endpoints() => _site.Services
        .GetRequiredService<EndpointDataSource>()
        .Endpoints
        .OfType<RouteEndpoint>()
        .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.Assembly
                           == typeof(MailQueueComposer).Assembly)
        .ToArray();

    private static string Method(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single();

    private static string Describe(RouteEndpoint endpoint) => $"{Method(endpoint)} {endpoint.RoutePattern.RawText}";

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, RouteEndpoint endpoint, long id)
    {
        string path = endpoint.RoutePattern.RawText!.Replace("{version:apiVersion}", "1");
        path = Regex.Replace(path, "{[^}]+}", id.ToString());
        using var request = new HttpRequestMessage(new HttpMethod(Method(endpoint)), "/" + path.TrimStart('/'));
        return await client.SendAsync(request);
    }

    private async Task<StoredEmail> StoreFailedEmailAsync()
    {
        await _site.Store.AddAsync(
            new StoredEmail
            {
                Status = StoredEmailStatus.Failed,
                EmailType = "PasswordReset",
                ToAddresses = "[\"secret-user@example.com\"]",
                Subject = "Your secret link",
                Body = Secret,
                CreatedUtc = DateTime.UtcNow,
                NextAttemptUtc = DateTime.UtcNow,
                Attempts = 1,
            });
        long id = (await _site.Store.GetPageAsync(EmailFilter.All, 0, 1)).Items.Single().Id;
        return (await _site.Store.GetAsync(id))!;
    }
}
