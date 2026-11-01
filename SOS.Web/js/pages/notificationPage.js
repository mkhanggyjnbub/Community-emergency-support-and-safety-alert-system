import { notificationService } from "../services/notificationService.js";
import { safetyCircleService } from "../services/safetyCircleService.js";
import { createModal } from "../components/modal.js";
import { formatter } from "../utils/formatter.js";
import { createSosProfileTrigger } from '../components/sosUserProfile.js';

function makeElement(tag, className, text) {
  const element = document.createElement(tag);
  if (className) element.className = className;
  if (text !== undefined) element.textContent = text;
  return element;
}

function safetyCircleUrl() {
  return new URL("../../pages/safety-circle/safety-circle.html", import.meta.url).href;
}

function displayValue(value) {
  return typeof value === "string" && value.trim() ? value.trim() : "Not provided";
}

export function mountNotificationPage(root, loginUrl) {
  const loading = root.querySelector("[data-loading]");
  const error = root.querySelector("[data-error]");
  const errorMessage = root.querySelector("[data-error-message]");
  const retry = root.querySelector("[data-retry]");
  const signIn = root.querySelector("[data-sign-in]");
  signIn.href = loginUrl;
  const empty = root.querySelector("[data-empty]");
  const list = root.querySelector("[data-list]");
  let loadSequence = 0;

  function render(notifications) {
    list.replaceChildren();
    const seen = new Set();
    for (const notification of notifications) {
      if (seen.has(notification.notificationId)) continue;
      seen.add(notification.notificationId);
      const item = makeElement("li");
      const button = makeElement("button", "notification-item");
      button.type = "button";
      if (!notification.isRead) button.classList.add("notification-item--unread");
      button.append(
        makeElement("span", "notification-item__title", notification.title),
        makeElement("span", "notification-item__meta",
          `${notification.notificationType} · ${formatter.dateTime(notification.createdAt)} · ${notification.isRead ? "Read" : "Unread"}`),
        makeElement("span", "notification-item__summary", notification.summary),
      );
      button.addEventListener("click", () => openDetail(notification.notificationId, button));
      item.append(button);
      list.append(item);
    }
    empty.hidden = seen.size > 0;
    list.hidden = seen.size === 0;
  }

  async function load() {
    const sequence = ++loadSequence;
    loading.hidden = false;
    error.hidden = true;
    try {
      const notifications = await notificationService.listNotifications();
      if (sequence !== loadSequence) return;
      if (!Array.isArray(notifications)) throw new Error("Invalid notification response.");
      render(notifications);
    } catch (requestError) {
      if (sequence !== loadSequence) return;
      list.hidden = true;
      empty.hidden = true;
      error.hidden = false;
      errorMessage.textContent = requestError?.status === 401
        ? "Your session has expired. Please sign in again."
        : requestError?.status === 403
          ? "You do not have access to notifications."
          : "Unable to load notifications.";
      retry.hidden = requestError?.status === 401 || requestError?.status === 403;
      signIn.hidden = requestError?.status !== 401;
    } finally {
      if (sequence === loadSequence) loading.hidden = true;
    }
  }

  async function openDetail(notificationId, trigger) {
    const dialog = createModal({ title: "Notification details", content: "Loading notification…" });
    dialog.classList.add("notification-detail");
    const content = dialog.querySelector(".modal__content");
    const close = makeElement("button", "btn-outline", "Close");
    close.type = "button";
    close.addEventListener("click", () => dialog.close());
    dialog.append(close);
    document.body.append(dialog);
    dialog.addEventListener("close", () => {
      dialog.remove();
      if (trigger.isConnected) trigger.focus();
    }, { once: true });
    dialog.showModal();

    try {
      const detail = await notificationService.getNotificationDetail(notificationId);
      if (!dialog.isConnected) return;
      dialog.querySelector("h2").textContent = detail.title;
      content.replaceChildren(
        makeElement("p", "notification-item__meta",
          `${detail.notificationType} · ${formatter.dateTime(detail.createdAt)}${detail.isExpired ? " · Expired" : ""}`),
        makeElement("p", "notification-detail__content", detail.content),
      );
      if (detail.notificationType === 'sos_alert' && detail.targetType === 'sos_request' && detail.targetId && !detail.isExpired) {
        const victim = await createSosProfileTrigger(detail.targetId, notificationId);
        if (!dialog.isConnected) return;
        content.prepend(victim);
      }
      if (detail.safetyCircleRequest) {
        const request = detail.safetyCircleRequest;
        const profile = makeElement("section", "notification-detail__profile");
        const identity = makeElement("div", "notification-detail__identity");
        if (request.avatarUrl) {
          const avatar = makeElement("img", "notification-detail__avatar");
          avatar.src = request.avatarUrl;
          avatar.alt = "";
          identity.append(avatar);
        } else {
          identity.append(makeElement("span", "notification-detail__avatar notification-detail__avatar--fallback", "👤"));
        }
        identity.append(makeElement("strong", "", request.fullName));
        const facts = makeElement("dl", "notification-detail__facts");
        for (const [label, value] of [
          ["Gender", displayValue(request.gender)],
          ["Age", request.age ?? "Not provided"],
          ["Phone", displayValue(request.phoneNumber)],
          ["Status", request.status],
        ]) {
          facts.append(makeElement("dt", "", label), makeElement("dd", "", String(value)));
        }
        profile.append(identity, facts);
        content.append(profile);

        if (request.canReview) {
          const validation = makeElement("p", "notification-detail__error");
          validation.hidden = true;
          validation.setAttribute("role", "alert");
          const actions = makeElement("div", "notification-detail__actions");
          const decline = makeElement("button", "btn-outline", "Decline");
          const approve = makeElement("button", "", "Approve");
          decline.type = approve.type = "button";
          async function review(accepted) {
            decline.disabled = approve.disabled = true;
            validation.hidden = true;
            try {
              if (accepted) await safetyCircleService.approveJoinRequest(request.circleMemberId);
              else await safetyCircleService.declineJoinRequest(request.circleMemberId);
              content.replaceChildren(makeElement("p", "notification-detail__content",
                accepted
                  ? `${request.fullName} was approved and joined your Safety Circle.`
                  : `${request.fullName}'s request was declined.`));
              const circleLink = makeElement("a", "", "Go to Safety Circle");
              circleLink.href = safetyCircleUrl();
              content.append(circleLink);
              void load();
            } catch (reviewError) {
              validation.textContent = reviewError?.status === 404
                ? "This request has already been reviewed."
                : "Unable to review this request. Please try again.";
              validation.hidden = false;
              decline.disabled = approve.disabled = false;
            }
          }
          decline.addEventListener("click", () => review(false));
          approve.addEventListener("click", () => review(true));
          actions.append(decline, approve);
          content.append(validation, actions);
        }
      }
      if (detail.safetyCircleRemoval) {
        const removal = detail.safetyCircleRemoval;
        const profile = makeElement("section", "notification-detail__profile");
        profile.append(makeElement("p", "notification-item__meta", "Removed by"));
        const identity = makeElement("div", "notification-detail__identity");
        if (removal.avatarUrl) {
          const avatar = makeElement("img", "notification-detail__avatar");
          avatar.src = removal.avatarUrl;
          avatar.alt = "";
          identity.append(avatar);
        } else {
          identity.append(makeElement("span", "notification-detail__avatar notification-detail__avatar--fallback", "👤"));
        }
        identity.append(makeElement("strong", "", removal.fullName));
        const facts = makeElement("dl", "notification-detail__facts");
        for (const [label, value] of [
          ["Gender", displayValue(removal.gender)],
          ["Age", removal.age ?? "Not provided"],
          ["Phone", displayValue(removal.phoneNumber)],
          ["Removed at", formatter.dateTime(removal.removedAt)],
        ]) {
          facts.append(makeElement("dt", "", label), makeElement("dd", "", String(value)));
        }
        profile.append(identity, facts);
        content.append(profile);
      }
      if (["safety_circle_request_result", "safety_circle_member_joined"].includes(detail.notificationType)) {
        const actions = makeElement("div", "notification-detail__actions");
        const link = makeElement("a", "", "Go to Safety Circle");
        link.href = safetyCircleUrl();
        actions.append(link);
        content.append(actions);
      }
      document.dispatchEvent(new Event("sos:notification-read"));
      void load();
    } catch (requestError) {
      if (!dialog.isConnected) return;
      content.textContent = requestError?.status === 404
        ? "This notification is no longer available."
        : requestError?.status === 401
          ? "Your session has expired. Please sign in again."
          : requestError?.status === 403
            ? "You do not have access to this notification."
            : "Unable to load notification details. Please try again.";
      if (![401, 403, 404].includes(requestError?.status)) {
        const retryDetail = makeElement("button", "", "Retry");
        retryDetail.type = "button";
        retryDetail.addEventListener("click", () => {
          dialog.close();
          window.setTimeout(() => openDetail(notificationId, trigger), 0);
        });
        content.append(retryDetail);
      }
    }
  }

  retry.addEventListener("click", load);
  document.addEventListener("sos:notification-received", load);
  document.addEventListener("sos:notification-sync", load);
  void load();
}
