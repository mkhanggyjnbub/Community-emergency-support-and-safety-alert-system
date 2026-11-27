import { mapService } from "../services/mapService.js";
import { appendMapAiAnalysis } from "../components/mapAiAnalysis.js?v=20261113.2";

const PAGE_SIZE = 5;

export async function mountDangerousRouteModeration(root) {
  const elements = {
    count: root.querySelector("[data-dangerous-route-review-count]"),
    status: root.querySelector("[data-dangerous-route-review-status]"),
    list: root.querySelector("[data-dangerous-route-review-list]"),
    pagination: root.querySelector("[data-dangerous-route-review-pagination]"),
    previousPage: root.querySelector("[data-dangerous-route-page-previous]"),
    nextPage: root.querySelector("[data-dangerous-route-page-next]"),
    pageLabel: root.querySelector("[data-dangerous-route-page-label]"),
  };
  let requests = [];
  let currentPage = 1;

  const renderCurrentPage = () => {
    const totalPages = Math.max(1, Math.ceil(requests.length / PAGE_SIZE));
    currentPage = Math.min(currentPage, totalPages);
    renderRequests(elements, requests, currentPage, refresh);
    updatePagination(elements, requests.length, currentPage, totalPages);
  };

  const refresh = async () => {
    elements.status.textContent = "Loading dangerous route requests...";
    try {
      requests = await loadModerationRequests();
      renderCurrentPage();
      elements.status.textContent = "";
    } catch (error) {
      requests = [];
      elements.list.replaceChildren();
      updatePagination(elements, 0, 1, 1);
      elements.count.textContent = "Requests unavailable";
      elements.status.textContent = error.message || `Unable to load requests (HTTP ${error.status || "error"}).`;
    }
  };

  document.addEventListener("sos:dangerous-route-changed", refresh);
  document.addEventListener("sos:dangerous-route-sync", refresh);
  elements.previousPage.addEventListener("click", () => {
    if (currentPage <= 1) return;
    currentPage -= 1;
    renderCurrentPage();
  });
  elements.nextPage.addEventListener("click", () => {
    const totalPages = Math.max(1, Math.ceil(requests.length / PAGE_SIZE));
    if (currentPage >= totalPages) return;
    currentPage += 1;
    renderCurrentPage();
  });

  await refresh();
}

async function loadModerationRequests() {
  try {
    return await mapService.loadPendingDangerousRouteModerationRequests();
  } catch (error) {
    if (error.status !== 404) throw error;
    const [routes, changes] = await Promise.all([
      mapService.loadManagedDangerousRoutes(),
      mapService.loadPendingDangerousRouteChangeRequests(),
    ]);
    const creations = routes
      .filter((route) => route.status === "pending")
      .map((route) => ({
        requestId: route.routeId,
        requestType: "create",
        status: "pending",
        requestedBy: route.createdBy,
        createdAt: route.createdAt,
        route,
      }));
    return [...creations, ...changes]
      .sort((first, second) => Date.parse(first.createdAt) - Date.parse(second.createdAt));
  }
}

function renderRequests(elements, requests, page, refresh) {
  const total = requests.length;
  elements.count.textContent = `${total} pending request${total === 1 ? "" : "s"}`;
  const fragment = document.createDocumentFragment();
  const pageStart = (page - 1) * PAGE_SIZE;
  requests.slice(pageStart, pageStart + PAGE_SIZE).forEach((request) => fragment.append(
    request.requestType === "create"
      ? createCreationCard(elements, request.route, refresh)
      : createChangeCard(elements, request, refresh),
  ));
  if (!total) {
    const empty = document.createElement("p");
    empty.className = "checkpoint-review__empty";
    empty.textContent = "No dangerous route requests are waiting for review.";
    fragment.append(empty);
  }
  elements.list.replaceChildren(fragment);
}

function updatePagination(elements, totalItems, currentPage, totalPages) {
  elements.pagination.hidden = totalItems <= PAGE_SIZE;
  elements.pageLabel.textContent = `Page ${currentPage} of ${totalPages}`;
  elements.previousPage.disabled = currentPage <= 1;
  elements.nextPage.disabled = currentPage >= totalPages;
}

