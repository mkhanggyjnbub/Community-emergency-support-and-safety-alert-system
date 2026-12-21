import { notificationService } from "../services/notificationService.js";
import { safetyCircleService } from "../services/safetyCircleService.js";
import { createModal } from "../components/modal.js";
import { formatter } from "../utils/formatter.js";
import { canEditScheduledNotification } from "../utils/notificationSchedule.js";
import { createSosProfileTrigger } from '../components/sosUserProfile.js';
import { confirmAction, showNotice, showToast } from '../components/systemDialog.js';

const NOTIFICATION_PAGE_SIZE = 10;

function makeElement(tag, className, text) {
  const element = document.createElement(tag);
  if (className) element.className = className;
  if (text !== undefined) element.textContent = text;
  return element;
}

function safetyCircleUrl() {
  return new URL("../../pages/safety-circle/safety-circle.html", import.meta.url).href;
}

function credibilityUrl(parameters = {}) {
  const url = new URL("../../pages/profile/credibility_management.html", import.meta.url);
  for (const [key, value] of Object.entries(parameters)) url.searchParams.set(key, value);
  return url.href;
}

function supportPointUrl(parameters = {}) {
  const url = new URL("../../pages/profile/support_point_management.html", import.meta.url);
  for (const [key, value] of Object.entries(parameters)) url.searchParams.set(key, value);
  return url.href;
}

function restoreReviewUrl(detail, restoreType) {
  if (!detail.targetId) return null;
  const url = new URL("../../pages/credibility/restore-requests.html", import.meta.url);
  url.searchParams.set("request", detail.targetId);
  url.searchParams.set("type", restoreType);
  return url.href;
}

function notificationAction(detail) {
  switch (detail.notificationType) {
    case "credibility_point_changed":
      return { label: "View credibility history", href: credibilityUrl({ tab: "history" }) };
    case "credibility_access_changed":
      return { label: "View access status", href: credibilityUrl({ tab: "access" }) };
    case "support_point_changed":
      return { label: "View Support Point history", href: supportPointUrl({ tab: "history" }) };
    case "credibility_restore_reviewed":
      return { label: "View restore request", href: credibilityUrl({ tab: "restore" }) };
    case "support_restore_reviewed":
      return { label: "View restore request", href: supportPointUrl({ tab: "restore" }) };
    case "violation_penalty_applied":
      return { label: "View point history", href: credibilityUrl({ tab: "history" }) };
    case "penalty_appeal_submitted": {
      const url = new URL("../../pages/credibility/restore-requests.html", import.meta.url);
      if (detail.targetId) url.searchParams.set("appeal", detail.targetId);
      return { label: "View appeal", href: url.href };
    }
    case "credibility_restore_requested": {
      const href = restoreReviewUrl(detail, "credibility");
      return href ? { label: "Review request", href } : null;
    }
    case "support_restore_requested": {
      const href = restoreReviewUrl(detail, "support");
      return href ? { label: "Review request", href } : null;
    }
    default:
      return null;
  }
}

function displayValue(value) {
  return typeof value === "string" && value.trim() ? value.trim() : "Not provided";
}

