import { getEmailsById } from "../api/index.js";
import type { EmailResponseModel } from "../api/index.js";
import { formatAbsolute } from "../utils/format.js";
import type { EmailModalData } from "./email-modal.token.js";
import { toPreviewDocument } from "./preview.js";
import { renderState } from "./shared.js";
import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";

/** One email in full, opened from the list. */
@customElement("mail-queue-email-modal")
export class MailQueueEmailModalElement extends UmbModalBaseElement<EmailModalData, never> {
  @state() private _email?: EmailResponseModel;
  @state() private _loading = true;
  @state() private _showSource = false;

  override connectedCallback() {
    super.connectedCallback();
    this.#load();
  }

  async #load() {
    const id = this.data?.id;
    if (id === undefined) return;

    const { data } = await tryExecute(this, getEmailsById({ path: { id } }));
    this._email = data;
    this._loading = false;
  }

  #renderField(label: string, value: unknown) {
    return value
      ? html`<div>
          <dt>${this.localize.term(label)}</dt>
          <dd>${value}</dd>
        </div>`
      : nothing;
  }

  #date = (value?: string | null) => (value ? formatAbsolute(this.localize, value) : undefined);

  #renderProperties(email: EmailResponseModel) {
    return html`<dl>
      ${this.#renderField("mailQueue_status", renderState(this.localize, email.state))}
      ${this.#renderField("mailQueue_lastError", email.lastError && html`<code>${email.lastError}</code>`)}
      ${this.#renderField("mailQueue_from", email.from ?? this.localize.term("mailQueue_fromDefault"))}
      ${this.#renderField("mailQueue_to", email.to.join(", "))}
      ${this.#renderField("mailQueue_cc", email.cc.join(", "))}
      ${this.#renderField("mailQueue_bcc", email.bcc.join(", "))}
      ${this.#renderField("mailQueue_replyTo", email.replyTo.join(", "))}
      ${this.#renderField("mailQueue_type", email.emailType)}
      ${this.#renderField("mailQueue_created", this.#date(email.createdUtc))}
      ${this.#renderField("mailQueue_attempts", this.localize.number(email.attempts))}
      ${this.#renderField("mailQueue_lastAttempt", this.#date(email.lastAttemptUtc))}
      ${this.#renderField("mailQueue_nextAttempt", this.#date(email.nextAttemptUtc))}
      ${this.#renderField("mailQueue_sent", this.#date(email.sentUtc))}
      ${this.#renderField("mailQueue_expires", this.#date(email.expiresUtc))}
      ${this.#renderField(
        "mailQueue_attachments",
        email.attachments.length > 0 &&
          html`<ul>
            ${email.attachments.map(
              (attachment) => html`<li>
                ${attachment.fileName}
                (${this.localize.number(attachment.size / 1024, { maximumFractionDigits: 1 })} KB)
              </li>`,
            )}
          </ul>`,
      )}
    </dl>`;
  }

  #renderBody(email: EmailResponseModel) {
    // As text, never as HTML. See `toPreviewDocument` for why the preview is the only exception.
    if (!email.isBodyHtml || this._showSource) return html`<pre>${email.body}</pre>`;

    return html`
      <iframe
        sandbox=""
        referrerpolicy="no-referrer"
        title=${this.localize.term("mailQueue_message")}
        .srcdoc=${toPreviewDocument(email.body)}></iframe>
      <p class="note">${this.localize.term("mailQueue_previewNote")}</p>
    `;
  }

  #renderEmail() {
    if (this._loading) return html`<uui-loader></uui-loader>`;

    const email = this._email;
    if (!email) return html`<p>${this.localize.term("mailQueue_notFound")}</p>`;

    const toggle = this.localize.term(this._showSource ? "mailQueue_showPreview" : "mailQueue_showSource");
    return html`
      <uui-box>${this.#renderProperties(email)}</uui-box>
      <uui-box headline=${this.localize.term("mailQueue_message")}>
        ${email.isBodyHtml
          ? html`<uui-button
              slot="header-actions"
              look="secondary"
              compact
              label=${toggle}
              @click=${() => (this._showSource = !this._showSource)}
              >${toggle}</uui-button
            >`
          : nothing}
        ${this.#renderBody(email)}
      </uui-box>
    `;
  }

  override render() {
    const close = this.localize.term("general_close");
    return html`
      <umb-body-layout headline=${this._email?.subject || this.localize.term("mailQueue_email")}>
        ${this.#renderEmail()}
        <uui-button slot="actions" label=${close} @click=${this._rejectModal}>${close}</uui-button>
      </umb-body-layout>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      uui-box + uui-box {
        margin-top: var(--uui-size-layout-1);
      }

      dl {
        display: grid;
        gap: var(--uui-size-space-3);
        margin: 0;
      }

      dl > div {
        display: grid;
        grid-template-columns: 140px 1fr;
        gap: var(--uui-size-space-3);
      }

      dt {
        color: var(--uui-color-text-alt);
      }

      dd {
        margin: 0;
        overflow-wrap: anywhere;
      }

      ul {
        margin: 0;
        padding: 0;
        list-style: none;
      }

      /* White whatever the theme: that is what an email is designed for. */
      iframe {
        display: block;
        box-sizing: border-box;
        width: 100%;
        height: 480px;
        border: 1px solid var(--uui-color-divider);
        background: #fff;
      }

      pre {
        margin: 0;
        white-space: pre-wrap;
        overflow-wrap: anywhere;
      }

      .note {
        margin: var(--uui-size-space-3) 0 0;
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }
    `,
  ];
}

export default MailQueueEmailModalElement;

declare global {
  interface HTMLElementTagNameMap {
    "mail-queue-email-modal": MailQueueEmailModalElement;
  }
}
