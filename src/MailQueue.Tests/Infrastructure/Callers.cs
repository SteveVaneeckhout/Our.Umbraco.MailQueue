using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using UmbConstants = Umbraco.Cms.Core.Constants;

namespace Our.Umbraco.MailQueue.Tests.Infrastructure;

/// <summary>Who calls the API. <see cref="Callers" /> signs each of them in for real.</summary>
public enum Caller
{
    Anonymous,
    InvalidToken,
    InvalidCookie,

    /// <summary>
    ///     A logged-in website member with the role "admin", the one Umbraco's policy asks for. Umbraco gives
    ///     members no role claims itself, but a site's own login code can.
    /// </summary>
    WebsiteMember,

    EditorWithCookie,
    EditorWithToken,

    /// <summary>In a custom group that may enter every section, Settings included.</summary>
    AllSectionsWithCookie,
    AllSectionsWithToken,

    AdministratorWithCookie,
    AdministratorWithToken,
}

/// <summary>Creates users the way Umbraco does, and logs them in through Umbraco's own endpoints.</summary>
/// <remarks>Nothing about authentication is faked, because that is exactly what the tests are about.</remarks>
public static class Callers
{
    private const string ManagementApi = "/umbraco/management/api/v1/security/back-office";

    private static readonly string[] AllSections =
    [
        UmbConstants.Applications.Content,
        UmbConstants.Applications.Media,
        UmbConstants.Applications.Settings,
        UmbConstants.Applications.Users,
        UmbConstants.Applications.Members,
        UmbConstants.Applications.Packages,
        UmbConstants.Applications.Translation,
    ];

    private static readonly Dictionary<Caller, (string Name, string Value)> Headers = [];
    private static UmbracoSite? _site;

    /// <summary>A client that is logged in as the caller, and stays so for the rest of the run.</summary>
    public static async Task<HttpClient> CreateClientAsync(UmbracoSite site, Caller caller)
    {
        if (_site != site)
        {
            Headers.Clear();
            _site = site;
        }

        HttpClient client = site.CreateHttpsClient();
        if (caller == Caller.Anonymous)
        {
            return client;
        }

        if (Headers.TryGetValue(caller, out (string Name, string Value) header) is false)
        {
            Headers[caller] = header = await SignInAsync(site, caller);
        }

        client.DefaultRequestHeaders.Add(header.Name, header.Value);
        return client;
    }

    private static async Task<(string Name, string Value)> SignInAsync(UmbracoSite site, Caller caller) => caller switch
    {
        Caller.InvalidToken => ("Authorization", "Bearer not-a-token"),
        Caller.InvalidCookie => ("Cookie", "UMB_UCONTEXT=not-a-ticket"),
        Caller.WebsiteMember => ("Cookie", await SignInMemberAsync(site)),
        Caller.EditorWithCookie => ("Cookie", await SignInUserAsync(site, UmbConstants.Security.EditorGroupKey)),
        Caller.EditorWithToken => ("Authorization", await GetTokenAsync(site, UmbConstants.Security.EditorGroupKey)),
        Caller.AllSectionsWithCookie => ("Cookie", await SignInUserAsync(site, await CreateGroupAsync(site))),
        Caller.AllSectionsWithToken => ("Authorization", await GetTokenAsync(site, await CreateGroupAsync(site))),
        Caller.AdministratorWithCookie => ("Cookie", await SignInUserAsync(site, UmbConstants.Security.AdminGroupKey)),
        Caller.AdministratorWithToken => ("Authorization", await GetTokenAsync(site, UmbConstants.Security.AdminGroupKey)),
        _ => throw new ArgumentOutOfRangeException(nameof(caller)),
    };

