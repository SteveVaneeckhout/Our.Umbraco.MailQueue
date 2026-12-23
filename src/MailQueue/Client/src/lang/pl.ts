/**
 * Language Alias: pl
 * Language Int Name: Polish
 * Language Local Name: Polski
 * Language Culture: pl
 *
 * Typed against `en.ts`, so a missing key fails the build.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";
import type { MailQueueLocalizations } from "./en.js";
import type { Translation } from "./types.js";

const pl: Translation<MailQueueLocalizations> = {
  mailQueue: {
    label: "Kolejka e-mail",
    emails: "Wiadomości e-mail",
    email: "Wiadomość e-mail",
    status: "Status",
    subject: "Temat",
    noSubject: "(brak tematu)",
    from: "Od",
    fromDefault: "Adres z ustawień SMTP",
    to: "Do",
    cc: "DW",
    bcc: "UDW",
    replyTo: "Odpowiedz do",
    type: "Typ",
    created: "Utworzono",
    sent: "Wysłano",
    expires: "Wygasa",
    attempts: "Próby",
    lastAttempt: "Ostatnia próba",
    nextAttempt: "Następna próba",
    sentOrNext: "Wysłano / następna próba",
    lastError: "Ostatni błąd",
    attachments: "Załączniki",
    message: "Treść",
    showSource: "Pokaż źródło",
    showPreview: "Pokaż podgląd",
    previewNote: "W tym podglądzie linki, skrypty i zdalne obrazy są wyłączone.",
    notFound: "Ta wiadomość już nie istnieje.",
    stateWaiting: "Oczekuje",
    stateSending: "Wysyłanie",
    stateSent: "Wysłano",
    stateFailed: "Niepowodzenie",
    stateExpired: "Wygasła",
    historyDays: (days: number) => `Przechowywane przez ${days} ${days === 1 ? "dzień" : "dni"}`,
    historyOff: "Nieprzechowywane po wysłaniu",
    filter: "Filtruj według statusu",
    allStates: "Wszystkie statusy",
    refresh: "Odśwież",
    noEmails: "Nie ma tu żadnych wiadomości.",
    retry: "Wyślij teraz",
    retryConfirm: "Wiadomość zostanie wysłana od razu, bez czekania na następną próbę.",
    retried: "Wiadomość zostanie wysłana za chwilę.",
    deleteHeadline: "Usunąć tę wiadomość?",
    deleteUnsent: "Nie została wysłana i już nie zostanie wysłana.",
    deleteFinished: "Zostanie usunięta z historii.",
    deleted: "Wiadomość została usunięta.",
    warningBypassed:
      "Inny pakiet zastąpił kolejkę e-mail jako nadawcę wiadomości Umbraco. Nowe wiadomości nie trafiają do kolejki.",
    warningNotQueueing:
      "Nowe wiadomości są wysyłane bezpośrednio, bez kolejki. Kolejka e-mail jest wyłączona albo nie udało się utworzyć jej tabel. Szczegóły są w dzienniku.",
    warningNotConfigured:
      "W Umbraco nie skonfigurowano serwera poczty ani katalogu odbioru, więc nie można wysyłać wiadomości.",
    paused: (when: string) => `Serwer poczty jest nieosiągalny. Następna próba: ${when}.`,
  },
};

export default pl satisfies UmbLocalizationDictionary;
