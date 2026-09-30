import { contactService } from "../services/contactService.js";

export function mountContactPage(root) {
  const loading = root.querySelector("[data-loading]");
  const error = root.querySelector("[data-error]");
  const retry = root.querySelector("[data-retry]");
  const empty = root.querySelector("[data-empty]");
  const list = root.querySelector("[data-list]");
  let pending = false;

  function render(contacts) {
    list.replaceChildren();
    empty.hidden = contacts.length !== 0;
    list.hidden = contacts.length === 0;
    for (const contact of contacts) {
      const item = document.createElement("li");
      item.className = "contacts__item";
      const heading = document.createElement("div");
      heading.className = "contacts__item-heading";
      const name = document.createElement("strong");
      name.textContent = contact.contactName || "Unnamed contact";
      heading.append(name);
      if (contact.notifyOnSos) {
        const badge = document.createElement("span");
        badge.className = "contacts__badge";
        badge.textContent = "SOS recipient";
        heading.append(badge);
      }
      item.append(heading);
      const methods = [contact.phoneNumber, contact.email].filter(Boolean);
      for (const method of methods) {
        const line = document.createElement("p");
        line.textContent = method;
        item.append(line);
      }
      if (methods.length === 0) {
        const line = document.createElement("p");
        line.textContent = "No phone number or email saved.";
        item.append(line);
      }
      list.append(item);
    }
  }

  async function load() {
    if (pending) return;
    pending = true;
    loading.hidden = false;
    error.hidden = true;
    empty.hidden = true;
    list.hidden = true;
    retry.disabled = true;
    try {
      render(await contactService.getContacts());
    } catch (failure) {
      empty.hidden = true;
      list.hidden = true;
      error.querySelector("[data-error-message]").textContent =
        failure?.status === 403
          ? "This account cannot view contacts."
          : "Failed to load contacts.";
      error.hidden = false;
    } finally {
      pending = false;
      loading.hidden = true;
      retry.disabled = false;
    }
  }

  retry.addEventListener("click", load);
  void load();
}
