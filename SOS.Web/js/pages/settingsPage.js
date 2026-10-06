import { contactSettingsService } from "../services/contactSettingsService.js";

export function mountSettingsPage(root) {
  const summary = root.querySelector("[data-contact-summary]");
  const error = root.querySelector("[data-contact-error]");
  const retry = root.querySelector("[data-contact-retry]");
  let loading = false;

  async function loadSummary() {
    if (loading) return;
    loading = true;
    retry.disabled = true;
    error.hidden = true;
    try {
      const settings = await contactSettingsService.getSettings();
      const sms = settings.contacts.filter((item) => item.smsEnabled).length;
      const calls = settings.contacts.filter((item) => item.callEnabled).length;
      const selected = settings.contacts.filter((item) => item.smsEnabled || item.callEnabled).length;
      summary.textContent = `Đã chọn ${selected} số SOS. SMS: ${sms}, Gọi: ${calls}.`;
    } catch {
      summary.textContent = "Chưa tải được cài đặt liên hệ.";
      error.hidden = false;
    } finally {
      loading = false;
      retry.disabled = false;
    }
  }

  retry.addEventListener("click", loadSummary);
  void loadSummary();
}
