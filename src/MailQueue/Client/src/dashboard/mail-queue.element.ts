import { deleteEmailsById, getEmails, getStatus, putEmailsByIdRetry } from "../api/index.js";
import type { EmailListItemResponseModel, EmailState, QueueStatusResponseModel } from "../api/index.js";
import { formatAbsolute, formatRelative } from "../utils/format.js";
import { EMAIL_MODAL } from "./email-modal.token.js";
import { STATES, renderState, stateLabel } from "./shared.js";
import { css, customElement, html, nothing, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbConfirmModal, umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";

const PAGE_SIZE = 50;

/** `uui-select` cannot display an option whose value is an empty string. */
const ANY_STATE = "__any__";

/**
 * The queue and the history.
 *
 * Refreshes only when asked. The backoffice session is extended by every request, so polling would
 * keep an administrator who walked away logged in for ever.
 */
@customElement("mail-queue-dashboard")
export class MailQueueDashboardElement extends UmbLitElement {
  @state() private _emails: Array<EmailListItemResponseModel> = [];
  @state() private _total = 0;
  @state() private _page = 1;
  @state() private _filter?: EmailState;
  @state() private _status?: QueueStatusResponseModel;
  @state() private _loading = true;

  #notifications?: typeof UMB_NOTIFICATION_CONTEXT.TYPE;

  /** Numbers each request, so a slow response cannot overwrite the page that was asked for after it. */
  #request = 0;

  constructor() {
    super();
    this.consumeContext(UMB_NOTIFICATION_CONTEXT, (context) => {
      this.#notifications = context;
    });
  }

  override connectedCallback() {
    super.connectedCallback();
    this.#load();
  }

  #load = async () => {
    const request = ++this.#request;
    this._loading = true;

    const [emails, status] = await Promise.all([
      tryExecute(
        this,
        getEmails({ query: { state: this._filter, skip: (this._page - 1) * PAGE_SIZE, take: PAGE_SIZE } }),
      ),
      tryExecute(this, getStatus()),
    ]);
    if (request !== this.#request) return;

    this._emails = emails.data?.items ?? [];
    this._total = emails.data?.total ?? 0;
    this._status = status.data;
    this._loading = false;

    // Deleting the last email of the last page leaves nothing to look at.
    if (this._emails.length === 0 && this._total > 0) {
      this._page = Math.ceil(this._total / PAGE_SIZE);
      await this.#load();
    }
  };

  #onFilter(event: Event) {
    const value = (event.target as HTMLElement & { value: string }).value;
    this._filter = STATES.find((candidate) => candidate === value);
    this._page = 1;
    this.#load();
  }

  #onPage(event: Event) {
    this._page = (event.target as HTMLElement & { current: number }).current;
    this.#load();
  }

  async #open(email: EmailListItemResponseModel) {
    await umbOpenModal(this, EMAIL_MODAL, { data: { id: email.id } }).catch(() => undefined);
  }

  async #retry(email: EmailListItemResponseModel) {
    const label = this.localize.term("mailQueue_retry");
    const confirmed = await this.#confirm(label, this.localize.term("mailQueue_retryConfirm"), label, "positive");
    if (!confirmed) return;

    const { error } = await tryExecute(this, putEmailsByIdRetry({ path: { id: email.id } }));
    if (!error) this.#notify("mailQueue_retried");
    await this.#load();
  }

  async #delete(email: EmailListItemResponseModel) {
    const isUnsent = email.state === "Waiting" || email.state === "Failed";
    const confirmed = await this.#confirm(
      this.localize.term("mailQueue_deleteHeadline"),
      this.localize.term(isUnsent ? "mailQueue_deleteUnsent" : "mailQueue_deleteFinished"),
      this.localize.term("general_delete"),
      "danger",
    );
    if (!confirmed) return;

    const { error } = await tryExecute(this, deleteEmailsById({ path: { id: email.id } }));
    if (!error) this.#notify("mailQueue_deleted");
    await this.#load();
  }

  #confirm(headline: string, content: string, confirmLabel: string, color: "positive" | "danger") {
    return umbConfirmModal(this, { headline, content, confirmLabel, color }).then(
      () => true,
      () => false,
    );
  }

  #notify(term: string) {
    this.#notifications?.peek("positive", { data: { message: this.localize.term(term) } });
  }

  #renderDate(value: string) {
    return html`<span title=${formatAbsolute(this.localize, value)}>${formatRelative(this.localize, value)}</span>`;
  }

  #renderNotices(status: QueueStatusResponseModel) {
    const warnings = [
      status.isBypassed && "mailQueue_warningBypassed",
      !status.isQueueing && "mailQueue_warningNotQueueing",
      !status.isEmailConfigured && "mailQueue_warningNotConfigured",
    ].filter((term) => term !== false);

    return html`
      ${warnings.map((term) => html`<div class="notice danger">${this.localize.term(term)}</div>`)}
      ${status.pausedUntilUtc
        ? html`<div class="notice">
            ${this.localize.term("mailQueue_paused", formatRelative(this.localize, status.pausedUntilUtc))}
          </div>`
        : nothing}
    `;
  }

  #renderStat(label: string, value: number, hint?: string) {
    return html`<div class="stat">
      <strong>${this.localize.number(value)}</strong>
      <span>${label}</span>
      ${hint ? html`<small>${hint}</small>` : nothing}
    </div>`;
  }

  #renderStatus() {
    const status = this._status;
    if (!status) return nothing;

    const days = status.sentRetentionDays;
    return html`
      ${this.#renderNotices(status)}
      <uui-box>
        <div class="stats">
          ${this.#renderStat(stateLabel(this.localize, "Waiting"), status.waiting + status.sending)}
          ${this.#renderStat(stateLabel(this.localize, "Failed"), status.failed)}
          ${this.#renderStat(stateLabel(this.localize, "Expired"), status.expired)}
          ${this.#renderStat(
            stateLabel(this.localize, "Sent"),
            status.sent,
            days ? this.localize.term("mailQueue_historyDays", days) : this.localize.term("mailQueue_historyOff"),
          )}
        </div>
      </uui-box>
    `;
  }

  #renderRow(email: EmailListItemResponseModel) {
    const canRetry = email.state === "Waiting" || email.state === "Failed";
    const subject = email.subject || this.localize.term("mailQueue_noSubject");
    const retry = this.localize.term("mailQueue_retry");
    const remove = this.localize.term("general_delete");
    const when = email.sentUtc ?? email.nextAttemptUtc;

    return html`<uui-table-row>
      <uui-table-cell>${renderState(this.localize, email.state)}</uui-table-cell>
      <uui-table-cell class="wide">
        <button type="button" class="subject" @click=${() => this.#open(email)}>${subject}</button>
        ${email.lastError ? html`<div class="error" title=${email.lastError}>${email.lastError}</div>` : nothing}
      </uui-table-cell>
      <uui-table-cell class="wide">${email.to.join(", ")}</uui-table-cell>
      <uui-table-cell>${this.#renderDate(email.createdUtc)}</uui-table-cell>
      <uui-table-cell>${when ? this.#renderDate(when) : nothing}</uui-table-cell>
      <uui-table-cell>${this.localize.number(email.attempts)}</uui-table-cell>
      <uui-table-cell>
        <uui-action-bar>
          ${canRetry
            ? html`<uui-button look="secondary" label=${retry} title=${retry} @click=${() => this.#retry(email)}>
                <uui-icon name="icon-refresh"></uui-icon>
              </uui-button>`
            : nothing}
          <uui-button
            look="secondary"
            label=${remove}
            title=${remove}
            ?disabled=${email.state === "Sending"}
            @click=${() => this.#delete(email)}>
            <uui-icon name="icon-trash"></uui-icon>
          </uui-button>
        </uui-action-bar>
      </uui-table-cell>
    </uui-table-row>`;
  }

  #renderEmails() {
    if (this._emails.length === 0) {
      return this._loading
        ? html`<div class="empty"><uui-loader></uui-loader></div>`
        : html`<div class="empty">${this.localize.term("mailQueue_noEmails")}</div>`;
    }

    const headers = [
      "mailQueue_status",
      "mailQueue_subject",
      "mailQueue_to",
      "mailQueue_created",
      "mailQueue_sentOrNext",
      "mailQueue_attempts",
    ];
    const pages = Math.ceil(this._total / PAGE_SIZE);

    return html`
      <uui-scroll-container>
        <uui-table aria-label=${this.localize.term("mailQueue_emails")}>
          <uui-table-head>
            ${headers.map((term) => html`<uui-table-head-cell>${this.localize.term(term)}</uui-table-head-cell>`)}
            <uui-table-head-cell></uui-table-head-cell>
          </uui-table-head>
          ${repeat(
            this._emails,
            (email) => email.id,
            (email) => this.#renderRow(email),
          )}
        </uui-table>
      </uui-scroll-container>
      ${pages > 1
        ? html`<uui-pagination .current=${this._page} .total=${pages} @change=${this.#onPage}></uui-pagination>`
        : nothing}
    `;
  }

  override render() {
    const refresh = this.localize.term("mailQueue_refresh");
    const options = [
      { name: this.localize.term("mailQueue_allStates"), value: ANY_STATE, selected: !this._filter },
      ...STATES.map((value) => ({
        name: stateLabel(this.localize, value),
        value,
        selected: this._filter === value,
      })),
    ];

    return html`
      ${this.#renderStatus()}
      <uui-box headline=${this.localize.term("mailQueue_emails")}>
        <div slot="header-actions" class="toolbar">
          <uui-select
            label=${this.localize.term("mailQueue_filter")}
            .options=${options}
            @change=${this.#onFilter}></uui-select>
          <uui-button look="secondary" label=${refresh} ?disabled=${this._loading} @click=${this.#load}
            >${refresh}</uui-button
          >
        </div>
        ${this.#renderEmails()}
      </uui-box>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
        padding: var(--uui-size-layout-1);
      }

      uui-box {
        margin-bottom: var(--uui-size-layout-1);
      }

      .notice {
        margin-bottom: var(--uui-size-space-4);
        padding: var(--uui-size-space-4) var(--uui-size-space-5);
        border-radius: var(--uui-border-radius);
        background: var(--uui-color-warning);
        color: var(--uui-color-warning-contrast);
      }

      .notice.danger {
        background: var(--uui-color-danger);
        color: var(--uui-color-danger-contrast);
      }

      .stats {
        display: flex;
        flex-wrap: wrap;
        gap: var(--uui-size-layout-2);
      }

      .stat {
        display: flex;
        flex-direction: column;
        min-width: 110px;
      }

      .stat strong {
        font-size: var(--uui-type-h4-size);
        line-height: 1.2;
      }

      .stat small,
      .error {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }

      .toolbar {
        display: flex;
        gap: var(--uui-size-space-3);
      }

      .wide {
        max-width: 320px;
        overflow-wrap: anywhere;
      }

      .subject {
        padding: 0;
        border: 0;
        background: none;
        color: var(--uui-color-interactive);
        font: inherit;
        font-weight: 700;
        text-align: left;
        cursor: pointer;
      }

      .subject:hover {
        color: var(--uui-color-interactive-emphasis);
        text-decoration: underline;
      }

      .error {
        display: -webkit-box;
        overflow: hidden;
        -webkit-box-orient: vertical;
        -webkit-line-clamp: 2;
      }

      .empty {
        padding: var(--uui-size-layout-2) 0;
        color: var(--uui-color-text-alt);
        text-align: center;
      }

      uui-pagination {
        display: block;
        margin-top: var(--uui-size-space-5);
      }
    `,
  ];
}

export default MailQueueDashboardElement;

declare global {
  interface HTMLElementTagNameMap {
    "mail-queue-dashboard": MailQueueDashboardElement;
  }
}
