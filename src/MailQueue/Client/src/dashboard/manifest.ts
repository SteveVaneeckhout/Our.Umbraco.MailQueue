export const EMAIL_MODAL_ALIAS = "MailQueue.Modal.Email";

export const manifests: Array<UmbExtensionManifest> = [
  {
    type: "dashboard",
    alias: "MailQueue.Dashboard",
    name: "Mail Queue Dashboard",
    js: () => import("./mail-queue.element.js"),
    weight: 70,
    meta: {
      label: "#mailQueue_label",
      pathname: "mail-queue",
    },
    // Only hides the tab. What keeps everybody else out is the RequireAdminAccess policy on the API.
    conditions: [
      { alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Settings" },
      { alias: "Umb.Condition.CurrentUser.IsAdmin" },
    ],
  },
  {
    type: "modal",
    alias: EMAIL_MODAL_ALIAS,
    name: "Mail Queue Email Modal",
    js: () => import("./email-modal.element.js"),
  },
];
