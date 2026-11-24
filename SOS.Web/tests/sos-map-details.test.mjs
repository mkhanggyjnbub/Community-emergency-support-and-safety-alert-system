// @vitest-environment jsdom
import { expect, test } from "vitest";
import { createSosRequestDetails } from "../js/pages/mapPage.js";

test("SOS map details show only sender, phone, and the SOS image", () => {
  const details = createSosRequestDetails({
    requesterName: "Nguyen An",
    requesterPhoneNumber: "0909123456",
    requesterAvatarUrl: "https://example.test/avatar.jpg",
    sosImageUrl: "https://example.test/sos.jpg",
    status: "active",
    triggeredAt: "2026-11-24T08:00:00Z",
  });

  expect(details.querySelector("img")?.src).toBe("https://example.test/sos.jpg");
  expect(details.textContent).toContain("Nguyen An");
  expect(details.textContent).toContain("0909123456");
  expect(details.textContent).not.toContain("active");
  expect(details.textContent).not.toContain("2026");
});

test("SOS map details fall back to the requester avatar", () => {
  const details = createSosRequestDetails({
    requesterName: "Tran Minh",
    requesterAvatarUrl: "https://example.test/avatar.jpg",
  });

  expect(details.querySelector("img")?.src).toBe("https://example.test/avatar.jpg");
  expect(details.textContent).toContain("Not provided");
});
