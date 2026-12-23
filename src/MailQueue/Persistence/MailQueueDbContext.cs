using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Our.Umbraco.MailQueue.Persistence;

/// <summary>The package's two tables, inside Umbraco's own database.</summary>
/// <remarks>
///     Used through Umbraco's EF Core scopes. The derived contexts in <c>ProviderDbContexts.cs</c> exist
///     only because SQL Server and SQLite each need their own migrations.
/// </remarks>
public class MailQueueDbContext : DbContext
{
    public const string EmailTable = "mailQueueEmailHistory";
    public const string AttachmentTable = "mailQueueEmailAttachment";

    public MailQueueDbContext(DbContextOptions<MailQueueDbContext> options)
        : base(options)
    {
    }

    protected MailQueueDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<StoredEmail> Emails => Set<StoredEmail>();

    public DbSet<StoredEmailAttachment> Attachments => Set<StoredEmailAttachment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StoredEmail>(email =>
        {
            email.ToTable(EmailTable);
            email.HasKey(x => x.Id);
            email.HasMany(x => x.Attachments).WithOne().HasForeignKey(x => x.EmailId).OnDelete(DeleteBehavior.Cascade);

            // What the worker asks for every time, and what the history clean-up asks for every hour.
            email.HasIndex(x => new { x.Status, x.NextAttemptUtc });
            email.HasIndex(x => new { x.Status, x.SentUtc });
        });

        modelBuilder.Entity<StoredEmailAttachment>(attachment =>
        {
            attachment.ToTable(AttachmentTable);
            attachment.HasKey(x => x.Id);
        });
    }

    /// <summary>Databases do not store the kind, and a date without one is sent to the browser as local time.</summary>
    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
