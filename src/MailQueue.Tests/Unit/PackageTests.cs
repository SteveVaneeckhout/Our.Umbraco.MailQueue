using Microsoft.Extensions.DependencyInjection;
using Our.Umbraco.MailQueue.Composers;
using Our.Umbraco.MailQueue.Sending;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.Email;

namespace Our.Umbraco.MailQueue.Tests.Unit;

[TestClass]
public class PackageTests
{
    /// <summary>
    ///     A site with an older EF Core than this cannot load the package, and NuGet does not warn about it.
    ///     Only raise this together with the oldest supported Umbraco version, to what that one comes with.
    /// </summary>
    [TestMethod]
    public void The_package_is_compiled_against_the_EF_Core_of_the_oldest_supported_Umbraco()
    {
        Version[] versions = typeof(MailQueueComposer).Assembly.GetReferencedAssemblies()
            .Where(reference => reference.Name!.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal))
            .Select(reference => reference.Version!)
            .Distinct()
            .ToArray();

        CollectionAssert.AreEqual(new[] { new Version("10.0.14.0") }, versions);
    }

    /// <summary>Umbraco 21 removes NPoco. The package must not need it.</summary>
    [TestMethod]
    public void The_package_does_not_use_npoco() => Assert.IsFalse(
        typeof(MailQueueComposer).Assembly.GetReferencedAssemblies().Any(assembly =>
            assembly.Name!.Contains("NPoco", StringComparison.OrdinalIgnoreCase)));

    [TestMethod]
    [DataRow(ServiceLifetime.Singleton)]
    [DataRow(ServiceLifetime.Scoped)]
    [DataRow(ServiceLifetime.Transient)]
    public void The_original_sender_keeps_its_lifetime(ServiceLifetime lifetime)
    {
        IServiceCollection services = new ServiceCollection();
        services.Add(ServiceDescriptor.Describe(typeof(IEmailSender), typeof(CustomSender), lifetime));

        MailQueueComposer.WrapEmailSender(services);

        ServiceDescriptor moved = services.Single(service => service.IsKeyedService);
        Assert.AreEqual(lifetime, moved.Lifetime);
        Assert.AreEqual(
            typeof(QueuedEmailSender),
            services.Single(service => service.ServiceType == typeof(IEmailSender) && service.IsKeyedService is false)
                .ImplementationType);
        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        Assert.IsInstanceOfType<CustomSender>(
            scope.ServiceProvider.GetRequiredKeyedService<IEmailSender>(OriginalEmailSender.ServiceKey));
    }

    [TestMethod]
    public void An_original_sender_from_a_factory_or_an_instance_is_kept()
    {
        var sender = new CustomSender();

        foreach (ServiceDescriptor descriptor in new[]
        {
            ServiceDescriptor.Singleton<IEmailSender>(sender),
            ServiceDescriptor.Singleton<IEmailSender>(_ => sender),
        })
        {
            IServiceCollection services = new ServiceCollection();
            services.Add(descriptor);
            MailQueueComposer.WrapEmailSender(services);
            using ServiceProvider provider = services.BuildServiceProvider();

            Assert.AreSame(sender, provider.GetRequiredKeyedService<IEmailSender>(OriginalEmailSender.ServiceKey));
        }
    }

    private sealed class CustomSender : IEmailSender
    {
        public Task SendAsync(EmailMessage message, string emailType, bool enableNotification, TimeSpan? expires) =>
            Task.CompletedTask;

        public Task SendAsync(EmailMessage message, string emailType) => Task.CompletedTask;

        public Task SendAsync(EmailMessage message, string emailType, bool enableNotification) => Task.CompletedTask;

        public bool CanSendRequiredEmail() => true;
    }
}
