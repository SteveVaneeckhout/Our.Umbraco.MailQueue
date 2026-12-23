/**
 * Language Alias: nl
 * Language Int Name: Dutch
 * Language Local Name: Nederlands
 * Language Culture: nl
 *
 * Typed against `en.ts`, so a missing key fails the build.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";
import type { MailQueueLocalizations } from "./en.js";
import type { Translation } from "./types.js";

const nl: Translation<MailQueueLocalizations> = {
  mailQueue: {
    label: "Mailwachtrij",
    emails: "E-mails",
    email: "E-mail",
    status: "Status",
    subject: "Onderwerp",
    noSubject: "(geen onderwerp)",
    from: "Van",
    fromDefault: "Het adres uit de SMTP-instellingen",
    to: "Aan",
    cc: "Cc",
    bcc: "Bcc",
    replyTo: "Antwoorden aan",
    type: "Type",
    created: "Aangemaakt",
    sent: "Verzonden",
    expires: "Verloopt",
    attempts: "Pogingen",
    lastAttempt: "Laatste poging",
    nextAttempt: "Volgende poging",
    sentOrNext: "Verzonden / volgende poging",
    lastError: "Laatste fout",
    attachments: "Bijlagen",
    message: "Bericht",
    showSource: "Bron tonen",
    showPreview: "Voorbeeld tonen",
    previewNote: "Links, scripts en externe afbeeldingen zijn uitgeschakeld in dit voorbeeld.",
    notFound: "Deze e-mail bestaat niet meer.",
    stateWaiting: "Wacht",
    stateSending: "Wordt verzonden",
    stateSent: "Verzonden",
    stateFailed: "Mislukt",
    stateExpired: "Verlopen",
    historyDays: (days: number) => `${days} ${days === 1 ? "dag" : "dagen"} bewaard`,
    historyOff: "Niet bewaard na verzending",
    filter: "Filteren op status",
    allStates: "Alle statussen",
    refresh: "Vernieuwen",
    noEmails: "Er zijn hier geen e-mails.",
    retry: "Nu verzenden",
    retryConfirm: "De e-mail wordt meteen verzonden, zonder op de volgende poging te wachten.",
    retried: "De e-mail wordt zo meteen verzonden.",
    deleteHeadline: "Deze e-mail verwijderen?",
    deleteUnsent: "Hij is niet verzonden en zal ook niet meer worden verzonden.",
    deleteFinished: "Hij wordt uit de geschiedenis verwijderd.",
    deleted: "De e-mail is verwijderd.",
    warningBypassed:
      "Een ander pakket heeft de mailwachtrij vervangen als e-mailverzender van Umbraco. Nieuwe e-mails komen niet in de wachtrij.",
    warningNotQueueing:
      "Nieuwe e-mails worden rechtstreeks verzonden, zonder wachtrij. De mailwachtrij is uitgeschakeld of de tabellen konden niet worden aangemaakt. De details staan in het logboek.",
    warningNotConfigured:
      "Er is in Umbraco geen mailserver of pickup-map ingesteld, dus er kunnen geen e-mails worden verzonden.",
    paused: (when: string) => `De mailserver is niet bereikbaar. Volgende poging: ${when}.`,
  },
};

export default nl satisfies UmbLocalizationDictionary;
