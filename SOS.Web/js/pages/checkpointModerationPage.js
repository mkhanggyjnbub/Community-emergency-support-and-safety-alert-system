import { mapService } from "../services/mapService.js";
import { appendMapAiAnalysis } from "../components/mapAiAnalysis.js?v=20261113.2";

const PAGE_SIZE = 5;

export async function mountCheckpointModeration(root) {
  const elements = {
    count: root.querySelector("[data-checkpoint-review-count]"),
    list: root.querySelector("[data-checkpoint-review-list]"),
    status: root.querySelector("[data-checkpoint-review-status]"),
    pagination: root.querySelector("[data-checkpoint-review-pagination]"),
    previousPage: root.querySelector("[data-checkpoint-page-previous]"),
    nextPage: root.querySelector("[data-checkpoint-page-next]"),
    pageLabel: root.querySelector("[data-checkpoint-page-label]"),
  };
  let loadSequence = 0;
  let pendingRequests = [];
  let currentPage = 1;

  function renderCurrentPage() {
    const totalPages = Math.max(1, Math.ceil(pendingRequests.length / PAGE_SIZE));
    currentPage = Math.min(currentPage, totalPages);
    renderRequests(elements, pendingRequests, currentPage, review);
    updatePagination(elements, pendingRequests.length, currentPage, totalPages);
  }

  async function load() {
    const sequence = ++loadSequence;
    setLoading(elements, true);
    elements.status.textContent = "Loading checkpoint requests...";
    try {
      const [checkpoints, changeRequests] = await Promise.all([
        mapService.loadManagedCheckpoints(),
        mapService.loadPendingCheckpointChangeRequests(),
      ]);
      if (sequence !== loadSequence) return;
      pendingRequests = [
        ...checkpoints
          .filter((item) => item.status === "pending")
          .map((item) => ({ moderationType: "create", checkpoint: item })),
        ...changeRequests.map((item) => ({ moderationType: "change", changeRequest: item })),
      ];
      renderCurrentPage();
      elements.count.textContent = `${pendingRequests.length} pending request${pendingRequests.length === 1 ? "" : "s"}`;
      elements.status.textContent = "";
    } catch (error) {
      if (sequence !== loadSequence) return;
      elements.list.replaceChildren();
      pendingRequests = [];
      updatePagination(elements, 0, 1, 1);
      elements.count.textContent = "Requests unavailable";
      elements.status.textContent = error.message
        || `Unable to load checkpoint requests (HTTP ${error.status || "error"}).`;
    } finally {
      if (sequence === loadSequence) setLoading(elements, false);
    }
  }

  async function review(item, status, card) {
    const checkpoint = item.checkpoint || item.changeRequest?.checkpoint;
    card.querySelectorAll("button").forEach((button) => { button.disabled = true; });
    elements.status.textContent = status === "approved"
      ? `Approving ${checkpoint.checkpointName}...`
      : `Rejecting ${checkpoint.checkpointName}...`;
    try {
      if (item.moderationType === "change") {
        await mapService.reviewCheckpointChangeRequest(
          item.changeRequest.changeRequestId,
          status === "approved",
        );
      } else {
        const request = new FormData();
        request.append("checkpointName", checkpoint.checkpointName || "Checkpoint");
        request.append("description", checkpoint.description || "");
        request.append("latitude", String(checkpoint.latitude));
        request.append("longitude", String(checkpoint.longitude));
        request.append("riskLevel", checkpoint.riskLevel || "unknown");
        request.append("status", status);
        await mapService.saveCheckpoint(checkpoint.checkpointId, request);
      }
      await load();
      elements.status.textContent = status === "approved" ? "Approved." : "Rejected.";
    } catch (error) {
      elements.status.textContent = error.message
        || `Unable to update this checkpoint (HTTP ${error.status || "error"}).`;
      card.querySelectorAll("button").forEach((button) => { button.disabled = false; });
    }
  }

  document.addEventListener("sos:checkpoint-changed", load);
  document.addEventListener("sos:checkpoint-sync", load);
  elements.previousPage.addEventListener("click", () => {
    if (currentPage <= 1) return;
    currentPage -= 1;
    renderCurrentPage();
  });
  elements.nextPage.addEventListener("click", () => {
    const totalPages = Math.max(1, Math.ceil(pendingRequests.length / PAGE_SIZE));
    if (currentPage >= totalPages) return;
    currentPage += 1;
    renderCurrentPage();
  });
  await load();
}

function renderRequests(elements, checkpoints, page, onReview) {
  elements.list.replaceChildren();
  if (!checkpoints.length) {
    renderEmptyState(elements.list);
    return;
  }
  const pageStart = (page - 1) * PAGE_SIZE;
  checkpoints.slice(pageStart, pageStart + PAGE_SIZE).forEach((checkpoint) => {
    elements.list.append(createRequestCard(checkpoint, onReview));
  });
}

