using System.Linq.Expressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Umbraco.Cms.Persistence.EFCore.Scoping;

namespace Our.Umbraco.MailQueue.Persistence;

/// <inheritdoc />
/// <remarks>
///     <b>A transaction that writes must start with the write.</b> On SQLite, one that has read cannot
///     write anymore once another connection has written: it waits 30 seconds for a lock it can never
///     get, and then fails with "database is locked". That is why nothing in here may be called inside
///     somebody else's scope either.
/// </remarks>
public sealed class EmailStore : IEmailStore
{
    /// <summary>
    ///     Longer than any delivery can take: MailKit gives up on each network operation after 2 minutes.
    ///     It only runs out when a server died halfway, and then another one takes over.
    /// </summary>
    internal static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(15);

    private const int MaxAttempts = 10;

    private readonly IEFCoreScopeProvider<MailQueueDbContext> _scopeProvider;
    private readonly TimeProvider _timeProvider;

    public EmailStore(IEFCoreScopeProvider<MailQueueDbContext> scopeProvider, TimeProvider timeProvider)
    {
        _scopeProvider = scopeProvider;
        _timeProvider = timeProvider;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    /// <inheritdoc />
    public Task AddAsync(StoredEmail email) => ExecuteAsync(db =>
    {
        db.Emails.Add(email);
        return db.SaveChangesAsync();
    });

    /// <inheritdoc />
    public Task<int> ExpireOverdueAsync() => ExecuteAsync(db =>
    {
        DateTime now = UtcNow;
        return db.Emails
            .Where(IsWaitingUnleased(now))
            .Where(email => email.ExpiresUtc != null && email.ExpiresUtc <= now)
            .ExecuteUpdateAsync(set => set.SetProperty(email => email.Status, StoredEmailStatus.Expired));
    });

    /// <inheritdoc />
    public async Task<StoredEmail?> ClaimNextDueAsync()
    {
        while (true)
        {
            // Two transactions on purpose, see the remarks on the class.
            long? id = await ExecuteAsync(db => Due(db, UtcNow)
                .OrderBy(email => email.NextAttemptUtc)
                .ThenBy(email => email.Id)
                .Select(email => (long?)email.Id)
                .FirstOrDefaultAsync());
            if (id is null)
            {
                return null;
            }

            if (await ClaimAsync(id.Value) is { } claimed)
            {
                return claimed;
            }

            // Another server was faster, or an administrator deleted it. Look for the next one.
        }
    }

    /// <inheritdoc />
    public Task<DateTime?> GetNextDueUtcAsync() => ExecuteAsync(db => db.Emails
        .Where(IsWaitingUnleased(UtcNow))
        .MinAsync(email => (DateTime?)email.NextAttemptUtc));

    /// <inheritdoc />
    public Task MarkSentAsync(StoredEmail email, bool keepHistory) => ExecuteAsync(async db =>
    {
        DateTime now = UtcNow;
        IQueryable<StoredEmail> leased = Leased(db, email);

        return keepHistory
            ? await leased.ExecuteUpdateAsync(set => set
                .SetProperty(row => row.Status, StoredEmailStatus.Sent)
                .SetProperty(row => row.SentUtc, now)
                .SetProperty(row => row.LastError, (string?)null)
                .SetProperty(row => row.LeaseId, (Guid?)null)
                .SetProperty(row => row.LeasedUntilUtc, (DateTime?)null))
            : await DeleteWithAttachmentsAsync(db, leased);
    });

    /// <inheritdoc />
    public Task MarkForRetryAsync(StoredEmail email, string error, DateTime nextAttemptUtc) => ExecuteAsync(db =>
        Leased(db, email).ExecuteUpdateAsync(set => set
            .SetProperty(row => row.NextAttemptUtc, nextAttemptUtc)
            .SetProperty(row => row.LastError, error)
            .SetProperty(row => row.LeaseId, (Guid?)null)
            .SetProperty(row => row.LeasedUntilUtc, (DateTime?)null)));

    /// <inheritdoc />
    public Task MarkUndeliverableAsync(StoredEmail email, StoredEmailStatus status, string? error) => ExecuteAsync(db =>
        Leased(db, email).ExecuteUpdateAsync(set => set
            .SetProperty(row => row.Status, status)
            .SetProperty(row => row.LastError, error)
            .SetProperty(row => row.LeaseId, (Guid?)null)
            .SetProperty(row => row.LeasedUntilUtc, (DateTime?)null)));

    /// <inheritdoc />
    public Task<int> DeleteSentAsync(DateTime sentBeforeUtc) => ExecuteAsync(db => DeleteWithAttachmentsAsync(
        db,
        db.Emails.Where(email => email.Status == StoredEmailStatus.Sent && email.SentUtc < sentBeforeUtc)));

    /// <inheritdoc />
    public Task<(IReadOnlyList<StoredEmail> Items, long Total)> GetPageAsync(EmailFilter filter, int skip, int take) =>
        ExecuteAsync(async db =>
        {
            IQueryable<StoredEmail> matches = db.Emails.AsNoTracking().Where(Matches(filter, UtcNow));

            long total = await matches.LongCountAsync();
            List<StoredEmail> items = await matches
                .OrderByDescending(email => email.CreatedUtc)
                .ThenByDescending(email => email.Id)
                .Skip(skip)
                .Take(take)
                .Select(email => new StoredEmail
                {
                    // Spelled out so the body, which can be large, is never read for a list.
                    Id = email.Id,
                    Status = email.Status,
                    EmailType = email.EmailType,
                    ToAddresses = email.ToAddresses,
                    Subject = email.Subject,
                    CreatedUtc = email.CreatedUtc,
                    NextAttemptUtc = email.NextAttemptUtc,
                    Attempts = email.Attempts,
                    LastError = email.LastError,
                    SentUtc = email.SentUtc,
                    LeasedUntilUtc = email.LeasedUntilUtc,
                })
                .ToListAsync();

            return ((IReadOnlyList<StoredEmail>)items, total);
        });

    /// <inheritdoc />
    public Task<StoredEmail?> GetAsync(long id) => ExecuteAsync(async db =>
    {
        StoredEmail? email = await db.Emails.AsNoTracking().FirstOrDefaultAsync(row => row.Id == id);
        if (email is not null)
        {
            email.Attachments = await db.Attachments
                .AsNoTracking()
                .Where(attachment => attachment.EmailId == id)
                .OrderBy(attachment => attachment.Id)
                .Select(attachment => new StoredEmailAttachment
                {
                    Id = attachment.Id,
                    FileName = attachment.FileName,
                    Size = attachment.Size,
                })
                .ToListAsync();
        }

        return email;
    });

    /// <inheritdoc />
    public Task<EmailActionResult> RetryAsync(long id) => ExecuteAsync(async db =>
    {
        DateTime now = UtcNow;
        int updated = await db.Emails
            .Where(email => email.Id == id && (email.Status == StoredEmailStatus.Waiting || email.Status == StoredEmailStatus.Failed))
            .Where(IsUnleased(now))
            .Where(email => email.ExpiresUtc == null || email.ExpiresUtc > now)
            .ExecuteUpdateAsync(set => set
                .SetProperty(email => email.Status, StoredEmailStatus.Waiting)
                .SetProperty(email => email.NextAttemptUtc, now));

        return await ToResultAsync(db, id, updated);
    });

    /// <inheritdoc />
    public Task<EmailActionResult> DeleteAsync(long id) => ExecuteAsync(async db =>
    {
        int deleted = await DeleteWithAttachmentsAsync(
            db,
            db.Emails.Where(email => email.Id == id).Where(IsUnleased(UtcNow)));

        return await ToResultAsync(db, id, deleted);
    });

    /// <inheritdoc />
    public Task<EmailCounts> GetCountsAsync() => ExecuteAsync(async db =>
    {
        DateTime now = UtcNow;
        Dictionary<StoredEmailStatus, long> byStatus = await db.Emails
            .GroupBy(email => email.Status)
            .Select(group => new { group.Key, Count = group.LongCount() })
            .ToDictionaryAsync(group => group.Key, group => group.Count);
        long sending = await db.Emails.LongCountAsync(Matches(EmailFilter.Sending, now));

        return new EmailCounts(
            Math.Max(0, byStatus.GetValueOrDefault(StoredEmailStatus.Waiting) - sending),
            sending,
            byStatus.GetValueOrDefault(StoredEmailStatus.Sent),
            byStatus.GetValueOrDefault(StoredEmailStatus.Failed),
            byStatus.GetValueOrDefault(StoredEmailStatus.Expired));
    });

    private static Expression<Func<StoredEmail, bool>> IsUnleased(DateTime now) =>
        email => email.LeasedUntilUtc == null || email.LeasedUntilUtc <= now;

    private static Expression<Func<StoredEmail, bool>> IsWaitingUnleased(DateTime now) =>
        email => email.Status == StoredEmailStatus.Waiting
                 && (email.LeasedUntilUtc == null || email.LeasedUntilUtc <= now);

    private static Expression<Func<StoredEmail, bool>> Matches(EmailFilter filter, DateTime now) => filter switch
    {
        EmailFilter.Waiting => IsWaitingUnleased(now),
        EmailFilter.Sending => email => email.Status == StoredEmailStatus.Waiting && email.LeasedUntilUtc > now,
        EmailFilter.Sent => email => email.Status == StoredEmailStatus.Sent,
        EmailFilter.Failed => email => email.Status == StoredEmailStatus.Failed,
        EmailFilter.Expired => email => email.Status == StoredEmailStatus.Expired,
        _ => _ => true,
    };

    private static IQueryable<StoredEmail> Due(MailQueueDbContext db, DateTime now) =>
        db.Emails.Where(IsWaitingUnleased(now)).Where(email => email.NextAttemptUtc <= now);

    /// <summary>The row, but only while this very attempt still holds the lease.</summary>
    private static IQueryable<StoredEmail> Leased(MailQueueDbContext db, StoredEmail email) =>
        db.Emails.Where(row => row.Id == email.Id && row.LeaseId == email.LeaseId);

    /// <summary>
    ///     Deletes attachments by hand. The foreign key cascades too, but SQLite only enforces it when the
    ///     site's connection string says <c>Foreign Keys=True</c>.
    /// </summary>
    private static async Task<int> DeleteWithAttachmentsAsync(MailQueueDbContext db, IQueryable<StoredEmail> emails)
    {
        await db.Attachments
            .Where(attachment => emails.Any(email => email.Id == attachment.EmailId))
            .ExecuteDeleteAsync();
        return await emails.ExecuteDeleteAsync();
    }

    private static async Task<EmailActionResult> ToResultAsync(MailQueueDbContext db, long id, int affected)
    {
        if (affected > 0)
        {
            return EmailActionResult.Done;
        }

        return await db.Emails.AnyAsync(email => email.Id == id)
            ? EmailActionResult.NotAllowed
            : EmailActionResult.NotFound;
    }

    /// <summary>
    ///     Leases the email. The update repeats every condition, so of two servers that found the same
    ///     email only one changes the row.
    /// </summary>
    private Task<StoredEmail?> ClaimAsync(long id) => ExecuteAsync(async db =>
    {
        DateTime now = UtcNow;
        var leaseId = Guid.NewGuid();
        int updated = await Due(db, now)
            .Where(email => email.Id == id)
            .ExecuteUpdateAsync(set => set
                .SetProperty(email => email.LeaseId, leaseId)
                .SetProperty(email => email.LeasedUntilUtc, now + LeaseDuration)
                .SetProperty(email => email.LastAttemptUtc, now)
                .SetProperty(email => email.Attempts, email => email.Attempts + 1));

        return updated == 0
            ? null
            : await db.Emails
                .AsNoTracking()
                .Include(email => email.Attachments)
                .FirstOrDefaultAsync(email => email.LeaseId == leaseId);
    });

    /// <summary>
    ///     Runs the action in a transaction of its own. When SQL Server ends that because of a deadlock, it
    ///     has changed nothing, so it simply runs again. With several workers, deadlocks do happen: one reads
    ///     an index and then the row, while another deletes the row and then its place in the index.
    /// </summary>
    private async Task<T> ExecuteAsync<T>(Func<MailQueueDbContext, Task<T>> action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                using var scope = _scopeProvider.CreateScope();
                T result = await scope.ExecuteWithContextAsync(action);
                scope.Complete();
                return result;
            }
            catch (Exception exception) when (attempt < MaxAttempts && IsDeadlock(exception))
            {
                // Not all at the same moment again.
                await Task.Delay(Random.Shared.Next(10, 50) * attempt);
            }
        }
    }

    /// <summary>EF Core wraps the exception when it was saving changes.</summary>
    private static bool IsDeadlock(Exception? exception) =>
        exception is not null && (exception is SqlException { Number: 1205 } || IsDeadlock(exception.InnerException));
}
