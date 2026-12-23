import { EMAIL_MODAL_ALIAS } from "./manifest.js";
import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export interface EmailModalData {
  id: number;
}

export const EMAIL_MODAL = new UmbModalToken<EmailModalData, never>(EMAIL_MODAL_ALIAS, {
  modal: { type: "sidebar", size: "medium" },
});
