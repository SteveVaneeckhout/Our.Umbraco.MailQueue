/**
 * Language Alias: nb
 * Language Int Name: Norwegian Bokmål
 * Language Local Name: Norsk bokmål
 * Language Culture: nb
 *
 * Typed against `en.ts`, so a missing key fails the build.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";
import type { MailQueueLocalizations } from "./en.js";
import type { Translation } from "./types.js";

const nb: Translation<MailQueueLocalizations> = {
  mailQueue: {
    label: "E-postkø",
    emails: "E-poster",
    email: "E-post",
    status: "Status",
    subject: "Emne",
    noSubject: "(uten emne)",
    from: "Fra",
    fromDefault: "Adressen i SMTP-innstillingene",
    to: "Til",
    cc: "Kopi",
    bcc: "Blindkopi",
    replyTo: "Svar til",
    type: "Type",
    created: "Opprettet",
    sent: "Sendt",
    expires: "Utløper",
    attempts: "Forsøk",
    lastAttempt: "Siste forsøk",
    nextAttempt: "Neste forsøk",
    sentOrNext: "Sendt / neste forsøk",
    lastError: "Siste feil",
    attachments: "Vedlegg",
    message: "Melding",
    showSource: "Vis kilde",
    showPreview: "Vis forhåndsvisning",
    previewNote: "Lenker, skript og eksterne bilder er slått av i denne forhåndsvisningen.",
    notFound: "Denne e-posten finnes ikke lenger.",
    stateWaiting: "Venter",
    stateSending: "Sender",
    stateSent: "Sendt",
    stateFailed: "Mislyktes",
    stateExpired: "Utløpt",
    historyDays: (days: number) => `Beholdes i ${days} ${days === 1 ? "dag" : "dager"}`,
    historyOff: "Beholdes ikke etter sending",
    filter: "Filtrer etter status",
    allStates: "Alle statuser",
    refresh: "Oppdater",
    noEmails: "Det er ingen e-poster her.",
    retry: "Send nå",
    retryConfirm: "E-posten sendes med en gang, uten å vente på neste forsøk.",
    retried: "E-posten sendes om et øyeblikk.",
    deleteHeadline: "Slette denne e-posten?",
    deleteUnsent: "Den er ikke sendt, og vil heller ikke bli sendt.",
    deleteFinished: "Den fjernes fra historikken.",
    deleted: "E-posten ble slettet.",
    warningBypassed:
      "En annen pakke har erstattet e-postkøen som Umbracos e-postavsender. Nye e-poster legges ikke i kø.",
    warningNotQueueing:
      "Nye e-poster sendes direkte, uten kø. E-postkøen er slått av, eller tabellene kunne ikke opprettes. Se loggen for detaljer.",
    warningNotConfigured:
      "Umbraco har ingen e-postserver eller pickup-mappe konfigurert, så ingen e-poster kan sendes.",
    paused: (when: string) => `E-postserveren kan ikke nås. Neste forsøk: ${when}.`,
  },
};

export default nb satisfies UmbLocalizationDictionary;
