import { contactService } from "../services/contactService.js";

/** Legacy list mount kept read-only for pages that still import it. */
export function mountContactPage(root) {
  const list = root.querySelector("[data-list]");
  const loading = root.querySelector("[data-loading]");
  const error = root.querySelector("[data-error]");

  async function load() {
    loading.hidden = false;
    error.hidden = true;
    try {
      const contacts = await contactService.getContacts();
      list.replaceChildren(...contacts.map((contact) => {
        const item = document.createElement("li");
        item.className = "contacts__item";
        const name = document.createElement("strong");
        name.textContent = contact.contactName;
        const detail = document.createElement("p");
        detail.textContent = contact.phoneNumber || contact.email || "Chưa có số điện thoại";
        item.append(name, detail);
        return item;
      }));
      root.querySelector("[data-counter]").textContent = `${contacts.length} liên hệ`;
      root.querySelector("[data-empty]").hidden = contacts.length > 0;
    } catch (failure) {
      root.querySelector("[data-error-message]").textContent = failure?.message || "Không thể tải liên hệ.";
      error.hidden = false;
    } finally {
      loading.hidden = true;
    }
  }

  root.querySelector("[data-retry]").addEventListener("click", load);
  void load();
}