function updatePagination(elements, totalItems, currentPage, totalPages) {
  elements.pagination.hidden = totalItems <= PAGE_SIZE;
  elements.pageLabel.textContent = `Page ${currentPage} of ${totalPages}`;
  elements.previousPage.disabled = currentPage <= 1;
  elements.nextPage.disabled = currentPage >= totalPages;
}

function createRequestCard(item, onReview) {
  const changeRequest = item.changeRequest;
  const checkpoint = item.checkpoint || changeRequest?.checkpoint;
  const isUpdate = changeRequest?.requestType === "update";
  const isDelete = changeRequest?.requestType === "delete";
  const card = document.createElement("article");
  card.className = "checkpoint-request-card";

  const media = document.createElement("div");
  media.className = "checkpoint-request-card__media";
  const proposedImage = changeRequest?.proposedImageUrl;
  const imageUrl = proposedImage || checkpoint.imageUrl;
  if (imageUrl) {
    media.textContent = "Loading photo...";
    const imageRequest = proposedImage
      ? mapService.loadCheckpointChangeRequestImage(changeRequest.changeRequestId)
      : mapService.loadCheckpointImage(checkpoint.checkpointId);
    imageRequest
      .then((blob) => {
        if (!card.isConnected) return;
        const objectUrl = URL.createObjectURL(blob);
        const image = document.createElement("img");
        image.alt = `Photo submitted for ${checkpoint.checkpointName || "checkpoint"}`;
        image.onload = () => URL.revokeObjectURL(objectUrl);
        image.src = objectUrl;
        media.replaceChildren(image);
      })
      .catch(() => { media.textContent = "Photo unavailable"; });
  }

  const content = document.createElement("div");
  content.className = "checkpoint-request-card__content";
  const heading = document.createElement("div");
  heading.className = "checkpoint-request-card__heading";
  const title = document.createElement("h2");
  title.textContent = isUpdate
    ? changeRequest.proposedCheckpointName || checkpoint.checkpointName
    : checkpoint.checkpointName || "Unnamed checkpoint";
  const risk = document.createElement("span");
  const riskLevel = isUpdate ? changeRequest.proposedRiskLevel : checkpoint.riskLevel;
  risk.className = `map-detail-badge risk-${riskLevel || "unknown"}`;
  risk.textContent = `${riskLevel || "unknown"} risk`;
  heading.append(title, risk);

  const description = document.createElement("p");
  description.textContent = isDelete
    ? ""
    : (isUpdate ? changeRequest.proposedDescription : checkpoint.description) || "";
  const details = document.createElement("dl");
  appendDetail(details, "Request", isUpdate ? "Update checkpoint" : isDelete ? "Delete checkpoint" : "Create checkpoint");
  appendDetail(details, "Submitted by", changeRequest?.requestedBy || checkpoint.createdBy || "Community member");
  appendDetail(details, "Submitted", formatDate(changeRequest?.createdAt || checkpoint.createdAt));

  const actions = document.createElement("div");
  actions.className = "checkpoint-request-card__actions";
  const reject = document.createElement("button");
  reject.type = "button";
  reject.className = "map-button map-button--secondary";
  reject.textContent = "Reject";
  reject.addEventListener("click", () => onReview(item, "rejected", card));
  const approve = document.createElement("button");
  approve.type = "button";
  approve.className = "map-button";
  approve.textContent = isDelete ? "Approve deletion" : isUpdate ? "Approve update" : "Approve checkpoint";
  approve.addEventListener("click", () => onReview(item, "approved", card));
  actions.append(reject, approve);

  content.append(heading);
  if (description.textContent) content.append(description);
  content.append(details);
  if (item.moderationType === "create") {
    appendMapAiAnalysis(content, "checkpoint", checkpoint.checkpointId, {
      hideNotApplicable: true,
    });
  }
  content.append(actions);
  if (imageUrl) {
    card.append(media, content);
  } else {
    card.classList.add("checkpoint-request-card--no-media");
    card.append(content);
  }
  return card;
}

function appendDetail(list, labelText, valueText) {
  const row = document.createElement("div");
  const label = document.createElement("dt");
  const value = document.createElement("dd");
  label.textContent = labelText;
  value.textContent = valueText;
  row.append(label, value);
  list.append(row);
}

function renderEmptyState(container) {
  const empty = document.createElement("div");
  empty.className = "checkpoint-review__empty";
  empty.textContent = "No pending requests.";
  container.replaceChildren(empty);
}

function formatDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? "Unknown"
    : new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" }).format(date);
}

function setLoading(elements, loading) {
  elements.list.setAttribute("aria-busy", String(loading));
}
