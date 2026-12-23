/**
 * Language Alias: fr
 * Language Int Name: French
 * Language Local Name: Français
 * Language Culture: fr
 *
 * Typed against `en.ts`, so a missing key fails the build.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";
import type { MailQueueLocalizations } from "./en.js";
import type { Translation } from "./types.js";

const fr: Translation<MailQueueLocalizations> = {
  mailQueue: {
    label: "File d’attente des e-mails",
    emails: "E-mails",
    email: "E-mail",
    status: "Statut",
    subject: "Objet",
    noSubject: "(sans objet)",
    from: "De",
    fromDefault: "L’adresse des paramètres SMTP",
    to: "À",
    cc: "Cc",
    bcc: "Cci",
    replyTo: "Répondre à",
    type: "Type",
    created: "Créé",
    sent: "Envoyé",
    expires: "Expire",
    attempts: "Tentatives",
    lastAttempt: "Dernière tentative",
    nextAttempt: "Prochaine tentative",
    sentOrNext: "Envoyé / prochaine tentative",
    lastError: "Dernière erreur",
    attachments: "Pièces jointes",
    message: "Message",
    showSource: "Afficher la source",
    showPreview: "Afficher l’aperçu",
    previewNote: "Les liens, les scripts et les images externes sont désactivés dans cet aperçu.",
    notFound: "Cet e-mail n’existe plus.",
    stateWaiting: "En attente",
    stateSending: "En cours d’envoi",
    stateSent: "Envoyé",
    stateFailed: "Échec",
    stateExpired: "Expiré",
    historyDays: (days: number) => `Conservé ${days} jour${days === 1 ? "" : "s"}`,
    historyOff: "Non conservé après l’envoi",
    filter: "Filtrer par statut",
    allStates: "Tous les statuts",
    refresh: "Actualiser",
    noEmails: "Il n’y a aucun e-mail ici.",
    retry: "Envoyer maintenant",
    retryConfirm: "L’e-mail est envoyé immédiatement, sans attendre la prochaine tentative.",
    retried: "L’e-mail sera envoyé dans un instant.",
    deleteHeadline: "Supprimer cet e-mail ?",
    deleteUnsent: "Il n’a pas été envoyé et ne le sera plus.",
    deleteFinished: "Il est supprimé de l’historique.",
    deleted: "L’e-mail a été supprimé.",
    warningBypassed:
      "Un autre package a remplacé la file d’attente comme expéditeur d’e-mails d’Umbraco. Les nouveaux e-mails ne sont pas mis en file d’attente.",
    warningNotQueueing:
      "Les nouveaux e-mails sont envoyés directement, sans file d’attente. Celle-ci est désactivée ou ses tables n’ont pas pu être créées. Le journal contient les détails.",
    warningNotConfigured:
      "Aucun serveur de messagerie ni répertoire de collecte n’est configuré dans Umbraco. Aucun e-mail ne peut être envoyé.",
    paused: (when: string) => `Le serveur de messagerie est injoignable. Prochaine tentative : ${when}.`,
  },
};

export default fr satisfies UmbLocalizationDictionary;
