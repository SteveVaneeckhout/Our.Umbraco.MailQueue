/**
 * Language Alias: it
 * Language Int Name: Italian
 * Language Local Name: Italiano
 * Language Culture: it
 *
 * Typed against `en.ts`, so a missing key fails the build.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";
import type { MailQueueLocalizations } from "./en.js";
import type { Translation } from "./types.js";

const it: Translation<MailQueueLocalizations> = {
  mailQueue: {
    label: "Coda e-mail",
    emails: "E-mail",
    email: "E-mail",
    status: "Stato",
    subject: "Oggetto",
    noSubject: "(nessun oggetto)",
    from: "Da",
    fromDefault: "L’indirizzo nelle impostazioni SMTP",
    to: "A",
    cc: "Cc",
    bcc: "Ccn",
    replyTo: "Rispondi a",
    type: "Tipo",
    created: "Creata",
    sent: "Inviata",
    expires: "Scade",
    attempts: "Tentativi",
    lastAttempt: "Ultimo tentativo",
    nextAttempt: "Prossimo tentativo",
    sentOrNext: "Inviata / prossimo tentativo",
    lastError: "Ultimo errore",
    attachments: "Allegati",
    message: "Messaggio",
    showSource: "Mostra sorgente",
    showPreview: "Mostra anteprima",
    previewNote: "In questa anteprima i link, gli script e le immagini esterne sono disattivati.",
    notFound: "Questa e-mail non esiste più.",
    stateWaiting: "In attesa",
    stateSending: "Invio in corso",
    stateSent: "Inviata",
    stateFailed: "Non riuscita",
    stateExpired: "Scaduta",
    historyDays: (days: number) => `Conservata per ${days} ${days === 1 ? "giorno" : "giorni"}`,
    historyOff: "Non conservata dopo l’invio",
    filter: "Filtra per stato",
    allStates: "Tutti gli stati",
    refresh: "Aggiorna",
    noEmails: "Non ci sono e-mail qui.",
    retry: "Invia ora",
    retryConfirm: "L’e-mail viene inviata subito, senza attendere il prossimo tentativo.",
    retried: "L’e-mail verrà inviata tra un momento.",
    deleteHeadline: "Eliminare questa e-mail?",
    deleteUnsent: "Non è stata inviata e non verrà più inviata.",
    deleteFinished: "Viene rimossa dalla cronologia.",
    deleted: "L’e-mail è stata eliminata.",
    warningBypassed:
      "Un altro pacchetto ha sostituito la coda e-mail come mittente di Umbraco. Le nuove e-mail non vengono messe in coda.",
    warningNotQueueing:
      "Le nuove e-mail vengono inviate direttamente, senza coda. La coda e-mail è disattivata oppure non è stato possibile creare le sue tabelle. I dettagli sono nel log.",
    warningNotConfigured:
      "In Umbraco non è configurato alcun server di posta né una cartella di prelievo, quindi non è possibile inviare e-mail.",
    paused: (when: string) => `Il server di posta non è raggiungibile. Prossimo tentativo: ${when}.`,
  },
};

export default it satisfies UmbLocalizationDictionary;
