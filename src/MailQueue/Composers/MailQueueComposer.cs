using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Our.Umbraco.MailQueue.Configuration;
using Our.Umbraco.MailQueue.Delivery;
using Our.Umbraco.MailQueue.Jobs;
using Our.Umbraco.MailQueue.Persistence;
using Our.Umbraco.MailQueue.Sending;
using Umbraco.Cms.Api.Common.OpenApi;
using Umbraco.Cms.Api.Management.OpenApi;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Extensions;
using UmbConstants = Umbraco.Cms.Core.Constants;

namespace Our.Umbraco.MailQueue.Composers;

/// <summary>Wires up the package.</summary>
/// <remarks>
///     A composer that registers its own <see cref="IEmailSender" /> must run before this one, or it
///     replaces the queue instead of being wrapped by it:
///     <c>[ComposeBefore(typeof(MailQueueComposer))]</c>.
/// </remarks>
public class MailQueueComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<MailQueueOptions>()
            .Bind(builder.Config.GetSection(MailQueueOptions.SectionName));
        builder.Services.TryAddSingleton(TimeProvider.System);

        RegisterPersistence(builder);
        RegisterDelivery(builder);
        WrapEmailSender(builder.Services);
        RegisterOpenApiDocument(builder);
    }

    private static void RegisterPersistence(IUmbracoBuilder builder)
    {
        builder.Services.AddUmbracoDbContext<MailQueueDbContext>(
            (IServiceProvider provider, DbContextOptionsBuilder options, string? _, string? _) =>
                options.UseUmbracoDatabaseProvider(provider),
            shareUmbracoConnection: true);

        builder.Services.AddSingleton<IEmailStore, EmailStore>();
        builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, MailQueueSchemaMigrator>();
    }

    /// <summary>All singletons: the worker and the recurring job are, and none of these hold request state.</summary>
    private static void RegisterDelivery(IUmbracoBuilder builder)
    {
        builder.Services.AddSingleton<MailQueueState>();
        builder.Services.AddSingleton<WorkSignal>();
        builder.Services.AddSingleton<QueuePause>();
        builder.Services.AddSingleton<AfterCommit>();
        builder.Services.AddSingleton<DeliveryFailureClassifier>();
        builder.Services.AddSingleton<EmailDeliveryService>();
        builder.Services.AddHostedService<MailQueueWorker>();
        builder.Services.AddRecurringBackgroundJob<HistoryCleanupJob>();
    }

    /// <summary>
    ///     Moves the registered <see cref="IEmailSender" /> to a key of our own, with its lifetime intact,
    ///     and puts the queue in its place.
    /// </summary>
    internal static void WrapEmailSender(IServiceCollection services)
    {
        ServiceDescriptor original = services.Last(service =>
            service.ServiceType == typeof(IEmailSender) && service.IsKeyedService is false);

        services.Add(ServiceDescriptor.DescribeKeyed(
            typeof(IEmailSender),
            OriginalEmailSender.ServiceKey,
            (provider, _) => original.ImplementationInstance
                             ?? original.ImplementationFactory?.Invoke(provider)
                             ?? ActivatorUtilities.CreateInstance(provider, original.ImplementationType!),
            original.Lifetime));
        services.AddSingleton<OriginalEmailSender>();
        services.AddUnique<IEmailSender, QueuedEmailSender>();
    }

    private static void RegisterOpenApiDocument(IUmbracoBuilder builder) =>
        builder.AddBackOfficeOpenApiDocument(
            Constants.ApiName,
            document => document
                .WithTitle("Mail Queue Backoffice API")
                .WithBackOfficeAuthentication()
                .WithJsonOptions(UmbConstants.JsonOptionsNames.BackOffice)
                .ConfigureOpenApiOptions(options =>
                    options.AddDocumentTransformer((doc, _, _) =>
                    {
                        doc.Info.Version = "1.0";
                        return Task.CompletedTask;
                    })));
}
