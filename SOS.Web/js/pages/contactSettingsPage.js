import { contactSettingsService, normalizeContactPhone } from "../services/contactSettingsService.js";

export function mountContactSettingsPage(root) {
  const $ = (selector) => root.querySelector(selector);
  const loading = $("[data-loading]");
  const error = $("[data-error]");
  const content = $("[data-content]");
  const list = $("[data-list]");
  const message = $("[data-sms-content]");
  const saveButton = $("[data-save]");
  let snapshot;
  let draft = [];
  let pending = false;

  function friendlyError(failure, fallback) {
    if (failure?.status === 409) return "Cài đặt đã thay đổi. Vui lòng tải lại rồi thử lại.";
    if (failure?.status === 401 || failure?.status === 403) return "Phiên đăng nhập không còn hợp lệ. Vui lòng đăng nhập lại.";
    if (failure?.status >= 500 || /^API request failed/i.test(failure?.message || "")) return fallback;
    return failure?.message || fallback;
  }

  function normalize() {
    let priority = 0;
    for (const item of draft) item.priorityOrder = ++priority;
  }

  function element(tag, className, value) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (value !== undefined) node.textContent = value;
    return node;
  }

  function button(label, action, disabled = false) {
    const node = element("button", "", label);
    node.type = "button";
    node.disabled = disabled;
    node.addEventListener("click", action);
    return node;
  }

  function editContact(card, contact) {
    const editor = element("form", "contacts__editor");
    function field(label, name, value, type = "text") {
      const wrapper = element("label", "", label);
      const input = document.createElement("input");
      input.name = name;
      input.type = type;
      input.value = value || "";
      input.required = true;
      if (name === "contactName") input.maxLength = 150;
      wrapper.append(input);
      return wrapper;
    }
    editor.append(field("Tên liên hệ", "contactName", contact.contactName),
      field("Số điện thoại", "phoneNumber", contact.phoneNumber, "tel"));
    const actions = element("div", "contacts__controls");
    const submit = element("button", "", "Áp dụng");
    submit.type = "submit";
    actions.append(submit, button("Hủy sửa", render));
    editor.append(actions);
    editor.addEventListener("submit", (event) => {
      event.preventDefault();
      const name = editor.elements.contactName.value.trim();
      const phone = normalizeContactPhone(editor.elements.phoneNumber.value.trim());
      if (!name || !phone) {
        editor.elements.phoneNumber.setCustomValidity("Số điện thoại không hợp lệ.");
        editor.reportValidity();
        return;
      }
      if (draft.some((item) => item !== contact && normalizeContactPhone(item.phoneNumber) === phone)) {
        editor.elements.phoneNumber.setCustomValidity("Số điện thoại đã có trong danh sách.");
        editor.reportValidity();
        return;
      }
      contact.contactName = name;
      contact.phoneNumber = phone;
      render();
    });
    editor.elements.phoneNumber.addEventListener("input", () =>
      editor.elements.phoneNumber.setCustomValidity(""));
    card.replaceChildren(editor);
    editor.elements.contactName.focus();
  }

  function render() {
    normalize();
    list.replaceChildren();
    $("[data-counter]").textContent = `${draft.length} số`;
    const sms = draft.filter((item) => item.smsEnabled).length;
    const calls = draft.filter((item) => item.callEnabled).length;
    $("[data-summary]").textContent = `Đã chọn SMS: ${sms} số. Đã chọn Gọi: ${calls} số.`;
    $("[data-warning]").hidden = sms + calls > 0;
    $("[data-empty]").hidden = draft.length > 0;
    for (const contact of draft) {
      const card = element("li", "contacts__item");
      const heading = element("div", "contacts__item-heading");
      heading.append(element("span", "contacts__avatar", "👤"));
      const identity = element("div");
      identity.append(element("strong", "", contact.contactName),
        element("p", "", contact.phoneNumber || contact.email || "Chưa có số điện thoại"));
      heading.append(identity, button("Sửa", () => editContact(card, contact)), button("Xóa", () => {
        draft = draft.filter((item) => item !== contact); render();
      }));
      card.append(heading);
      card.append(element("p", "contacts__status",
        `SMS: ${contact.smsEnabled ? "Bật" : "Tắt"} · Gọi: ${contact.callEnabled ? "Bật" : "Tắt"}`));
      card.append(element("p", "contacts__status",
        `Báo SOS: ${contact.smsEnabled || contact.callEnabled ? "Bật" : "Tắt"} · Chia sẻ vị trí: ${contact.shareLocation ? "Bật" : "Tắt"}`));
      card.append(element("p", "contacts__status",
        `Thứ tự ưu tiên: ${contact.priorityOrder}`));
      const controls = element("div", "contacts__controls");
      for (const [label, key] of [["SMS", "smsEnabled"], ["Gọi", "callEnabled"], ["Chia sẻ vị trí", "shareLocation"]]) {
        const wrapper = element("label", "contacts__toggle");
        const input = document.createElement("input");
        input.type = "checkbox";
        input.checked = contact[key];
        input.disabled = !contact.phoneNumber;
        input.addEventListener("change", () => { contact[key] = input.checked; render(); });
        wrapper.append(input, document.createTextNode(label));
        controls.append(wrapper);
      }
      const position = draft.indexOf(contact);
      for (const [label, step] of [["Lên trên", -1], ["Xuống dưới", 1]]) {
        controls.append(button(label, () => {
          [draft[position], draft[position + step]] =
            [draft[position + step], draft[position]];
          render();
        }, position + step < 0 || position + step >= draft.length));
      }
      card.append(controls);
      list.append(card);
    }
  }

  function restore() {
    draft = snapshot.contacts.map((item) => ({ ...item }));
    message.value = snapshot.smsContent;
    render();
  }

  async function load() {
    if (pending) return;
    pending = true;
    loading.hidden = false;
    error.hidden = true;
    content.hidden = true;
    try {
      snapshot = await contactSettingsService.getSettings();
      restore();
      content.hidden = false;
    } catch (failure) {
      $("[data-error-message]").textContent = friendlyError(failure, "Không thể tải cài đặt liên hệ. Vui lòng thử lại.");
      error.hidden = false;
    } finally {
      pending = false;
      loading.hidden = true;
    }
  }

  $("[data-add-form]").addEventListener("submit", (event) => {
    event.preventDefault();
    const form = event.currentTarget;
    const name = form.elements.contactName.value.trim();
    const phone = form.elements.phoneNumber.value.trim();
    if (!name || !phone) return;
    const normalized = normalizeContactPhone(phone);
    if (!normalized) {
      form.elements.phoneNumber.setCustomValidity("Số điện thoại không hợp lệ.");
      form.reportValidity(); return;
    }
    if (draft.some((item) => normalizeContactPhone(item.phoneNumber) === normalized)) {
      form.elements.phoneNumber.setCustomValidity("Số điện thoại đã có trong danh sách.");
      form.reportValidity(); return;
    }
    form.elements.phoneNumber.setCustomValidity("");
    draft.push({ contactId: null, contactName: name, phoneNumber: normalized,
      smsEnabled: true, callEnabled: false, shareLocation: false, priorityOrder: 0 });
    form.reset();
    render();
  });
  $("[data-add-form] input[name=phoneNumber]").addEventListener("input", (event) =>
    event.target.setCustomValidity(""));
  $("[data-cancel]").addEventListener("click", restore);
  $("[data-retry]").addEventListener("click", load);
  saveButton.addEventListener("click", async () => {
    if (pending) return;
    pending = true;
    saveButton.disabled = true;
    saveButton.textContent = "Đang lưu…";
    try {
      snapshot = await contactSettingsService.saveSettings(snapshot, draft, message.value);
      restore();
      error.hidden = true;
    } catch (failure) {
      $("[data-error-message]").textContent = friendlyError(failure, "Không thể lưu cài đặt. Vui lòng thử lại.");
      error.hidden = false;
    } finally {
      pending = false;
      saveButton.disabled = false;
      saveButton.textContent = "Lưu";
    }
  });
  void load();
}
