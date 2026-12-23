using System.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Our.Umbraco.MailQueue.Configuration;
using Our.Umbraco.MailQueue.Delivery;
using Our.Umbraco.MailQueue.Persistence;
using Our.Umbraco.MailQueue.Testing;
using Umbraco.Cms.Infrastructure.BackgroundJobs;

namespace Our.Umbraco.MailQueue.Tests.Infrastructure;

/// <summary>
///     The real <c>src/Cms</c> site, freshly installed in its own directory and database, sending to a
///     mail server the test controls.
/// </summary>
public sealed class UmbracoSite : WebApplicationFactory<Program>
{
    private readonly TestDatabase _database;
    private readonly string _directory;

    public UmbracoSite(string directory, TestDatabase database, FakeSmtpServer smtp)
    {
        _directory = directory;
        _database = database;
        Smtp = smtp;
    }

    public FakeSmtpServer Smtp { get; }

    public IEmailStore Store => Services.GetRequiredService<IEmailStore>();

    /// <summary>The first access boots Umbraco, and returns once the package has its tables.</summary>
    public async Task<UmbracoSite> StartAsync()
    {
        MailQueueState state = Services.GetRequiredService<MailQueueState>();
        await WaitAsync(() => Task.FromResult(state.IsReady), "the Mail Queue tables", TimeSpan.FromSeconds(60));
        return this;
    }

    public HttpClient CreateHttpsClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
    });

    /// <summary>Changes a package setting on the running site. Null removes it.</summary>
    public void Configure(string key, string? value)
    {
        Services.GetRequiredService<IConfiguration>()[$"{MailQueueOptions.SectionName}:{key}"] = value;
        Services.GetRequiredService<IOptionsMonitorCache<MailQueueOptions>>().Clear();
    }

    public static async Task WaitAsync(Func<Task<bool>> condition, string what, TimeSpan? timeout = null)
    {
        var watch = Stopwatch.StartNew();
        while (await condition() is false)
        {
            if (watch.Elapsed > (timeout ?? TimeSpan.FromSeconds(15)))
            {
                Assert.Fail($"Timed out waiting for {what}.");
            }

            await Task.Delay(50);
        }
    }

    /// <summary>One of them sends telemetry, and the others only add noise in the minute after an installation.</summary>
    private static void RemoveUmbracoBackgroundJobs(IServiceCollection services)
    {
        ServiceDescriptor[] jobs = services
            .Where(service => service.IsKeyedService is false)
            .Where(service => (service.ServiceType == typeof(IRecurringBackgroundJob)
                               && service.ImplementationType?.Assembly != typeof(MailQueueState).Assembly)
                              || service.ImplementationType == typeof(DistributedBackgroundJobHostedService))
            .ToArray();
        foreach (ServiceDescriptor job in jobs)
        {
            services.Remove(job);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Development, because static web assets only load there. Nothing from src/Cms/appsettings.json
        // applies: the content root is the test's own directory.
        builder.UseEnvironment("Development");
        builder.UseContentRoot(_directory);
        builder.ConfigureTestServices(RemoveUmbracoBackgroundJobs);

        foreach ((string key, string value) in new Dictionary<string, string>
        {
            ["ConnectionStrings:umbracoDbDSN"] = _database.ConnectionString,
            ["ConnectionStrings:umbracoDbDSN_ProviderName"] = _database.ProviderName,
            ["Umbraco:CMS:Global:UseHttps"] = "true",
            ["Umbraco:CMS:Global:Id"] = Guid.NewGuid().ToString(),
            ["Umbraco:CMS:Global:Smtp:From"] = "site@example.com",
            ["Umbraco:CMS:Global:Smtp:Host"] = "127.0.0.1",
            ["Umbraco:CMS:Global:Smtp:Port"] = Smtp.Port.ToString(),
            ["Umbraco:CMS:Global:Smtp:SecureSocketOptions"] = "None",
            ["Umbraco:CMS:WebRouting:UmbracoApplicationUrl"] = "https://localhost/",
            ["Umbraco:CMS:Unattended:InstallUnattended"] = "true",
            ["Umbraco:CMS:Unattended:UnattendedUserName"] = "Admin",
            ["Umbraco:CMS:Unattended:UnattendedUserEmail"] = "admin@example.com",
            ["Umbraco:CMS:Unattended:UnattendedUserPassword"] = TestSite.Password,
            ["Umbraco:CMS:Unattended:UnattendedTelemetryLevel"] = "Minimal",
            ["Umbraco:CMS:ModelsBuilder:ModelsMode"] = "Nothing",
            ["Umbraco:CMS:Security:AllowPasswordReset"] = "true",
            ["Umbraco:CMS:HealthChecks:Notification:Enabled"] = "false",
            ["Serilog:MinimumLevel:Default"] = "Information",
            ["MailQueue:RetryInitialDelay"] = "00:00:00.200",
            ["MailQueue:RetryMaxDelay"] = "00:00:00.500",
        })
        {
            builder.UseSetting(key, value);
        }
    }
}