export function mountNotificationPage(root, loginUrl, session) {
  const loading = root.querySelector("[data-loading]");
  const error = root.querySelector("[data-error]");
  const errorMessage = root.querySelector("[data-error-message]");
  const retry = root.querySelector("[data-retry]");
  const signIn = root.querySelector("[data-sign-in]");
  signIn.href = loginUrl;
  const empty = root.querySelector("[data-empty]");
  const list = root.querySelector("[data-list]");
  const listPanel = root.querySelector("[data-list-panel]");
  const filters = root.querySelector("[data-filters]");
  const filterForms = Object.fromEntries(
    [...root.querySelectorAll("[data-filter-view]")].map(form => [form.dataset.filterView, form]),
  );
  const pagination = root.querySelector("[data-pagination]");
  const previousPage = root.querySelector("[data-page-previous]");
  const nextPage = root.querySelector("[data-page-next]");
  const pageSummary = root.querySelector("[data-page-summary]");
  const notificationTabs = root.querySelector(".notification-tabs");
  const tabs = [...root.querySelectorAll("[data-tab]")];
  const createdTab = root.querySelector('[data-tab="created"]');
  const createButton = root.querySelector("[data-create]");
  const compose = document.querySelector("[data-compose]");
  const composeForm = compose?.querySelector("[data-compose-form]");
  const isStaff = session?.loginType === "STAFF";
  const canCreate = isStaff && ["Administrator", "Dispatcher"].includes(session?.role);
  let currentView = "received";
  let editingId = null;
  let addressOptions = null;
  let loadSequence = 0;
  let silentLoadPending = false;
  let editExpiryTimers = [];
  let searchTimer = null;
  const viewState = {
    received: { notifications: [], page: 1, totalPages: 0, totalCount: 0 },
    created: { notifications: [], page: 1, totalPages: 0, totalCount: 0 },
  };

  notificationTabs.hidden = !isStaff;

  if (canCreate) {
    listPanel.classList.add("notification-list-panel--managed");
    createdTab.hidden = false;
    createButton.hidden = false;
    filters.hidden = false;
    createButton.textContent = session.role === "Dispatcher" ? "Create Emergency Notification" : "Create Notification";
  }

  function hasActiveFilters() {
    const form = filterForms[currentView];
    if (!form) return false;
    return [...new FormData(form)].some(([name, value]) =>
      value !== "" && value !== "all" && !(name === "dateType" && value === "created"));
  }

  function render(result) {
    editExpiryTimers.forEach(timer => window.clearTimeout(timer));
    editExpiryTimers = [];
    const state = viewState[currentView];
    state.notifications = result.items;
    state.page = result.page;
    state.totalPages = result.totalPages;
    state.totalCount = result.totalCount;
    list.replaceChildren();
    for (const notification of result.items) {
      const item = makeElement("li");
      const button = makeElement("button", "notification-item");
      button.type = "button";
      if (currentView === "received") {
        button.classList.add("notification-item--received");
        if (!notification.isRead) {
          button.classList.add("notification-item--unread");
          item.classList.add("notification-list__item--unread");
        }
        button.append(
          makeElement("span", "notification-item__title", notification.title),
          makeElement("span", "notification-item__sender", `From: ${notification.senderName} (${notification.senderRole})`),
          makeElement("span", "notification-item__type", notification.notificationType),
          makeElement("span", "notification-item__received", receivedTimeSummary(notification)),
          makeElement("span", `notification-item__read-state notification-item__read-state--${notification.isRead ? "read" : "unread"}`,
            notification.isRead ? "Read" : "Unread"),
        );
        button.addEventListener("click", () => openDetail(notification, button));
        item.append(button);
      } else {
        button.classList.add("notification-item--created");
        button.append(
          makeElement("span", "notification-item__title", notification.title),
          makeElement("span", "notification-item__meta notification-item__meta--delivery",
            `${notification.sendingType === "scheduled" ? "Scheduled" : "Immediate"} · ${notification.notificationType} · ${notification.targetAudiences.join(", ")} · ${notification.recipientCount} recipients`),
          makeElement("span", "notification-item__sender", `Created by: ${notification.senderName} (${notification.senderRole})`),
        );
        const timeSummary = createdTimeSummary(notification);
        if (timeSummary) {
          button.append(makeElement("span", "notification-item__meta notification-item__meta--time", timeSummary));
        }
        button.append(makeElement("span", `notification-status notification-status--${notification.lifecycleStatus}`, notification.lifecycleStatus));
        button.addEventListener("click", () => openCreatedDetail(notification, button));
        item.append(button);
      }

      const actions = makeElement("div", "notification-item__actions");
      if (currentView === "created" && canEditScheduledNotification(notification)) {
        const edit = makeElement("button", "btn-outline notification-item__edit", "Edit");
        edit.type = "button";
        edit.addEventListener("click", () => openCompose(notification));
        actions.append(edit);
        const remaining = Date.parse(notification.scheduledAt) - Date.now();
        if (remaining <= 2_147_483_647) {
          editExpiryTimers.push(window.setTimeout(() => edit.remove(), Math.max(remaining, 0)));
        }
      }

      const remove = makeElement("button", "btn-outline notification-item__delete", "🗑");
      remove.type = "button";
      remove.title = "Delete notification";
      remove.setAttribute("aria-label", "Delete notification");
      remove.addEventListener("click", () => deleteNotification(notification, remove));
      actions.append(remove);
      item.append(actions);
      list.append(item);
    }
    empty.textContent = hasActiveFilters()
      ? "No notifications match your search and filters."
      : "No notifications yet.";
    empty.hidden = result.totalCount > 0;
    listPanel.hidden = result.items.length === 0;
    pagination.hidden = result.totalPages <= 1;
    previousPage.disabled = result.page <= 1;
    nextPage.disabled = result.page >= result.totalPages;
    pageSummary.textContent = result.totalPages > 0
      ? `Page ${result.page} of ${result.totalPages} · ${result.totalCount} results`
      : "0 results";
  }

  function dateBoundary(value, endOfDay = false) {
    if (!value) return null;
    return new Date(`${value}T${endOfDay ? "23:59:59.999" : "00:00:00"}+07:00`).toISOString();
  }

  function currentQuery() {
    const values = Object.fromEntries(new FormData(filterForms[currentView]));
    values.fromDate = dateBoundary(values.fromDate);
    values.toDate = dateBoundary(values.toDate, true);
    values.page = viewState[currentView].page;
    values.pageSize = NOTIFICATION_PAGE_SIZE;
    return values;
  }

  async function load({ silent = false } = {}) {
    if (silent && (silentLoadPending || !loading.hidden)) return;
    if (silent) silentLoadPending = true;
    const sequence = ++loadSequence;
    if (!silent) {
      loading.hidden = false;
      error.hidden = true;
    }
    try {
      let result;
      if (canCreate) {
        result = currentView === "created"
          ? await notificationService.searchCreatedNotifications(currentQuery())
          : await notificationService.searchReceivedNotifications(currentQuery());
      } else {
        const notifications = await notificationService.listNotifications();
        if (!Array.isArray(notifications)) throw new Error("Invalid notification response.");
        const totalCount = notifications.length;
        const totalPages = totalCount ? Math.ceil(totalCount / NOTIFICATION_PAGE_SIZE) : 0;
        const page = totalPages ? Math.min(viewState.received.page, totalPages) : 1;
        const startIndex = (page - 1) * NOTIFICATION_PAGE_SIZE;
        result = {
          items: notifications.slice(startIndex, startIndex + NOTIFICATION_PAGE_SIZE),
          page,
          totalPages,
          totalCount,
        };
      }
      if (sequence !== loadSequence) return;
      if (!result || !Array.isArray(result.items)) throw new Error("Invalid notification response.");
      render(result);
    } catch (requestError) {
      if (sequence !== loadSequence) return;
      if (silent) return;
      listPanel.hidden = true;
      empty.hidden = true;
      error.hidden = false;
      errorMessage.textContent = requestError?.status === 401
        ? "Your session has expired. Please sign in again."
        : requestError?.status === 403
          ? "You do not have access to notifications."
          : `Unable to load ${currentView === "created" ? "created notifications" : "notifications"}.`;
      retry.hidden = requestError?.status === 401 || requestError?.status === 403;
      signIn.hidden = requestError?.status !== 401;
    } finally {
      if (silent) silentLoadPending = false;
      if (!silent && sequence === loadSequence) loading.hidden = true;
    }
  }

  function formatVietnam(value) {
    return new Intl.DateTimeFormat("en-GB", {
      timeZone: "Asia/Ho_Chi_Minh", dateStyle: "medium", timeStyle: "short",
    }).format(new Date(value));
  }

  function createdTimeSummary(notification) {
    const values = [];
    if (notification.createdAt) values.push(`Created: ${formatVietnam(notification.createdAt)}`);
    if (notification.sentAt) values.push(`Sent: ${formatVietnam(notification.sentAt)}`);
    return values.join(" · ");
  }

  function receivedTimeSummary(notification) {
    return notification.receivedAt
      ? `Received: ${formatter.dateTime(notification.receivedAt)}`
      : "Received: —";
  }

  function createdTimeDetails(notification) {
    const values = [`Created: ${formatVietnam(notification.createdAt)}`];
    if (notification.scheduledAt) values.push(`Scheduled: ${formatVietnam(notification.scheduledAt)}`);
    if (notification.sentAt) values.push(`Sent: ${formatVietnam(notification.sentAt)}`);
    if (notification.failedAt) values.push(`Failed: ${formatVietnam(notification.failedAt)}`);
    return values.join(" · ");
  }

  function toVietnamInput(value) {
    const parts = new Intl.DateTimeFormat("en-CA", {
      timeZone: "Asia/Ho_Chi_Minh", year: "numeric", month: "2-digit", day: "2-digit",
      hour: "2-digit", minute: "2-digit", hourCycle: "h23",
    }).formatToParts(new Date(value)).reduce((result, part) => ({ ...result, [part.type]: part.value }), {});
    return `${parts.year}-${parts.month}-${parts.day}T${parts.hour}:${parts.minute}`;
  }

  async function ensureAddressOptions() {
    if (!addressOptions) addressOptions = await notificationService.getAddressOptions();
    return addressOptions;
  }

  function findProvince(value) {
    const normalized = value?.trim().toLocaleLowerCase("vi") ?? "";
    return addressOptions?.find(item => item.code === value || item.name.toLocaleLowerCase("vi") === normalized) ?? null;
  }

  function fillCommunes(provinceCode, selectedCode = "") {
    const datalist = compose.querySelector("#notification-communes");
    datalist.replaceChildren();
    const province = addressOptions?.find(item => item.code === provinceCode);
    for (const item of province?.communes ?? []) {
      const option = document.createElement("option");
      option.value = item.name;
      option.dataset.code = item.code;
      datalist.append(option);
    }
    const selected = province?.communes?.find(item => item.code === selectedCode);
    composeForm.elements.communeSearch.value = selected?.name ?? "";
    composeForm.elements.communeCode.value = selected?.code ?? "";
  }

  function syncProvinceSelection(resetCommune = true) {
    const province = findProvince(composeForm.elements.provinceSearch.value);
    composeForm.elements.provinceCode.value = province?.code ?? "";
    if (resetCommune) fillCommunes(province?.code ?? "");
    return province;
  }

  function syncCommuneSelection() {
    const province = addressOptions?.find(item => item.code === composeForm.elements.provinceCode.value);
    const value = composeForm.elements.communeSearch.value.trim().toLocaleLowerCase("vi");
    const commune = value
      ? province?.communes?.find(item => item.name.toLocaleLowerCase("vi") === value) ?? null
      : null;
    composeForm.elements.communeCode.value = commune?.code ?? "";
    return commune;
  }

  async function openCompose(notification = null) {
    editingId = notification?.notificationId ?? null;
    composeForm.reset();
    compose.classList.toggle("notification-compose--emergency", session.role === "Dispatcher");
    compose.querySelector("[data-compose-error]").hidden = true;
    compose.querySelector("[data-compose-title]").textContent = editingId ? "Edit Scheduled Notification" : createButton.textContent;
    compose.querySelector("[data-compose-kind]").textContent = session.role === "Dispatcher"
      ? "Emergency notification · Customer and Supporter only"
      : "Normal notification · Staff, Customer and Supporter";
    compose.querySelector("[data-audience-staff]").hidden = session.role !== "Administrator";
    compose.querySelector("[data-compose-submit]").textContent = editingId ? "Save Schedule" : "Send Notification";
    composeForm.querySelector('[name="delivery"][value="now"]').disabled = Boolean(editingId);
    try {
      await ensureAddressOptions();
      const provinceList = compose.querySelector("#notification-provinces");
      provinceList.replaceChildren();
      for (const item of addressOptions) {
        const option = document.createElement("option");
        option.value = item.name;
        option.dataset.code = item.code;
        provinceList.append(option);
      }
      if (notification) {
        composeForm.elements.title.value = notification.title;
        composeForm.elements.content.value = notification.content;
        for (const checkbox of composeForm.querySelectorAll('[name="audience"]')) {
          checkbox.checked = notification.targetAudiences.includes(checkbox.value);
        }
        composeForm.elements.recipientScope.value = notification.recipientScope;
        const province = addressOptions.find(item => item.code === notification.provinceCode);
        composeForm.elements.provinceSearch.value = province?.name ?? "";
        composeForm.elements.provinceCode.value = province?.code ?? "";
        fillCommunes(province?.code ?? "", notification.communeCode ?? "");
        composeForm.elements.delivery.value = "scheduled";
        composeForm.elements.scheduledAt.value = toVietnamInput(notification.scheduledAt);
      } else {
        fillCommunes("");
      }
      syncComposeFields();
      updateComposeCharacterCounts();
      compose.showModal();
      composeForm.elements.title.focus();
    } catch (requestError) {
      void showNotice({
        title: "Notification form unavailable",
        message: requestError.message || "Unable to open the notification form.",
        tone: "danger",
      });
    }
  }

  function syncComposeFields() {
    const byLocation = composeForm.elements.recipientScope.value === "by_location";
    compose.querySelector("[data-location]").hidden = !byLocation;
    composeForm.elements.provinceSearch.required = byLocation;
    const scheduled = Boolean(editingId) || composeForm.elements.delivery.value === "scheduled";
    const scheduledLabel = compose.querySelector("[data-scheduled-at]");
    scheduledLabel.hidden = !scheduled;
    composeForm.elements.scheduledAt.required = scheduled;
  }

  function updateComposeCharacterCounts() {
    compose.querySelector("[data-title-count]").textContent =
      `${composeForm.elements.title.value.length} / 150`;
    compose.querySelector("[data-content-count]").textContent =
      `${composeForm.elements.content.value.length} / 4000`;
  }

  async function submitCompose(event) {
    event.preventDefault();
    const feedback = compose.querySelector("[data-compose-error]");
    const submit = compose.querySelector("[data-compose-submit]");
    const audiences = [...composeForm.querySelectorAll('[name="audience"]:checked')].map(input => input.value);
    if (!audiences.length) {
      feedback.textContent = "Select at least one target audience.";
      feedback.hidden = false;
      return;
    }
    const byLocation = composeForm.elements.recipientScope.value === "by_location";
    if (byLocation) {
      const province = syncProvinceSelection(false);
      const typedCommune = composeForm.elements.communeSearch.value.trim();
      const commune = syncCommuneSelection();
      if (!province) {
        feedback.textContent = "Choose a province from the suggestions.";
        feedback.hidden = false;
        return;
      }
      if (typedCommune && !commune) {
        feedback.textContent = "Choose a commune belonging to the selected province, or leave it blank for the entire province.";
        feedback.hidden = false;
        return;
      }
    }
    const scheduled = Boolean(editingId) || composeForm.elements.delivery.value === "scheduled";
    const payload = {
      title: composeForm.elements.title.value.trim(),
      content: composeForm.elements.content.value.trim(),
      targetAudiences: audiences,
      recipientScope: composeForm.elements.recipientScope.value,
      provinceCode: byLocation ? composeForm.elements.provinceCode.value : null,
      communeCode: byLocation && composeForm.elements.communeCode.value ? composeForm.elements.communeCode.value : null,
      scheduledAt: scheduled ? new Date(`${composeForm.elements.scheduledAt.value}:00+07:00`).toISOString() : null,
    };
    submit.disabled = true;
    feedback.hidden = true;
    try {
      if (editingId) await notificationService.updateScheduledNotification(editingId, payload);
      else await notificationService.createNotification(payload);
      compose.close();
      currentView = "created";
      viewState.created.page = 1;
      tabs.forEach(tab => tab.setAttribute("aria-selected", String(tab.dataset.tab === currentView)));
      syncFilterVisibility();
      await load();
    } catch (requestError) {
      if (requestError?.status === 409) {
        feedback.textContent = "This schedule changed or delivery has started. Refresh the list before editing again.";
        feedback.hidden = false;
        return;
      }
      feedback.textContent = requestError.message || "Unable to save the notification.";
      feedback.hidden = false;
    } finally {
      submit.disabled = false;
    }
  }

  async function deleteNotification(notification, trigger) {
    if (!await confirmAction({
      title: currentView === "created" && notification.lifecycleStatus === "scheduled"
        ? "Cancel scheduled notification?"
        : "Delete this notification?",
      message: notification.title || "This notification will be removed from your list.",
      detail: currentView === "created"
        ? notification.lifecycleStatus === "scheduled"
          ? "The scheduled delivery will be cancelled."
          : "Recipients who already received this notification may still retain their copy."
        : "This action removes the notification from your account and cannot be undone.",
      confirmLabel: currentView === "created" && notification.lifecycleStatus === "scheduled"
        ? "Cancel schedule" : "Delete notification",
    })) return;
    const deletingView = currentView;
    trigger.disabled = true;
    try {
      if (deletingView === "created") {
        await notificationService.deleteCreatedNotification(notification.notificationId);
      } else {
        await notificationService.deleteNotification(notification.notificationId);
      }
      const state = viewState[deletingView];
      if (state.notifications.length === 1 && state.page > 1) state.page--;
      if (currentView === deletingView) await load();
      if (deletingView === "received") {
        document.dispatchEvent(new Event("sos:notification-read"));
      }
      showToast({
        title: deletingView === "created" && notification.lifecycleStatus === "scheduled"
          ? "Scheduled notification cancelled" : "Notification deleted",
        message: deletingView === "created" && notification.lifecycleStatus === "scheduled"
          ? "The scheduled delivery has been stopped." : "The notification has been removed from your list.",
      });
    } catch (requestError) {
      trigger.disabled = false;
      void showNotice({
        title: "Notification not deleted",
        message: requestError?.status === 404
          ? "This notification is no longer available."
          : requestError?.message || "Unable to delete the notification.",
        tone: "danger",
      });
    }
  }

  async function openCreatedDetail(notification, trigger) {
    const notificationId = notification.notificationId;
    const dialog = createModal({ title: notification.title, content: notification.content });
    dialog.classList.add("notification-detail");
    const content = dialog.querySelector(".modal__content");
    content.append(
      makeElement("p", "notification-item__meta", `${notification.sendingType === "scheduled" ? "Scheduled" : "Immediate"} · ${notification.notificationType} · ${notification.lifecycleStatus}`),
      makeElement("p", "notification-item__sender", `Created by: ${notification.senderName} (${notification.senderRole})`),
      makeElement("p", "notification-item__meta", `Audience: ${notification.targetAudiences.join(", ")} · ${notification.recipientCount} recipients`),
      makeElement("p", "notification-item__meta", createdTimeDetails(notification)),
    );
    const close = makeElement("button", "btn-outline", "Close");
    close.type = "button";
    close.addEventListener("click", () => dialog.close());
    dialog.append(close);
    document.body.append(dialog);
    dialog.addEventListener("close", () => { dialog.remove(); trigger?.focus(); }, { once: true });
    dialog.showModal();
    try {
      const detail = await notificationService.getCreatedNotification(notificationId);
      if (!dialog.isConnected) return;
      dialog.querySelector("h2").textContent = detail.title;
      content.replaceChildren(
        makeElement("p", "notification-detail__content", detail.content),
        makeElement("p", "notification-item__meta", `${detail.sendingType === "scheduled" ? "Scheduled" : "Immediate"} · ${detail.notificationType} · ${detail.lifecycleStatus}`),
        makeElement("p", "notification-item__sender", `Created by: ${detail.senderName} (${detail.senderRole})`),
        makeElement("p", "notification-item__meta", `Audience: ${detail.targetAudiences.join(", ")} · ${detail.recipientCount} recipients`),
        makeElement("p", "notification-item__meta", createdTimeDetails(detail)),
      );
    } catch (requestError) {
      if (!dialog.isConnected) return;
      content.append(makeElement("p", "notification-detail__error",
        requestError.message || "Unable to refresh notification details."));
    }
  }

  async function openDetail(notification, trigger) {
    const notificationId = notification.notificationId;
    const dialog = createModal({ title: notification.title, content: notification.summary });
    dialog.classList.add("notification-detail");
    const content = dialog.querySelector(".modal__content");
    content.append(
      makeElement("p", "notification-item__sender", `From: ${notification.senderName} (${notification.senderRole})`),
      makeElement("p", "notification-item__meta",
        `${notification.notificationType} · ${receivedTimeSummary(notification)}`),
    );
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
        makeElement("p", "notification-item__sender", `From: ${detail.senderName} (${detail.senderRole})`),
        makeElement("p", "notification-item__meta",
          `${detail.notificationType} · ${receivedTimeSummary(detail)}${detail.isExpired ? " · Expired" : ""}`),
        makeElement("p", "notification-detail__content", detail.content),
      );
      if (detail.notificationType === 'sos_alert' && detail.targetType === 'sos_request' && detail.targetId && !detail.isExpired) {
        const victim = await createSosProfileTrigger(detail.targetId, notificationId);
        if (!dialog.isConnected) return;
        content.prepend(victim);
      }
      if (detail.restorationHistory) {
        const status = detail.restorationHistory.restoreRequestStatus;
        const action = makeElement(status === 'pending' || status === 'approved' ? 'span' : 'a', 'btn-primary',
          status === 'pending' ? 'Request pending' : status === 'approved' ? 'Points restored' : 'Request restoration');
        if (action.tagName === 'A') action.href = `../profile/credibility_management.html?tab=restore&notification=${encodeURIComponent(notificationId)}`;
        content.append(action);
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
      const targetAction = notificationAction(detail);
      if (targetAction) {
        const actions = makeElement("div", "notification-detail__actions");
        const link = makeElement("a", "btn-primary", targetAction.label);
        link.href = targetAction.href;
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
          window.setTimeout(() => openDetail(notification, trigger), 0);
        });
        content.append(retryDetail);
      }
    }
  }

  function syncFilterVisibility() {
    for (const [view, form] of Object.entries(filterForms)) {
      form.hidden = view !== currentView;
    }
  }

  function reloadFromFirstPage(debounce = false) {
    window.clearTimeout(searchTimer);
    viewState[currentView].page = 1;
    if (debounce) searchTimer = window.setTimeout(() => void load(), 300);
    else void load();
  }

  retry.addEventListener("click", () => void load());
  tabs.forEach(tab => tab.addEventListener("click", () => {
    currentView = tab.dataset.tab;
    tabs.forEach(item => item.setAttribute("aria-selected", String(item === tab)));
    syncFilterVisibility();
    void load();
  }));
  previousPage.addEventListener("click", () => {
    if (viewState[currentView].page <= 1) return;
    viewState[currentView].page--;
    void load();
  });
  nextPage.addEventListener("click", () => {
    const state = viewState[currentView];
    if (state.page >= state.totalPages) return;
    state.page++;
    void load();
  });
  for (const form of Object.values(filterForms)) {
    form.addEventListener("submit", event => event.preventDefault());
    form.addEventListener("input", event => {
      if (event.target.matches('input[type="search"]')) reloadFromFirstPage(true);
    });
    form.addEventListener("change", event => {
      if (!event.target.matches('input[type="search"]')) reloadFromFirstPage();
    });
    form.querySelector("[data-clear-filters]")?.addEventListener("click", () => {
      form.reset();
      reloadFromFirstPage();
    });
  }
  createButton?.addEventListener("click", () => openCompose());
  compose?.querySelector("[data-compose-close]")?.addEventListener("click", () => compose.close());
  compose?.querySelector("[data-compose-cancel]")?.addEventListener("click", () => compose.close());
  composeForm?.addEventListener("input", (event) => {
    if (event.target.name === "provinceSearch") syncProvinceSelection(true);
    if (event.target.name === "communeSearch") syncCommuneSelection();
    if (["title", "content"].includes(event.target.name)) updateComposeCharacterCounts();
  });
  composeForm?.addEventListener("change", () => {
    syncComposeFields();
  });
  composeForm?.addEventListener("submit", submitCompose);
  document.addEventListener("sos:notification-received", load);
  document.addEventListener("sos:notification-sync", load);
  const createdNotificationRefreshTimer = window.setInterval(() => {
    if (currentView === "created" && !document.hidden) void load({ silent: true });
  }, 10000);
  window.addEventListener("pagehide", () => {
    window.clearInterval(createdNotificationRefreshTimer);
  }, { once: true });
  document.addEventListener("visibilitychange", () => {
    if (currentView === "created" && !document.hidden) void load({ silent: true });
  });
  void load();
}
