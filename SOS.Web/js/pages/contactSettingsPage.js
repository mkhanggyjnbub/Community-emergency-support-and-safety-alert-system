import { contactSettingsService } from "../services/contactSettingsService.js";

export function mountContactSettingsPage(root) {
  const $ = (selector) => root.querySelector(selector);
  const loading = $("[data-loading]");
  const error = $("[data-error]");
  const content = $("[data-content]");
  const list = $("[data-list]");
  let pending = false;

  function element(tag, className, value) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (value !== undefined) node.textContent = value;
    return node;
  }

  function friendlyError(failure) {
    if (failure?.status === 401 || failure?.status === 403) {
      return "Your session is no longer valid. Please log in again.";
    }
    return failure?.status >= 500 || /^API request failed/i.test(failure?.message || "")
      ? "Could not load contact information. Please try again."
      : failure?.message || "Could not load contact information.";
  }

  function render(settings) {
    list.replaceChildren();
    $("[data-counter]").textContent = `${settings.contacts.length} contacts`;
    const sms = settings.contacts.filter((item) => item.smsEnabled).length;
    const calls = settings.contacts.filter((item) => item.callEnabled).length;
    $("[data-summary]").textContent = `Receive SMS: ${sms} contacts · Receive calls: ${calls} contacts.`;
    $("[data-warning]").hidden = sms + calls > 0;
    $("[data-empty]").hidden = settings.contacts.length > 0;
    $("[data-sms-content]").textContent = settings.smsContent?.trim() || "No SMS message has been configured.";

    for (const contact of settings.contacts) {
      const card = element("li", "contacts__item");
      const heading = element("div", "contacts__item-heading");
      const avatar = element("span", "contacts__avatar", contact.contactName?.trim()?.charAt(0)?.toUpperCase() || "L");
      avatar.setAttribute("aria-hidden", "true");
      const identity = element("div");
      identity.append(element("strong", "", contact.contactName),
        element("p", "", contact.phoneNumber || contact.email || "No phone number"));
      heading.append(avatar, identity);
      card.append(heading,
        element("p", "contacts__status", `SMS: ${contact.smsEnabled ? "On" : "Off"} · Calls: ${contact.callEnabled ? "On" : "Off"}`),
        element("p", "contacts__status", `Location sharing: ${contact.shareLocation ? "On" : "Off"} · Priority: ${contact.priorityOrder}`));
      list.append(card);
    }
  }

  async function load() {
    if (pending) return;
    pending = true;
    loading.hidden = false;
    error.hidden = true;
    content.hidden = true;
    try {
      render(await contactSettingsService.getSettings());
      content.hidden = false;
    } catch (failure) {
      $("[data-error-message]").textContent = friendlyError(failure);
      error.hidden = false;
    } finally {
      pending = false;
      loading.hidden = true;
    }
  }

  $("[data-retry]").addEventListener("click", load);
  void load();
}
