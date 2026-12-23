/**
 * Language Alias: de
 * Language Int Name: German
 * Language Local Name: Deutsch
 * Language Culture: de
 *
 * Typed against `en.ts`, so a missing key fails the build.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";
import type { MailQueueLocalizations } from "./en.js";
import type { Translation } from "./types.js";

const de: Translation<MailQueueLocalizations> = {
  mailQueue: {
    label: "Mail-Warteschlange",
    emails: "E-Mails",
    email: "E-Mail",
    status: "Status",
    subject: "Betreff",
    noSubject: "(kein Betreff)",
    from: "Von",
    fromDefault: "Die Adresse aus den SMTP-Einstellungen",
    to: "An",
    cc: "Cc",
    bcc: "Bcc",
    replyTo: "Antwort an",
    type: "Typ",
    created: "Erstellt",
    sent: "Gesendet",
    expires: "Läuft ab",
    attempts: "Versuche",
    lastAttempt: "Letzter Versuch",
    nextAttempt: "Nächster Versuch",
    sentOrNext: "Gesendet / nächster Versuch",
    lastError: "Letzter Fehler",
    attachments: "Anhänge",
    message: "Nachricht",
    showSource: "Quelltext anzeigen",
    showPreview: "Vorschau anzeigen",
    previewNote: "Links, Skripte und externe Bilder sind in dieser Vorschau deaktiviert.",
    notFound: "Diese E-Mail existiert nicht mehr.",
    stateWaiting: "Wartet",
    stateSending: "Wird gesendet",
    stateSent: "Gesendet",
    stateFailed: "Fehlgeschlagen",
    stateExpired: "Abgelaufen",
    historyDays: (days: number) => `${days} ${days === 1 ? "Tag" : "Tage"} aufbewahrt`,
    historyOff: "Wird nach dem Senden nicht aufbewahrt",
    filter: "Nach Status filtern",
    allStates: "Alle Status",
    refresh: "Aktualisieren",
    noEmails: "Hier gibt es keine E-Mails.",
    retry: "Jetzt senden",
    retryConfirm: "Die E-Mail wird sofort gesendet, ohne auf den nächsten Versuch zu warten.",
    retried: "Die E-Mail wird in Kürze gesendet.",
    deleteHeadline: "Diese E-Mail löschen?",
    deleteUnsent: "Sie wurde nicht gesendet und wird auch nicht mehr gesendet.",
    deleteFinished: "Sie wird aus dem Verlauf entfernt.",
    deleted: "Die E-Mail wurde gelöscht.",
    warningBypassed:
      "Ein anderes Paket hat die Mail-Warteschlange als E-Mail-Versand von Umbraco ersetzt. Neue E-Mails kommen nicht in die Warteschlange.",
    warningNotQueueing:
      "Neue E-Mails werden direkt gesendet, ohne Warteschlange. Die Mail-Warteschlange ist ausgeschaltet oder ihre Tabellen konnten nicht erstellt werden. Einzelheiten stehen im Log.",
    warningNotConfigured:
      "In Umbraco ist weder ein Mailserver noch ein Pickup-Verzeichnis konfiguriert. Es können keine E-Mails gesendet werden.",
    paused: (when: string) => `Der Mailserver ist nicht erreichbar. Nächster Versuch: ${when}.`,
  },
};

export default de satisfies UmbLocalizationDictionary;
