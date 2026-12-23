/**
 * Language Alias: en
 * Language Int Name: English
 * Language Local Name: English
 * Language Culture: en
 *
 * The source of every text in this package, and the fallback for every other language. The area is
 * prefixed with the package name because all packages share one `area_key` namespace.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";

const en = {
  mailQueue: {
    label: "Mail Queue",
    emails: "Emails",
    email: "Email",
    status: "Status",
    subject: "Subject",
    noSubject: "(no subject)",
    from: "From",
    fromDefault: "The address in the SMTP settings",
    to: "To",
    cc: "Cc",
    bcc: "Bcc",
    replyTo: "Reply to",
    type: "Type",
    created: "Created",
    sent: "Sent",
    expires: "Expires",
    attempts: "Attempts",
    lastAttempt: "Last attempt",
    nextAttempt: "Next attempt",
    sentOrNext: "Sent / next attempt",
    lastError: "Last error",
    attachments: "Attachments",
    message: "Message",
    showSource: "Show source",
    showPreview: "Show preview",
    previewNote: "Links, scripts and remote images are switched off in this preview.",
    notFound: "This email no longer exists.",
    stateWaiting: "Waiting",
    stateSending: "Sending",
    stateSent: "Sent",
    stateFailed: "Failed",
    stateExpired: "Expired",
    historyDays: (days: number) => `Kept for ${days} day${days === 1 ? "" : "s"}`,
    historyOff: "Not kept after sending",
    filter: "Filter by status",
    allStates: "All statuses",
    refresh: "Refresh",
    noEmails: "There are no emails here.",
    retry: "Send now",
    retryConfirm: "The email is sent right away, without waiting for the next attempt.",
    retried: "The email will be sent in a moment.",
    deleteHeadline: "Delete this email?",
    deleteUnsent: "It has not been sent, and will not be sent anymore.",
    deleteFinished: "It is removed from the history.",
    deleted: "The email was deleted.",
    warningBypassed:
      "Another package has replaced the Mail Queue as Umbraco’s email sender. New emails are not queued.",
    warningNotQueueing:
      "New emails are sent directly, without a queue. The Mail Queue is switched off, or its tables could not be created. The log has the details.",
    warningNotConfigured:
      "Umbraco has no mail server or pickup directory configured, so no emails can be sent.",
    paused: (when: string) => `The mail server cannot be reached. Next attempt: ${when}.`,
  },
} as const;

export default en satisfies UmbLocalizationDictionary;

/** The shape every other language must match. See `types.ts`. */
export type MailQueueLocalizations = typeof en;
