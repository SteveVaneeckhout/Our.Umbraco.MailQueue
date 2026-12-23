import type { EmailState } from "../api/index.js";
import { html } from "@umbraco-cms/backoffice/external/lit";
import type { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";

export const STATES: ReadonlyArray<EmailState> = ["Waiting", "Sending", "Sent", "Failed", "Expired"];

const LABELS: Record<EmailState, string> = {
  Waiting: "mailQueue_stateWaiting",
  Sending: "mailQueue_stateSending",
  Sent: "mailQueue_stateSent",
  Failed: "mailQueue_stateFailed",
  Expired: "mailQueue_stateExpired",
};

const COLORS: Record<EmailState, "default" | "warning" | "positive" | "danger"> = {
  Waiting: "warning",
  Sending: "warning",
  Sent: "positive",
  Failed: "danger",
  Expired: "default",
};

export const stateLabel = (localize: UmbLocalizationController, state: EmailState) =>
  localize.term(LABELS[state]);

export const renderState = (localize: UmbLocalizationController, state: EmailState) =>
  html`<uui-tag color=${COLORS[state]} look="secondary">${stateLabel(localize, state)}</uui-tag>`;
