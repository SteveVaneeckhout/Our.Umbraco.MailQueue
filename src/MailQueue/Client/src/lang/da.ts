/**
 * Language Alias: da
 * Language Int Name: Danish
 * Language Local Name: Dansk
 * Language Culture: da
 *
 * Typed against `en.ts`, so a missing key fails the build.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";
import type { MailQueueLocalizations } from "./en.js";
import type { Translation } from "./types.js";

const da: Translation<MailQueueLocalizations> = {
  mailQueue: {
    label: "Mailkø",
    emails: "E-mails",
    email: "E-mail",
    status: "Status",
    subject: "Emne",
    noSubject: "(intet emne)",
    from: "Fra",
    fromDefault: "Adressen i SMTP-indstillingerne",
    to: "Til",
    cc: "Cc",
    bcc: "Bcc",
    replyTo: "Svar til",
    type: "Type",
    created: "Oprettet",
    sent: "Sendt",
    expires: "Udløber",
    attempts: "Forsøg",
    lastAttempt: "Seneste forsøg",
    nextAttempt: "Næste forsøg",
    sentOrNext: "Sendt / næste forsøg",
    lastError: "Seneste fejl",
    attachments: "Vedhæftede filer",
    message: "Besked",
    showSource: "Vis kilde",
    showPreview: "Vis forhåndsvisning",
    previewNote: "Links, scripts og eksterne billeder er slået fra i denne forhåndsvisning.",
    notFound: "Denne e-mail findes ikke længere.",
    stateWaiting: "Venter",
    stateSending: "Sender",
    stateSent: "Sendt",
    stateFailed: "Mislykket",
    stateExpired: "Udløbet",
    historyDays: (days: number) => `Gemmes i ${days} ${days === 1 ? "dag" : "dage"}`,
    historyOff: "Gemmes ikke efter afsendelse",
    filter: "Filtrer efter status",
    allStates: "Alle statusser",
    refresh: "Opdater",
    noEmails: "Der er ingen e-mails her.",
    retry: "Send nu",
    retryConfirm: "E-mailen sendes med det samme uden at vente på næste forsøg.",
    retried: "E-mailen sendes om et øjeblik.",
    deleteHeadline: "Slet denne e-mail?",
    deleteUnsent: "Den er ikke sendt og vil heller ikke blive sendt.",
    deleteFinished: "Den fjernes fra historikken.",
    deleted: "E-mailen blev slettet.",
    warningBypassed:
      "En anden pakke har erstattet mailkøen som Umbracos e-mailafsender. Nye e-mails sættes ikke i kø.",
    warningNotQueueing:
      "Nye e-mails sendes direkte uden kø. Mailkøen er slået fra, eller dens tabeller kunne ikke oprettes. Se detaljerne i loggen.",
    warningNotConfigured:
      "Umbraco har ingen mailserver eller pickup-mappe konfigureret, så der kan ikke sendes e-mails.",
    paused: (when: string) => `Mailserveren kan ikke nås. Næste forsøg: ${when}.`,
  },
};

export default da satisfies UmbLocalizationDictionary;
