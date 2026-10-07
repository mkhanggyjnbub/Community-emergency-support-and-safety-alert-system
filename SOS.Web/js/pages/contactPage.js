import { contactService } from "../services/contactService.js";

export function mountContactPage(root) {
  const $ = (selector) => root.querySelector(selector);
  const list = $("[data-list]");
  const form = $("[data-add-form]");
  const loading = $("[data-loading]");
  const error = $("[data-error]");
  const feedback = $("[data-feedback]");
  let pending = false;

  function showError(failure) {
    $("[data-error-message]").textContent = failure?.message || "Không thể xử lý liên hệ.";
    error.hidden = false;
  }

  function field(label, name, value, type = "text") {
    const wrapper = document.createElement("label");
    wrapper.textContent = label;
    const input = document.createElement("input");
    input.name = name;
    input.type = type;
    input.required = true;
    input.value = value || "";
    if (name === "contactName") input.maxLength = 150;
    wrapper.append(input);
    return wrapper;
  }

  function render(contacts) {
    list.replaceChildren();
    $("[data-counter]").textContent = `${contacts.length} liên hệ`;
    $("[data-empty]").hidden = contacts.length > 0;
    for (const contact of contacts) {
      const card = document.createElement("li");
      card.className = "contacts__item";
      const name = document.createElement("strong");
      name.textContent = contact.contactName;
      const phone = document.createElement("p");
      phone.textContent = contact.phoneNumber || "Chưa có số điện thoại";
      card.append(name, phone);
      const settings = document.createElement("p");
      settings.textContent = `SOS: ${contact.notifyOnSos ? "on" : "off"} · Location: ${contact.shareLocation ? "on" : "off"}`;
      card.append(settings);
      if (contact.email) {
        const email = document.createElement("p");
        email.textContent = contact.email;
        card.append(email);
      }
      const actions = document.createElement("div");
      actions.className = "contacts__controls";
      const edit = document.createElement("button");
      edit.type = "button";
      edit.textContent = "Sửa";
      edit.addEventListener("click", () => editContact(card, contact));
      const remove = document.createElement("button");
      remove.type = "button";
      remove.textContent = "Xóa";
      remove.addEventListener("click", () => {
        if (window.confirm(`Xóa liên hệ ${contact.contactName}?`)) {
          void mutate(() => contactService.deleteContact(contact.contactId), "Đã xóa liên hệ.");
        }
      });
      actions.append(edit, remove);
      card.append(actions);
      list.append(card);
    }
  }

  function editContact(card, contact) {
    if (pending) return;
    const editor = document.createElement("form");
    editor.className = "contacts__editor";
    editor.append(field("Tên liên hệ", "contactName", contact.contactName),
      field("Số điện thoại", "phoneNumber", contact.phoneNumber, "tel"));
    const actions = document.createElement("div");
    actions.className = "contacts__controls";
    const save = document.createElement("button");
    save.type = "submit";
    save.textContent = "Lưu";
    const cancel = document.createElement("button");
    cancel.type = "button";
    cancel.textContent = "Hủy";
    cancel.addEventListener("click", () => void load());
    actions.append(save, cancel);
    editor.append(actions);
    editor.addEventListener("submit", (event) => {
      event.preventDefault();
      void mutate(() => contactService.updateContact(contact.contactId,
        editor.elements.contactName.value, editor.elements.phoneNumber.value), "Đã cập nhật liên hệ.");
    });
    card.replaceChildren(editor);
    editor.elements.contactName.focus();
  }

  async function load() {
    loading.hidden = false;
    error.hidden = true;
    try {
      render(await contactService.getContacts());
      return true;
    } catch (failure) {
      showError(failure);
      return false;
    } finally {
      loading.hidden = true;
    }
  }

  async function mutate(action, message) {
    if (pending) return false;
    pending = true;
    form.querySelector("button").disabled = true;
    error.hidden = true;
    feedback.hidden = true;
    try {
      await action();
      if (!await load()) return false;
      feedback.textContent = message;
      feedback.hidden = false;
      return true;
    } catch (failure) {
      showError(failure);
      return false;
    } finally {
      pending = false;
      form.querySelector("button").disabled = false;
    }
  }

  form.addEventListener("submit", (event) => {
    event.preventDefault();
    const name = form.elements.contactName.value;
    const phone = form.elements.phoneNumber.value;
    void mutate(() => contactService.createContact(name, phone), "Đã thêm liên hệ.")
      .then((saved) => { if (saved) form.reset(); });
  });
  $("[data-retry]").addEventListener("click", () => void load());
  void load();
}
