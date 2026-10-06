import { contactApi } from "../api/contactApi.js";
import { normalizeContactPhone } from "../utils/contactPhone.js";

export const contactService = {
  async getContacts() {
    const contacts = await contactApi.getContacts();
    if (!Array.isArray(contacts)) {
      throw new Error("Unexpected contacts response.");
    }
    return contacts;
  },
  async createContact(contactName, phoneNumber) {
    return contactApi.createContact(normalizeMutation(contactName, phoneNumber));
  },
  async updateContact(contactId, contactName, phoneNumber) {
    return contactApi.updateContact(contactId, normalizeMutation(contactName, phoneNumber));
  },
  deleteContact: (contactId) => contactApi.deleteContact(contactId),
};

function normalizeMutation(contactName, phoneNumber) {
  const name = contactName?.trim();
  const phone = normalizeContactPhone(phoneNumber);
  if (!name || name.length > 150) throw new Error("Tên liên hệ phải có 1–150 ký tự.");
  if (!phone) throw new Error("Số điện thoại không hợp lệ.");
  return { contactName: name, phoneNumber: phone };
}
