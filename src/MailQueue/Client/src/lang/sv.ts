/**
 * Language Alias: sv
 * Language Int Name: Swedish
 * Language Local Name: Svenska
 * Language Culture: sv
 *
 * Typed against `en.ts`, so a missing key fails the build.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";
import type { MailQueueLocalizations } from "./en.js";
import type { Translation } from "./types.js";

const sv: Translation<MailQueueLocalizations> = {
  mailQueue: {
    label: "E-postkö",
    emails: "E-postmeddelanden",
    email: "E-postmeddelande",
    status: "Status",
    subject: "Ämne",
    noSubject: "(inget ämne)",
    from: "Från",
    fromDefault: "Adressen i SMTP-inställningarna",
    to: "Till",
    cc: "Kopia",
    bcc: "Hemlig kopia",
    replyTo: "Svara till",
    type: "Typ",
    created: "Skapat",
    sent: "Skickat",
    expires: "Upphör",
    attempts: "Försök",
    lastAttempt: "Senaste försök",
    nextAttempt: "Nästa försök",
    sentOrNext: "Skickat / nästa försök",
    lastError: "Senaste fel",
    attachments: "Bilagor",
    message: "Meddelande",
    showSource: "Visa källa",
    showPreview: "Visa förhandsgranskning",
    previewNote: "Länkar, skript och externa bilder är avstängda i den här förhandsgranskningen.",
    notFound: "Det här meddelandet finns inte längre.",
    stateWaiting: "Väntar",
    stateSending: "Skickas",
    stateSent: "Skickat",
    stateFailed: "Misslyckat",
    stateExpired: "Utgånget",
    historyDays: (days: number) => `Sparas i ${days} ${days === 1 ? "dag" : "dagar"}`,
    historyOff: "Sparas inte efter att det skickats",
    filter: "Filtrera efter status",
    allStates: "Alla statusar",
    refresh: "Uppdatera",
    noEmails: "Det finns inga e-postmeddelanden här.",
    retry: "Skicka nu",
    retryConfirm: "Meddelandet skickas direkt, utan att vänta på nästa försök.",
    retried: "Meddelandet skickas om ett ögonblick.",
    deleteHeadline: "Ta bort det här meddelandet?",
    deleteUnsent: "Det har inte skickats och kommer inte heller att skickas.",
    deleteFinished: "Det tas bort från historiken.",
    deleted: "Meddelandet togs bort.",
    warningBypassed:
      "Ett annat paket har ersatt e-postkön som Umbracos e-postavsändare. Nya meddelanden köas inte.",
    warningNotQueueing:
      "Nya meddelanden skickas direkt, utan kö. E-postkön är avstängd eller så kunde dess tabeller inte skapas. Detaljerna finns i loggen.",
    warningNotConfigured:
      "Umbraco har ingen e-postserver eller pickup-mapp konfigurerad, så inga meddelanden kan skickas.",
    paused: (when: string) => `E-postservern kan inte nås. Nästa försök: ${when}.`,
  },
};

export default sv satisfies UmbLocalizationDictionary;
