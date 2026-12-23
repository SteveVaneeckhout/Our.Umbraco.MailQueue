# Changelog

All notable changes to this project are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

The first release, as 19.0.0 for Umbraco 19 and 17.0.0 for Umbraco 17.

### Added

- Every email sent through Umbraco's `IEmailSender` is stored in the database, sent in the background,
  and retried until the mail server accepts it.
- An optional history of sent emails, with `MailQueue:SentRetentionDays`.
- A dashboard in Settings, for administrators only, to read, retry and delete emails. In ten languages.
