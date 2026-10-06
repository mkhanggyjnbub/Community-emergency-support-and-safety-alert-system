import { contactSettingsApi } from "../api/contactSettingsApi.js";
import { normalizeContactPhone } from "../utils/contactPhone.js";

export { normalizeContactPhone };

export const contactSettingsService = {
  getSettings: () => contactSettingsApi.getSettings(),
  async saveSettings(snapshot, contacts, smsContent) {
    if (smsContent.length > 2000) throw new Error("Nội dung SMS tối đa 2000 ký tự.");
    const seen = new Set();
    const order = contacts.map((item) => item.priorityOrder).sort((a, b) => a - b);
    if (order.some((value, index) => value !== index + 1)) {
      throw new Error("Thứ tự ưu tiên không hợp lệ.");
    }
    for (const item of contacts) {
      if (!item.contactName.trim() || item.contactName.length > 150) {
        throw new Error("Tên liên hệ phải có 1–150 ký tự.");
      }
      if (item.phoneNumber) {
        const phone = normalizeContactPhone(item.phoneNumber);
        if (!phone) throw new Error("Số điện thoại không hợp lệ.");
        if (seen.has(phone)) throw new Error("Số điện thoại đã có trong danh sách.");
        seen.add(phone);
        item.phoneNumber = phone;
      } else if (!item.contactId || item.smsEnabled || item.callEnabled) {
        throw new Error("Liên hệ nhận SMS hoặc Gọi cần số điện thoại.");
      }
    }
    return contactSettingsApi.saveSettings({
      settingsUpdatedAt: snapshot.settingsUpdatedAt,
      smsContent,
      contacts: contacts.map(({ contactId, contactName, phoneNumber,
        smsEnabled, callEnabled, shareLocation, priorityOrder }) => ({
        contactId, contactName, phoneNumber, smsEnabled, callEnabled, shareLocation, priorityOrder,
      })),
    });
  },
};
