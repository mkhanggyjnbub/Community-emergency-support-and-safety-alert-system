import { mapService } from "../services/mapService.js";

export async function mountCheckpointModeration(root) {
  const elements = {
    count: root.querySelector("[data-checkpoint-review-count]"),
    list: root.querySelector("[data-checkpoint-review-list]"),
    refresh: root.querySelector("[data-checkpoint-review-refresh]"),
    status: root.querySelector("[data-checkpoint-review-status]"),
  };
  let loadSequence = 0;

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
      const pending = [
        ...checkpoints
          .filter((item) => item.status === "pending")
          .map((item) => ({ moderationType: "create", checkpoint: item })),
        ...changeRequests.map((item) => ({ moderationType: "change", changeRequest: item })),
      ];
      renderRequests(elements, pending, review);
      elements.count.textContent = `${pending.length} pending request${pending.length === 1 ? "" : "s"}`;
      elements.status.textContent = pending.length
        ? "Review the location and evidence before making a decision."
        : "There are no checkpoint requests waiting for review.";
    } catch (error) {
      if (sequence !== loadSequence) return;
      elements.list.replaceChildren();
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
      card.remove();
      const remaining = elements.list.querySelectorAll(".checkpoint-request-card").length;
      elements.count.textContent = `${remaining} pending request${remaining === 1 ? "" : "s"}`;
      if (status !== "approved") {
        elements.status.textContent = "Checkpoint request rejected.";
      } else if (item.changeRequest?.requestType === "delete") {
        elements.status.textContent = "Checkpoint deletion approved and removed from the public map.";
      } else if (item.changeRequest?.requestType === "update") {
        elements.status.textContent = "Checkpoint update approved and published on the map.";
      } else {
        elements.status.textContent = "Checkpoint approved and published on the map.";
      }
      if (remaining === 0) renderEmptyState(elements.list);
    } catch (error) {
      elements.status.textContent = error.message
        || `Unable to update this checkpoint (HTTP ${error.status || "error"}).`;
      card.querySelectorAll("button").forEach((button) => { button.disabled = false; });
    }
  }

  elements.refresh.addEventListener("click", load);
  document.addEventListener("sos:checkpoint-changed", load);
  document.addEventListener("sos:checkpoint-sync", load);
  await load();
}

function renderRequests(elements, checkpoints, onReview) {
  elements.list.replaceChildren();
  if (!checkpoints.length) {
    renderEmptyState(elements.list);
    return;
  }
  checkpoints.forEach((checkpoint) => {
    elements.list.append(createRequestCard(checkpoint, onReview));
  });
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
  media.textContent = imageUrl ? "Loading photo..." : "No photo available";
  if (imageUrl) {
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
    ? "The checkpoint creator requested that this checkpoint be removed from the public map."
    : (isUpdate ? changeRequest.proposedDescription : checkpoint.description)
      || "No description was provided.";
  const details = document.createElement("dl");
  appendDetail(details, "Request", isUpdate ? "Update checkpoint" : isDelete ? "Delete checkpoint" : "Create checkpoint");
  appendDetail(details, "Submitted by", changeRequest?.requestedBy || checkpoint.createdBy || "Community member");
  appendDetail(
    details,
    "Coordinates",
    `${Number(isUpdate ? changeRequest.proposedLatitude : checkpoint.latitude).toFixed(6)}, ${Number(isUpdate ? changeRequest.proposedLongitude : checkpoint.longitude).toFixed(6)}`,
  );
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

  content.append(heading, description, details, actions);
  card.append(media, content);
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
  const title = document.createElement("strong");
  title.textContent = "All caught up";
  const message = document.createElement("span");
  message.textContent = "New community checkpoint requests will appear here.";
  empty.append(title, message);
  container.replaceChildren(empty);
}

function formatDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? "Unknown"
    : new Intl.DateTimeFormat("vi-VN", { dateStyle: "medium", timeStyle: "short" }).format(date);
}

function setLoading(elements, loading) {
  elements.refresh.disabled = loading;
  elements.list.setAttribute("aria-busy", String(loading));
}
