/**
 * Turns an email's HTML into a document that is safe to show in an iframe.
 *
 * The HTML is untrusted: a form notification contains whatever a visitor typed. What keeps it away
 * from the backoffice is the empty `sandbox` attribute on the iframe, which denies it scripts, forms
 * and the page's origin. This adds two things a sandbox does not do:
 *
 * - The policy blocks everything remote, so opening an email does not tell its sender (or a visitor
 *   who put an image in a form) that an administrator is reading it.
 * - Links lose their address. A sandboxed frame may still navigate itself, and following somebody's
 *   password reset link by accident should not be possible. The address moves to the tooltip.
 */
export function toPreviewDocument(body: string): string {
  // Parsing this way never runs scripts and never loads anything.
  const parsed = new DOMParser().parseFromString(body, "text/html");

  parsed.querySelectorAll("base, meta").forEach((element) => element.remove());
  parsed.querySelectorAll("a, area").forEach((link) => {
    const href = link.getAttribute("href") ?? link.getAttribute("xlink:href");
    link.removeAttribute("href");
    link.removeAttribute("xlink:href");
    if (href) link.setAttribute("title", href);
  });

  const policy = parsed.createElement("meta");
  policy.httpEquiv = "Content-Security-Policy";
  policy.content = "default-src 'none'; style-src 'unsafe-inline'; img-src data:; font-src data:";
  parsed.head.prepend(policy);

  return `<!doctype html>${parsed.documentElement.outerHTML}`;
}
