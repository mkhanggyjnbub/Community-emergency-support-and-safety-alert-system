import { test } from "vitest";
import assert from "node:assert/strict";

const values = new Map([["accessToken", "test-token"]]);
globalThis.window = {
  location: new URL("http://localhost:8080/"),
  localStorage: {
    getItem: (key) => values.get(key) ?? null,
    setItem: (key, value) => values.set(key, value),
    removeItem: (key) => values.delete(key),
  },
};

const { contactService } = await import("../js/services/contactService.js");
const { contactApi } = await import("../js/api/contactApi.js");
const { contactSettingsApi } = await import("../js/api/contactSettingsApi.js");

test("contacts service sends authenticated GET and keeps the list contract", async () => {
  let request;
  globalThis.fetch = async (url, options) => {
    request = { url, options };
    return new Response(JSON.stringify([{
      contactId: "contact-id",
      contactName: "Emergency contact",
      phoneNumber: "+84901234567",
      email: null,
      notifyOnSos: true,
      priorityOrder: 1,
      updatedAt: "2026-10-01T00:00:00Z",
    }]));
  };

  const contacts = await contactService.getContacts();

  assert.equal(request.url, "http://localhost:5080/api/contacts");
  assert.equal(request.options.method, "GET");
  assert.equal(request.options.headers.Authorization, "Bearer test-token");
  assert.equal(contacts[0].notifyOnSos, true);
});

test("empty contacts response stays an empty list", async () => {
  globalThis.fetch = async () => new Response("[]");
  assert.deepEqual(await contactService.getContacts(), []);
});

test("web contact clients expose read-only operations", () => {
  assert.deepEqual(Object.keys(contactApi), ["getContacts"]);
  assert.deepEqual(Object.keys(contactSettingsApi), ["getSettings"]);
  assert.deepEqual(Object.keys(contactService), ["getContacts"]);
});

test("contacts service rejects HTTP errors and invalid payloads", async () => {
  globalThis.fetch = async () => new Response(JSON.stringify({ message: "Failed" }), {
    status: 500,
  });
  await assert.rejects(contactService.getContacts(), /Failed/);

  globalThis.fetch = async () => new Response(JSON.stringify({ data: [] }));
  await assert.rejects(contactService.getContacts(), /Unexpected contacts response/);
});
