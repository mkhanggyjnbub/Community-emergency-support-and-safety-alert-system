import { contactApi } from "../api/contactApi.js";

export const contactService = {
  async getContacts() {
    const contacts = await contactApi.getContacts();
    if (!Array.isArray(contacts)) {
      throw new Error("Unexpected contacts response.");
    }
    return contacts;
  },
};