    private static async Task<string> SignInUserAsync(UmbracoSite site, Guid groupKey)
    {
        IUser user = await CreateUserAsync(site, groupKey, UserKind.Default);

        using (IServiceScope scope = site.Services.CreateScope())
        {
            var token = await scope.ServiceProvider
                .GetRequiredService<ICoreBackOfficeUserManager>()
                .GeneratePasswordResetTokenAsync(user);
            var changed = await scope.ServiceProvider.GetRequiredService<IUserService>().ChangePasswordAsync(
                user.Key,
                new ChangeUserPasswordModel
                {
                    UserKey = user.Key,
                    NewPassword = TestSite.Password,
                    ResetPasswordToken = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token.Result!)),
                });
            Assert.IsTrue(changed.Success, $"Could not set a password: {changed.Status}");
        }

        using HttpClient client = site.CreateHttpsClient();
        using HttpResponseMessage response = await client.PostAsJsonAsync(
            $"{ManagementApi}/login",
            new { username = user.Username, password = TestSite.Password });
        Assert.IsTrue(response.IsSuccessStatusCode, $"Login failed: {response.StatusCode}");

        return ToCookieHeader(response.Headers.GetValues("Set-Cookie"));
    }

    private static async Task<string> GetTokenAsync(UmbracoSite site, Guid groupKey)
    {
        IUser user = await CreateUserAsync(site, groupKey, UserKind.Api);
        string clientId = $"umbraco-back-office-{Guid.NewGuid():N}";

        using (IServiceScope scope = site.Services.CreateScope())
        {
            var saved = await scope.ServiceProvider
                .GetRequiredService<IBackOfficeUserClientCredentialsManager>()
                .SaveAsync(user.Key, clientId, TestSite.Password);
            Assert.IsTrue(saved.Success, $"Could not save the client credentials: {saved.Result}");
        }

        using HttpClient client = site.CreateHttpsClient();
        using HttpResponseMessage response = await client.PostAsync(
            $"{ManagementApi}/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = clientId,
                ["client_secret"] = TestSite.Password,
            }));
        string json = await response.Content.ReadAsStringAsync();
        Assert.IsTrue(response.IsSuccessStatusCode, $"No token: {response.StatusCode}");

        return new AuthenticationHeaderValue(
            "Bearer",
            JsonDocument.Parse(json).RootElement.GetProperty("access_token").GetString()).ToString();
    }

    private static async Task<IUser> CreateUserAsync(UmbracoSite site, Guid groupKey, UserKind kind)
    {
        using IServiceScope scope = site.Services.CreateScope();
        string email = $"{Guid.NewGuid():N}@example.com";
        var created = await scope.ServiceProvider.GetRequiredService<IUserService>().CreateAsync(
            UmbConstants.Security.SuperUserKey,
            new UserCreateModel
            {
                Email = email,
                UserName = email,
                Name = "Test user",
                Kind = kind,
                UserGroupKeys = new HashSet<Guid> { groupKey },
            },
            approveUser: true);
        Assert.IsTrue(created.Success, $"Could not create a user: {created.Status}");
        return created.Result.CreatedUser!;
    }

    private static async Task<Guid> CreateGroupAsync(UmbracoSite site)
    {
        string alias = $"allSections{Guid.NewGuid():N}";
        var group = new UserGroup(site.Services.GetRequiredService<IShortStringHelper>())
        {
            Name = alias,
            Alias = alias,
            HasAccessToAllLanguages = true,
        };
        foreach (string section in AllSections)
        {
            group.AddAllowedSection(section);
        }

        var created = await site.Services.GetRequiredService<IUserGroupService>()
            .CreateAsync(group, UmbConstants.Security.SuperUserKey);
        Assert.IsTrue(created.Success, $"Could not create a user group: {created.Status}");
        return created.Result.Key;
    }

    /// <summary>
    ///     The cookie Umbraco gives a member, encrypted by the site itself. The member is not saved:
    ///     on SQLite, what Umbraco does in the background after that can break creating a user.
    /// </summary>
    private static async Task<string> SignInMemberAsync(UmbracoSite site)
    {
        using IServiceScope scope = site.Services.CreateScope();
        var member = MemberIdentityUser.CreateNew(
            "member@example.com",
            "member@example.com",
            UmbConstants.Security.DefaultMemberTypeAlias,
            isApproved: true,
            "Test member");
        member.Id = "12345";
        member.SecurityStamp = Guid.NewGuid().ToString();

        ClaimsPrincipal principal = await scope.ServiceProvider
            .GetRequiredService<IUserClaimsPrincipalFactory<MemberIdentityUser>>()
            .CreateAsync(member);
        ((ClaimsIdentity)principal.Identity!).AddClaim(new Claim(ClaimTypes.Role, UmbConstants.Security.AdminGroupAlias));

        CookieAuthenticationOptions options = scope.ServiceProvider
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var properties = new AuthenticationProperties
        {
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1),
        };
        var ticket = new AuthenticationTicket(principal, properties, IdentityConstants.ApplicationScheme);
        return $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}";
    }

    private static string ToCookieHeader(IEnumerable<string?> setCookies) =>
        string.Join("; ", setCookies.Select(cookie => cookie!.Split(';')[0]).Where(cookie => cookie.EndsWith('=') is false));
}
