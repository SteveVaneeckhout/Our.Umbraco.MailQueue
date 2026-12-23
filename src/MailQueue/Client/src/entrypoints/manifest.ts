export const manifests: Array<UmbExtensionManifest> = [
  {
    name: "Mail Queue Entrypoint",
    alias: "MailQueue.Entrypoint",
    type: "backofficeEntryPoint",
    js: () => import("./entrypoint.js"),
  },
];
