/**
 * Language Alias: es
 * Language Int Name: Spanish
 * Language Local Name: Español
 * Language Culture: es
 *
 * Typed against `en.ts`, so a missing key fails the build.
 */
import type { UmbLocalizationDictionary } from "@umbraco-cms/backoffice/localization-api";
import type { MailQueueLocalizations } from "./en.js";
import type { Translation } from "./types.js";

const es: Translation<MailQueueLocalizations> = {
  mailQueue: {
    label: "Cola de correo",
    emails: "Correos",
    email: "Correo",
    status: "Estado",
    subject: "Asunto",
    noSubject: "(sin asunto)",
    from: "De",
    fromDefault: "La dirección de la configuración SMTP",
    to: "Para",
    cc: "Cc",
    bcc: "Cco",
    replyTo: "Responder a",
    type: "Tipo",
    created: "Creado",
    sent: "Enviado",
    expires: "Caduca",
    attempts: "Intentos",
    lastAttempt: "Último intento",
    nextAttempt: "Próximo intento",
    sentOrNext: "Enviado / próximo intento",
    lastError: "Último error",
    attachments: "Archivos adjuntos",
    message: "Mensaje",
    showSource: "Mostrar código fuente",
    showPreview: "Mostrar vista previa",
    previewNote: "Los enlaces, los scripts y las imágenes externas están desactivados en esta vista previa.",
    notFound: "Este correo ya no existe.",
    stateWaiting: "En espera",
    stateSending: "Enviando",
    stateSent: "Enviado",
    stateFailed: "Fallido",
    stateExpired: "Caducado",
    historyDays: (days: number) => `Se conserva ${days} ${days === 1 ? "día" : "días"}`,
    historyOff: "No se conserva tras el envío",
    filter: "Filtrar por estado",
    allStates: "Todos los estados",
    refresh: "Actualizar",
    noEmails: "No hay correos aquí.",
    retry: "Enviar ahora",
    retryConfirm: "El correo se envía de inmediato, sin esperar al próximo intento.",
    retried: "El correo se enviará en un momento.",
    deleteHeadline: "¿Eliminar este correo?",
    deleteUnsent: "No se ha enviado y ya no se enviará.",
    deleteFinished: "Se elimina del historial.",
    deleted: "El correo se ha eliminado.",
    warningBypassed:
      "Otro paquete ha sustituido a la cola de correo como remitente de correo de Umbraco. Los correos nuevos no entran en la cola.",
    warningNotQueueing:
      "Los correos nuevos se envían directamente, sin cola. La cola de correo está desactivada o no se pudieron crear sus tablas. Los detalles están en el registro.",
    warningNotConfigured:
      "Umbraco no tiene configurado ningún servidor de correo ni directorio de recogida, por lo que no se pueden enviar correos.",
    paused: (when: string) => `No se puede contactar con el servidor de correo. Próximo intento: ${when}.`,
  },
};

export default es satisfies UmbLocalizationDictionary;
