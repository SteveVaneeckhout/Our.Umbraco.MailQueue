# Mail Queue for Umbraco

[![NuGet](https://img.shields.io/nuget/v/Our.Umbraco.MailQueue?logo=nuget)](https://www.nuget.org/packages/Our.Umbraco.MailQueue)
[![Downloads](https://img.shields.io/nuget/dt/Our.Umbraco.MailQueue?logo=nuget)](https://www.nuget.org/packages/Our.Umbraco.MailQueue)
[![Umbraco 19](https://img.shields.io/badge/Umbraco-17%20LTS-3544B1?logo=umbraco)](https://umbraco.com)
[![MIT](https://img.shields.io/badge/license-MIT-green)](https://github.com/SteveVaneeckhout/Our.Umbraco.MailQueue/blob/main/LICENSE)

**Your mail server was down for an hour. Nobody lost an email.**

When Umbraco cannot reach the mail server, it logs an error and the email is gone. With this package,
every email is stored in the database first and sent in the background. If that fails, it is tried
again until the mail server accepts it.

![The Mail Queue dashboard with the number of waiting, failed, expired and sent emails, above a table of emails](https://raw.githubusercontent.com/SteveVaneeckhout/Our.Umbraco.MailQueue/main/docs/img/dashboard.png)

It works for everything that is sent through Umbraco's `IEmailSender`: password resets, user invites,
content notifications, and the emails of your own code. There is nothing to change in that code.

## Install

```bash
dotnet add package Our.Umbraco.MailQueue
```

On Umbraco 17, ask for that line explicitly. A plain install picks the newest version, which targets
Umbraco 19:

```bash
dotnet add package Our.Umbraco.MailQueue --version "17.*"
```

| Umbraco | .NET | Package | Branch |
| --- | --- | --- | --- |
| 19 | 11 | 19.x | [`main`](https://github.com/SteveVaneeckhout/Our.Umbraco.MailQueue/tree/main) |
| 17 LTS (17.7 or later) | 10 | 17.x | [`v17/main`](https://github.com/SteveVaneeckhout/Our.Umbraco.MailQueue/tree/v17/main) |

SQL Server and SQLite are supported. The two tables are created when the site starts. The package uses
Entity Framework Core only, so it is ready for Umbraco 21, which removes NPoco.

## Before you install

- **Your code no longer sees SMTP errors.** `SendAsync` returns when the email is stored, not when it is
  sent. A `try`/`catch` around it that tells a visitor "sending failed" will not run anymore.
- **Administrators can read every email in the dashboard**, including the links in password resets and
  invites, and codes that are sent by email. Emails are stored unencrypted, so anybody with access to
  the database or its backups can read them too. By default they are deleted as soon as they are sent.
- **"Sent" means the mail server accepted the email.** If it bounces later, the package cannot know.
- **An email can arrive twice** in one rare case: when the site is killed after the mail server accepted
  the email, but before that was recorded.

## Configuration

Everything is optional. These are the defaults:

```json
{
  "MailQueue": {
    "Enabled": true,
    "SentRetentionDays": null,
    "RetryInitialDelay": "00:01:00",
    "RetryMaxDelay": "01:00:00",
    "GiveUpAfter": null
  }
}
```

| Setting | Meaning |
| --- | --- |
| `Enabled` | `false` sends new emails directly, as without the package. Emails already in the queue are still delivered. |
| `SentRetentionDays` | How many days an email is kept after it was sent, to troubleshoot later. **Not set: it is deleted as soon as it is sent.** |
| `RetryInitialDelay` | The wait after the first failed attempt. It doubles after every further one. |
| `RetryMaxDelay` | The longest wait between two attempts. |
| `GiveUpAfter` | How long an email is retried, for example `"3.00:00:00"` for three days. Not set: for as long as it takes. |

The history setting also applies to emails that were sent before you changed it. Remove it, and the
existing history is deleted within the hour.

## What happens when sending fails

| What went wrong | What happens |
| --- | --- |
| The mail server cannot be reached, or refuses the login | Every email waits. The server is tried again after 1 minute, then 2, then 4, and then every 5 minutes. |
| The mail server says "not now" for one email, such as a full mailbox | That email is tried again after 1 minute, doubling to once an hour. Others are not held back. |
| The mail server refuses the address or the message for good | **Failed.** It is not tried again, unless you ask for it. |
| The address is not an email address at all | **Failed**, without bothering the mail server. |
| The link in the email is no longer valid by the time it could be sent | **Expired.** It is never sent. Umbraco sets this for password resets and invites. |

Failed and expired emails stay in the list until an administrator deletes them.

## The dashboard

**Settings → Mail Queue**, for members of the Administrators group only. It shows what is waiting, what
failed and why, and the history if you keep one. You can read an email, send it again and delete it.
The preview cannot run scripts, load remote images or follow links.

The same rule applies to the API behind it: every endpoint answers 401 when you are not logged in to the
backoffice, and 403 when you are not an administrator.

## Good to know

- **Database scopes.** An email that you send inside an Umbraco scope is stored as soon as that scope
  ends, or after 5 seconds. Also when it is rolled back. Umbraco does not hold an email back for that either.
- **SQLite.** Umbraco's password reset can hang, for 30 seconds or longer, when something else writes to
  the database at that moment. That happens without this package as well. The email still arrives.
  SQL Server does not have this problem.
- **Load balancing.** Every server can send from the shared queue. No two send the same email.
- **If the queue itself fails**, for example because its tables could not be created, emails are sent
  directly, as without the package.
- **Your own `IEmailSender`** still does the sending, as long as it is registered first:

  ```csharp
  [ComposeBefore(typeof(MailQueueComposer))]
  public class MyEmailComposer : IComposer
  ```

  The dashboard shows a warning when something else has replaced the queue.
- **Uninstalling** leaves the tables `mailQueueEmailHistory`, `mailQueueEmailAttachment` and
  `mailQueueMigrationsHistory` in the database. Check that nothing is waiting, then drop them.

## License

[MIT](https://github.com/SteveVaneeckhout/Our.Umbraco.MailQueue/blob/main/LICENSE)