function createCreationCard(elements, route, refresh) {
  const card = baseCard("New dangerous route", route.routeName, route.description,
    `${route.riskLevel} risk`, route.createdBy);
  appendRouteImage(card, route);
  appendMapAiAnalysis(
    card.querySelector(".checkpoint-request-card__content"),
    "dangerous_route",
    route.routeId,
    { hideNotApplicable: true },
  );
  card.querySelector(".checkpoint-request-card__content").append(createActions("Approve route", async (approved, buttons) => {
    setButtons(buttons, true);
    try {
      await mapService.saveDangerousRoute(route.routeId, {
        routeName: route.routeName,
        description: route.description,
        startLatitude: route.startLatitude,
        startLongitude: route.startLongitude,
        endLatitude: route.endLatitude,
        endLongitude: route.endLongitude,
        riskLevel: route.riskLevel,
        status: approved ? "approved" : "rejected",
        pathCoordinates: route.pathCoordinates,
      }, true);
      await refresh();
    } catch (error) {
      elements.status.textContent = error.message || "Unable to review dangerous route.";
      setButtons(buttons, false);
    }
  }));
  return card;
}

function createChangeCard(elements, request, refresh) {
  const route = request.route;
  const title = request.requestType === "delete" ? "Delete dangerous route" : "Update dangerous route";
  const card = baseCard(title, request.proposedRouteName || route.routeName,
    request.proposedDescription ?? route.description, `${route.riskLevel} risk`, request.requestedBy);
  appendRouteImage(card, route);
  const approveLabel = request.requestType === "delete" ? "Approve deletion" : "Approve update";
  card.querySelector(".checkpoint-request-card__content").append(createActions(approveLabel, async (approved, buttons) => {
    setButtons(buttons, true);
    try {
      const changeRequestId = request.requestId || request.changeRequestId;
      await mapService.reviewDangerousRouteChangeRequest(changeRequestId, approved);
      await refresh();
    } catch (error) {
      elements.status.textContent = error.message || "Unable to review dangerous route change.";
      setButtons(buttons, false);
    }
  }));
  return card;
}

function baseCard(type, name, description, risk, requestedBy) {
  const card = document.createElement("article");
  card.className = "checkpoint-request-card";
  const content = document.createElement("div");
  content.className = "checkpoint-request-card__content";
  const heading = document.createElement("h2"); heading.textContent = name || "Dangerous route";
  const eyebrow = document.createElement("p"); eyebrow.className = "map-detail-card__eyebrow"; eyebrow.textContent = type;
  const body = document.createElement("p"); body.textContent = description || "No description was provided.";
  const meta = document.createElement("p"); meta.className = "checkpoint-review-card__meta";
  meta.textContent = `${risk}${requestedBy ? ` · Requested by ${requestedBy}` : ""}`;
  content.append(eyebrow, heading, body, meta);
  card.append(content);
  return card;
}

function appendRouteImage(card, route) {
  if (!route.imageUrl) {
    card.classList.add("checkpoint-request-card--no-media");
    return;
  }
  const media = document.createElement("div");
  media.className = "checkpoint-request-card__media";
  media.textContent = "Loading photo...";
  card.prepend(media);
  mapService.loadDangerousRouteImage(route.routeId)
    .then((blob) => {
      if (!card.isConnected) return;
      const objectUrl = URL.createObjectURL(blob);
      const image = document.createElement("img");
      image.alt = `Photo submitted for ${route.routeName || "dangerous route"}`;
      image.onload = () => URL.revokeObjectURL(objectUrl);
      image.src = objectUrl;
      media.replaceChildren(image);
    })
    .catch(() => { media.textContent = "Photo unavailable"; });
}

function createActions(approveLabel, onReview) {
  const wrapper = document.createElement("div");
  wrapper.className = "checkpoint-request-card__actions";
  const reject = document.createElement("button"); reject.type = "button"; reject.className = "map-button map-button--secondary"; reject.textContent = "Reject";
  const approve = document.createElement("button"); approve.type = "button"; approve.className = "map-button"; approve.textContent = approveLabel;
  const buttons = [reject, approve];
  reject.addEventListener("click", () => onReview(false, buttons));
  approve.addEventListener("click", () => onReview(true, buttons));
  wrapper.append(reject, approve);
  return wrapper;
}

function setButtons(buttons, disabled) { buttons.forEach((button) => { button.disabled = disabled; }); }
