/**
 * Every language this package ships.
 *
 * Adding one is this file plus a sibling dictionary - nothing else in the package changes. Umbraco
 * loads the entry whose culture matches the editor's backoffice language (regional first, then the
 * bare language), and always loads `en` alongside it as the per-key fallback.
 *
 * Each `js` import becomes its own chunk in the Vite build, so a language nobody selects is never
 * downloaded.
 */
export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "localization",
    alias: "MailQueue.Localization.En",
    name: "Mail Queue English",
    meta: { culture: "en" },
    js: () => import("./en.js"),
  },
  {
    type: "localization",
    alias: "MailQueue.Localization.Da",
    name: "Mail Queue Danish",
    meta: { culture: "da" },
    js: () => import("./da.js"),
  },
  {
    type: "localization",
    alias: "MailQueue.Localization.De",
    name: "Mail Queue German",
    meta: { culture: "de" },
    js: () => import("./de.js"),
  },
  {
    type: "localization",
    alias: "MailQueue.Localization.Es",
    name: "Mail Queue Spanish",
    meta: { culture: "es" },
    js: () => import("./es.js"),
  },
  {
    type: "localization",
    alias: "MailQueue.Localization.Fr",
    name: "Mail Queue French",
    meta: { culture: "fr" },
    js: () => import("./fr.js"),
  },
  {
    type: "localization",
    alias: "MailQueue.Localization.It",
    name: "Mail Queue Italian",
    meta: { culture: "it" },
    js: () => import("./it.js"),
  },
  {
    type: "localization",
    alias: "MailQueue.Localization.Nb",
    name: "Mail Queue Norwegian Bokmål",
    meta: { culture: "nb" },
    js: () => import("./nb.js"),
  },
  {
    type: "localization",
    alias: "MailQueue.Localization.Nl",
    name: "Mail Queue Dutch",
    // The bare language, like core's own Dutch pack, so it loads for every Dutch backoffice language:
    // `nl`, `nl-NL` and `nl-BE` alike. Registered as `nl-nl`, it was skipped for a user on plain
    // `nl`, who then got English. Matching core's culture also keeps the language picker to one Dutch.
    meta: { culture: "nl" },
    js: () => import("./nl.js"),
  },
  {
    type: "localization",
    alias: "MailQueue.Localization.Pl",
    name: "Mail Queue Polish",
    meta: { culture: "pl" },
    js: () => import("./pl.js"),
  },
  {
    type: "localization",
    alias: "MailQueue.Localization.Sv",
    name: "Mail Queue Swedish",
    meta: { culture: "sv" },
    js: () => import("./sv.js"),
  },
];
