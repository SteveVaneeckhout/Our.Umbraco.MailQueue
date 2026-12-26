# AGENTS.md

Notes for anyone - human or otherwise - working in this repository. Everything here was paid for once
already.

## What this is

`Our.Umbraco.MailQueue`: an Umbraco 19 package that stores every email before it is sent, and retries it
until the mail server accepts it. Published to NuGet, so the public surface and the README are part of
the product.

```
src/Cms/             the Umbraco host. A development harness, never shipped.
src/MailQueue/       the package
  Sending/           QueuedEmailSender, which replaces IEmailSender, and the original one it wraps
  Delivery/          the worker, and what to do when sending fails
  Persistence/       EF Core: contexts, migrations, EmailStore
  Controllers/       the backoffice API
  Client/            TypeScript + Vite source of the dashboard. src/api is generated.
  wwwroot/           Vite output (generated, NOT committed)
src/MailQueue.Tests/ MSTest: unit tests, and integration tests against the real src/Cms
scripts/             a fake mail server
```

## Branches

`main` follows the latest Umbraco, `v17/main` is the Umbraco 17 LTS. The package major matches the
Umbraco major.

- Work on the older line in its own worktree: `git worktree add ../Our.Umbraco.MailQueue-v17 v17/main`.
  Both use port 44366, so only one site runs at a time.
- Cherry-pick a fix from one line to the other. Never merge them: the port would come along.
- **Migrations are never cherry-picked.** Generate them on each line, with that line's `dotnet-ef`.
- **Release `main` first.** `dotnet add package` takes the highest version, so an older line must never
  be the highest one on NuGet. Publish its GitHub Release with *Set as latest release* unticked.
- **Check the Umbraco badge at the top of `README.md` before publishing a release.** It must name the
  Umbraco major that line targets. The README is packed into the NuGet package, and nuget.org and the
  Umbraco Marketplace show that packed copy, not the one on GitHub: a badge fixed after the release
  stays wrong there until the next one. TrueCopy 19.0.0 and 19.1.0 shipped with an Umbraco 18 badge.

## Running it

```bash
dotnet run --project src/Cms
dotnet run scripts/fake-smtp.cs      # in another terminal; leave it out to try an outage
```

Backoffice at https://localhost:44366/umbraco, user `hello@example.com`, password in
`src/Cms/appsettings.json`. It is a throwaway local site, so that password is public on purpose.
https://localhost:44366/dev/send puts an email in the queue.

A running site keeps the package DLL open. Stop it before you build.

## Build, test, format

```bash
dotnet build Our.Umbraco.MailQueue.slnx -p:BuildClient=false
dotnet test --solution Our.Umbraco.MailQueue.slnx --no-build
dotnet format Our.Umbraco.MailQueue.slnx --verify-no-changes
```

- **Test on both databases.** They fail differently, and most of the hard problems were SQLite's. Set
  `MAILQUEUE_TEST_DATABASE=sqlserver` for the second run. It uses LocalDB, or the server in
  `MAILQUEUE_TEST_SQLSERVER`, and creates and drops its own database.
- Each run installs Umbraco in its own temp directory, so runs can go side by side.
- The client: `npm install` and `npm run build` in `src/MailQueue/Client`. MSBuild only does that when
  the bundle is missing, and otherwise reuses an old one.
- After changing the API: run the site, then `npm run generate-client`.
- Bump the version in `Client/public/umbraco-package.json` when the client changes. It is the cache key.

## Authorization

The emails contain password reset links, so this is the part that must not break.

- Every controller derives from `MailQueueApiControllerBase`, which requires `RequireAdminAccess`. Read
  its remarks before you add an action.
- `AuthorizationTests` reads the endpoints from the running site and tries each with every kind of user.
  A new endpoint is covered by itself, but update the expected number of endpoints.
- Hiding the dashboard for others is not a security measure. The API is.
- Email HTML is untrusted: form notifications contain what a visitor typed. Show it only through
  `toPreviewDocument` in an iframe with an empty `sandbox`. Never `unsafeHTML`.
- Do not let the dashboard poll. The session is extended by every request, so it would never expire.

## Database

- **EF Core only.** Umbraco 21 removes NPoco. A test checks that the assembly does not reference it.
- **A transaction that writes must start with the write.** On SQLite, one that has read cannot write
  anymore once another connection has written. It hangs for 30 seconds and fails with "database is
  locked".
- **Never store an email in the caller's scope**, for the same reason: Umbraco sends a password reset in
  a scope that has already read. `QueuedEmailSender` waits for the scope to end, but no
  longer than 5 seconds, and stores the email whatever the outcome.
- **Umbraco's own password reset breaks the rule above**: it reads the user, sends the email, and then
  writes an audit entry. When anything else writes in between, on SQLite, the request hangs and
  fails: after 30 seconds on Umbraco 19, after minutes on 17. Umbraco without this package does it too, and more often. It shows on the first reset after a
  start, so it can also hit a browser test.
- On SQL Server, two workers can deadlock. `EmailStore.ExecuteAsync` runs the transaction again, so an action
  in there must not have side effects outside the database.
- Dates are UTC `DateTime`. SQLite cannot sort or compare a `DateTimeOffset`.
- SQL Server and SQLite each have a context with its own migrations. After changing the model, stop the
  site, build, and run in `src/MailQueue`:

  ```bash
  dotnet tool restore
  dotnet ef migrations add <Name> -c SqliteMailQueueDbContext -o Persistence/Migrations/Sqlite
  dotnet ef migrations add <Name> -c SqlServerMailQueueDbContext -o Persistence/Migrations/SqlServer
  ```

  Do not pass `-n`: it puts the model snapshot in the wrong directory.

## Umbraco

- The root namespace shadows the global `Umbraco`. Inside it, `Umbraco.Cms.Core.Constants` does not
  compile. Use `using UmbConstants = Umbraco.Cms.Core.Constants;`.
- `IsEmailAvailableAsync` must not check the mail server. Umbraco refuses a password reset when it
  returns false, so during an outage the email would never reach the queue.
- `ScopeContext` actions run after an NPoco scope has closed its transaction, but *before* an EF Core
  scope has. `AfterScope` therefore starts its work separately.
- In configuration, `null` for a `bool` binds to `false`, not to the property's default.

## Dependencies

Nothing that is not published by Microsoft or Umbraco. MailKit and MimeKit are fine: they come with
Umbraco.

## Translations

`Client/src/lang/en.ts` is the source. The build fails when another language misses a key, and when the
code uses a key that does not exist.
