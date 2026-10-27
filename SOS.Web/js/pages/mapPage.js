import { mapService } from "../services/mapService.js";
import { sosService } from "../services/sosService.js";
import { openSosUserProfile } from '../components/sosUserProfile.js';
import { mountSafetyCircleMapOverlay } from "./safetyCircleMapOverlay.js";

const DEFAULT_CENTER = Object.freeze([109.8, 14.0]);
const DEFAULT_ZOOM = 5;
const LOCATION_ZOOM = 16;
const DEFAULT_SDK_VERSION = "3.30.0";
const CHECKPOINT_MANAGER_ROLES = new Set(["MapModerator"]);
const MAX_CHECKPOINT_IMAGE_BYTES = 10 * 1024 * 1024;
const MAP_LANGUAGE = "vi";
const MAP_WORLDVIEW = "VN";
const VIETNAM_MARITIME_LABELS_SOURCE = "vietnam-maritime-labels";
const VIETNAM_ARCHIPELAGO_LABELS_LAYER = "vietnam-archipelago-labels";
const VIETNAM_ISLAND_POINTS_LAYER = "vietnam-island-points";
const VIETNAM_ISLAND_LABELS_LAYER = "vietnam-island-labels";
const EAST_SEA_LABEL_LAYER = "east-sea-label";
const WEBGL_UNAVAILABLE_MESSAGE =
  "This browser cannot start WebGL 2, which is required to display the interactive map. "
  + "Enable hardware acceleration in your browser, restart it, and reload this page. "
  + "If the problem continues, update the browser and graphics driver or open the page in the latest Chrome or Edge.";
const VIETNAM_MARITIME_LABELS = Object.freeze({
  type: "FeatureCollection",
  features: [
    {
      type: "Feature",
      properties: {
        label: "Paracel Islands (Vietnam)",
        kind: "archipelago",
      },
      // Anchor the overview label on an actual island so wheel-zoom stays on land.
      geometry: { type: "Point", coordinates: [111.617, 16.54] },
    },
    {
      type: "Feature",
      properties: {
        label: "Spratly Islands (Vietnam)",
        kind: "archipelago",
      },
      // Nam Yet is used as the overview anchor for the dispersed archipelago.
      geometry: { type: "Point", coordinates: [114.367, 10.183] },
    },
    {
      type: "Feature",
      properties: { label: "EAST SEA", kind: "sea" },
      geometry: { type: "Point", coordinates: [113.3, 13.5] },
    },
    {
      type: "Feature",
      properties: { label: "Hoang Sa Island", kind: "island", group: "Paracel Islands" },
      geometry: { type: "Point", coordinates: [111.617, 16.54] },
    },
    {
      type: "Feature",
      properties: { label: "Phu Lam Island", kind: "island", group: "Paracel Islands" },
      geometry: { type: "Point", coordinates: [112.339, 16.833] },
    },
    {
      type: "Feature",
      properties: { label: "Linh Con Island", kind: "island", group: "Paracel Islands" },
      geometry: { type: "Point", coordinates: [112.733, 16.667] },
    },
    {
      type: "Feature",
      properties: { label: "Tri Ton Island", kind: "island", group: "Paracel Islands" },
      geometry: { type: "Point", coordinates: [111.2, 15.783] },
    },
    {
      type: "Feature",
      properties: { label: "Song Tu Tay Island", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [114.329, 11.429] },
    },
    {
      type: "Feature",
      properties: { label: "Son Ca Island", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [114.478, 10.375] },
    },
    {
      type: "Feature",
      properties: { label: "Nam Yet Island", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [114.367, 10.183] },
    },
    {
      type: "Feature",
      properties: { label: "Sinh Ton Island", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [114.33, 9.88] },
    },
    {
      type: "Feature",
      properties: { label: "Truong Sa Island", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [111.917, 8.644] },
    },
    {
      type: "Feature",
      properties: { label: "An Bang Island", kind: "island", group: "Spratly Islands" },
      geometry: { type: "Point", coordinates: [112.918, 7.887] },
    },
  ],
});

export async function mountMap(root, session) {
  const elements = getElements(root);
  setLoading(elements, true);

  try {
    const configuration = await mapService.loadConfiguration();
    if (!configuration?.isConfigured) {
      throw new Error(
        "Mapbox access token is not configured. Set Mapbox__AccessToken for SOS.API.",
      );
    }

    await loadMapboxSdk(configuration.sdkVersion);
    ensureMapboxSupport();
    const map = createMap(elements.canvas, configuration);
    await waitForMapLoad(map);
    applyVietnamLocalization(map);
    addVietnamMaritimeLabels(map);

    const state = {
      map,
      selectedMarker: null,
      selectedRefId: null,
      checkpointMarkers: [],
      sosMarkers: [],
      checkpoints: [],
      canManageCheckpoints: CHECKPOINT_MANAGER_ROLES.has(session?.role),
      canRequestCheckpointChanges: ["Customer", "Supporter"].includes(session?.role),
      activeCheckpointElement: null,
      draftCheckpointMarker: null,
      isPickingCheckpointLocation: false,
      checkpointPreviewUrl: null,
      checkpointFormSequence: 0,
      checkpointLoadSequence: 0,
    };
    bindDetailPanel(elements, state);
    bindSearch(elements, state);
    await initializeCheckpoints(elements, state);
    const refreshCheckpoints = () => { void loadLatestCheckpoints(elements, state); };
    document.addEventListener("sos:checkpoint-changed", refreshCheckpoints);
    document.addEventListener("sos:checkpoint-sync", refreshCheckpoints);
    if (["Customer", "Supporter", "Dispatcher"].includes(session?.role)) {
      await initializeActiveSos(state);
    }
    if (["Customer", "Supporter"].includes(session?.role)) {
      mountSafetyCircleMapOverlay(root, map, session.userId);
    }
  } catch (error) {
    const displayError = normalizeMapInitializationError(error);
    console.error("Failed to initialize Mapbox.", error);
    showMapError(elements, displayError.message);
    elements.retryButton.addEventListener("click", () => window.location.reload(), { once: true });
  } finally {
    setLoading(elements, false);
  }
}

async function initializeActiveSos(state) {
  const refresh = async () => {
    try {
      const requests = await sosService.listActiveRequests();
      renderActiveSosMarkers(state, Array.isArray(requests) ? requests : []);
    } catch (error) {
      if (error.status !== 401 && error.status !== 403) {
        console.warn("Active SOS locations could not be refreshed.", error);
      }
    }
  };

  await refresh();
  window.setInterval(refresh, 15000);
  document.addEventListener("sos:notification-received", refresh);
  document.addEventListener("sos:notification-sync", refresh);
}

function renderActiveSosMarkers(state, requests) {
  state.sosMarkers.forEach((marker) => marker.remove());
  state.sosMarkers = requests
    .filter((request) => isCoordinate(request.latitude, request.longitude))
    .map((request) => {
      const element = document.createElement("button");
      element.type = "button";
      element.className = "sos-map-marker";
      element.textContent = "SOS";
      element.title = `SOS - ${request.requesterName || "User"}`;
      element.setAttribute("aria-label", element.title);
      const popupContent = document.createElement('div');
      const name = document.createElement('button');
      name.type = 'button'; name.className = 'sos-profile-trigger';
      name.textContent = request.requesterName || 'User';
      name.addEventListener('click', () => openSosUserProfile(request.sosRequestId, null, name));
      const description = document.createElement('p');
      description.textContent = `SOS ${request.status || 'active'} · ${Number(request.latitude).toFixed(6)}, ${Number(request.longitude).toFixed(6)}`;
      popupContent.append(name, description);
      const popup = new window.mapboxgl.Popup({ offset: 28 }).setDOMContent(popupContent);
      return new window.mapboxgl.Marker({ element, anchor: "center" })
        .setLngLat([Number(request.longitude), Number(request.latitude)])
        .setPopup(popup)
        .addTo(state.map);
    });
}

function getElements(root) {
  return {
    canvas: root.querySelector("#emergency-map"),
    loading: root.querySelector("[data-map-loading]"),
    error: root.querySelector("[data-map-error]"),
    retryButton: root.querySelector("[data-map-retry]"),
    searchForm: root.querySelector("[data-map-search-form]"),
    searchInput: root.querySelector("[data-map-search-input]"),
    searchButton: root.querySelector("[data-map-search-button]"),
    clearSearchButton: root.querySelector("[data-map-clear-search]"),
    searchStatus: root.querySelector("[data-map-search-status]"),
    searchResults: root.querySelector("[data-map-search-results]"),
    checkpointManagement: root.querySelector("[data-checkpoint-management]"),
    checkpointList: root.querySelector("[data-checkpoint-list]"),
    checkpointStatus: root.querySelector("[data-checkpoint-status]"),
    checkpointForm: root.querySelector("[data-checkpoint-form]"),
    newCheckpointButton: root.querySelector("[data-checkpoint-new]"),
    cancelCheckpointButton: root.querySelector("[data-checkpoint-cancel]"),
    checkpointTools: root.querySelector("[data-checkpoint-tools]"),
    pickCheckpointButton: root.querySelector("[data-checkpoint-pick]"),
    pickCheckpointHint: root.querySelector("[data-checkpoint-pick-hint]"),
    cancelPickCheckpointButton: root.querySelector("[data-checkpoint-pick-cancel]"),
    checkpointDialog: root.querySelector("[data-checkpoint-dialog]"),
    checkpointDialogTitle: root.querySelector("[data-checkpoint-dialog-title]"),
    checkpointDialogLocation: root.querySelector("[data-checkpoint-dialog-location]"),
    checkpointDialogCloseButton: root.querySelector("[data-checkpoint-dialog-close]"),
    checkpointFormStatus: root.querySelector("[data-checkpoint-form-status]"),
    checkpointImageInput: root.querySelector("[data-checkpoint-image]"),
    checkpointImagePreview: root.querySelector("[data-checkpoint-image-preview]"),
    checkpointImagePreviewImage: root.querySelector("[data-checkpoint-image-preview-img]"),
    checkpointImageName: root.querySelector("[data-checkpoint-image-name]"),
    checkpointImageNote: root.querySelector("[data-checkpoint-image-note]"),
    detailPanel: root.querySelector("[data-map-detail-panel]"),
    detailContent: root.querySelector("[data-map-detail-content]"),
    detailCloseButton: root.querySelector("[data-map-detail-close]"),
  };
}

function bindDetailPanel(elements, state) {
  elements.detailCloseButton.addEventListener("click", () => {
    closeDetailPanel(elements, state);
    state.map.easeTo({ padding: { top: 0, right: 0, bottom: 0, left: 0 }, duration: 350 });
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && elements.detailPanel.classList.contains("is-open")) {
      closeDetailPanel(elements, state);
      state.map.easeTo({ padding: { top: 0, right: 0, bottom: 0, left: 0 }, duration: 350 });
      elements.canvas.focus({ preventScroll: true });
    }
  });
}

async function initializeCheckpoints(elements, state) {
  const publicCheckpoints = await mapService.loadCheckpoints();
  state.checkpoints = state.canRequestCheckpointChanges
    ? mergeCheckpoints(publicCheckpoints, await mapService.loadOwnedCheckpoints())
    : publicCheckpoints;
  renderCheckpointMarkers(elements, state, state.checkpoints);

  if (!state.canManageCheckpoints) {
    if (state.canRequestCheckpointChanges) bindCheckpointManagement(elements, state);
    return;
  }

  if (elements.newCheckpointButton) elements.newCheckpointButton.disabled = true;
  if (elements.checkpointStatus) {
    elements.checkpointStatus.textContent = "Loading checkpoint management data...";
  }
  try {
    state.checkpoints = await mapService.loadManagedCheckpoints();
    state.canManageCheckpoints = true;
    elements.checkpointTools.hidden = false;
    if (elements.newCheckpointButton) elements.newCheckpointButton.disabled = false;
    if (elements.checkpointStatus) elements.checkpointStatus.textContent = "";
    bindCheckpointManagement(elements, state);
    renderCheckpointManagement(elements, state);
    renderCheckpointMarkers(elements, state, state.checkpoints);
  } catch (error) {
    if (elements.checkpointStatus) {
      elements.checkpointStatus.textContent =
        `Unable to load checkpoint management data (HTTP ${error.status || "error"}).`;
    }
    if (error.status !== 401 && error.status !== 403) {
      console.warn("Checkpoint moderation data could not be loaded.", error);
    }
  }
}

async function loadLatestCheckpoints(elements, state) {
  const sequence = ++state.checkpointLoadSequence;
  try {
    let checkpoints;
    if (state.canManageCheckpoints) {
      checkpoints = await mapService.loadManagedCheckpoints();
    } else {
      const publicCheckpoints = await mapService.loadCheckpoints();
      checkpoints = state.canRequestCheckpointChanges
        ? mergeCheckpoints(publicCheckpoints, await mapService.loadOwnedCheckpoints())
        : publicCheckpoints;
    }
    if (sequence !== state.checkpointLoadSequence) return;
    state.checkpoints = checkpoints;
    renderCheckpointMarkers(elements, state, checkpoints);
    if (state.canManageCheckpoints) renderCheckpointManagement(elements, state);
    if (elements.checkpointStatus) elements.checkpointStatus.textContent = "";
  } catch (error) {
    if (sequence !== state.checkpointLoadSequence) return;
    if (elements.checkpointStatus) {
      elements.checkpointStatus.textContent =
        `Unable to refresh checkpoints (HTTP ${error.status || "error"}).`;
    }
  }
}

function renderCheckpointMarkers(elements, state, checkpoints) {
  state.checkpointMarkers.forEach((marker) => marker.remove());
  state.checkpointMarkers = checkpoints
    .filter((checkpoint) => isCoordinate(checkpoint.latitude, checkpoint.longitude))
    .map((checkpoint) => {
      const markerElement = createCheckpointMarkerElement(checkpoint);
      markerElement.addEventListener("click", () => {
        state.activeCheckpointElement?.classList.remove("is-active");
        markerElement.classList.add("is-active");
        state.activeCheckpointElement = markerElement;
        showCheckpointDetails(elements, state, checkpoint);
      });
      return new window.mapboxgl.Marker({ element: markerElement, anchor: "bottom" })
        .setLngLat([Number(checkpoint.longitude), Number(checkpoint.latitude)])
        .addTo(state.map);
    });
}

function createCheckpointMarkerElement(checkpoint) {
  const marker = document.createElement("button");
  marker.type = "button";
  marker.className = "checkpoint-marker";
  marker.dataset.risk = checkpoint.riskLevel || "unknown";
  marker.dataset.status = checkpoint.status || "approved";
  marker.setAttribute("aria-label", `View checkpoint ${checkpoint.checkpointName || "details"}`);
  marker.title = checkpoint.checkpointName || "Checkpoint";

  const icon = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  icon.setAttribute("viewBox", "0 0 24 24");
  icon.setAttribute("aria-hidden", "true");
  const pin = document.createElementNS("http://www.w3.org/2000/svg", "path");
  pin.setAttribute(
    "d",
    "M12 2.25a7 7 0 0 0-7 7c0 5.25 5.54 10.83 6.37 11.63a.9.9 0 0 0 1.26 0C13.46 20.08 19 14.5 19 9.25a7 7 0 0 0-7-7Z",
  );
  pin.setAttribute("fill", "currentColor");
  const center = document.createElementNS("http://www.w3.org/2000/svg", "circle");
  center.setAttribute("cx", "12");
  center.setAttribute("cy", "9.25");
  center.setAttribute("r", "2.15");
  center.setAttribute("fill", "white");
  center.setAttribute("stroke", "none");
  icon.append(pin, center);
  marker.append(icon);
  return marker;
}

function showCheckpointDetails(elements, state, checkpoint) {
  const article = document.createElement("article");
  article.className = "map-detail-card";
  const eyebrow = document.createElement("p");
  eyebrow.className = "map-detail-card__eyebrow";
  eyebrow.textContent = "Community checkpoint";
  const title = document.createElement("h2");
  title.className = "map-detail-card__title";
  title.textContent = checkpoint.checkpointName || "Checkpoint";
  article.append(eyebrow, title);

  const badges = document.createElement("div");
  badges.className = "map-detail-card__badges";
  badges.append(
    createDetailBadge(checkpoint.status || "approved", `status-${checkpoint.status || "approved"}`),
    createDetailBadge(`${checkpoint.riskLevel || "unknown"} risk`, `risk-${checkpoint.riskLevel || "unknown"}`),
  );
  article.append(badges);

  const media = document.createElement("div");
  media.className = "map-detail-card__media";
  if (checkpoint.imageUrl) {
    media.classList.add("is-loading");
    media.textContent = "Loading checkpoint photo…";
    mapService
      .loadCheckpointImage(checkpoint.checkpointId)
      .then((blob) => {
        const objectUrl = URL.createObjectURL(blob);
        const image = document.createElement("img");
        image.alt = `Photo of ${title.textContent}`;
        image.onload = () => URL.revokeObjectURL(objectUrl);
        image.src = objectUrl;
        media.classList.remove("is-loading");
        media.replaceChildren(image);
      })
      .catch(() => {
        media.classList.remove("is-loading");
        media.textContent = "No checkpoint photo is available.";
      });
  } else {
    media.classList.add("is-empty");
    media.textContent = "No checkpoint photo is available.";
  }
  article.append(media);

  const description = document.createElement("p");
  description.className = "map-detail-card__description";
  description.textContent = checkpoint.description || "No description was provided.";
  article.append(description);
  const details = document.createElement("dl");
  details.className = "map-detail-card__details";
  [
    ["Created by", checkpoint.createdBy],
    ["Coordinates", `${Number(checkpoint.latitude).toFixed(6)}, ${Number(checkpoint.longitude).toFixed(6)}`],
    ["Created", formatDetailDate(checkpoint.createdAt)],
    ["Last updated", formatDetailDate(checkpoint.updatedAt || checkpoint.createdAt)],
  ].forEach(([labelText, valueText]) => {
    if (!valueText) return;
    appendDetailRow(details, labelText, valueText);
  });
  article.append(details);

  const canChangeOwnedCheckpoint = state.canRequestCheckpointChanges
    && checkpoint.isOwnedByCurrentUser
    && checkpoint.status === "approved"
    && checkpoint.pendingChangeStatus !== "pending";
  if (state.canManageCheckpoints || canChangeOwnedCheckpoint) {
    const actions = document.createElement("div");
    actions.className = "map-detail-card__actions";

    const edit = document.createElement("button");
    edit.type = "button";
    edit.className = "map-button map-button--secondary";
    edit.textContent = "Edit checkpoint";
    edit.addEventListener("click", () => {
      openCheckpointForm(elements, state, checkpoint);
      closeDetailPanel(elements, state);
    });

    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "map-button map-button--danger";
    remove.textContent = "Delete checkpoint";
    remove.addEventListener("click", async () => {
      edit.disabled = true;
      remove.disabled = true;
      await deleteCheckpoint(elements, state, checkpoint);
      if (state.checkpoints.some((item) => item.checkpointId === checkpoint.checkpointId)) {
        edit.disabled = false;
        remove.disabled = false;
      }
    });

    actions.append(edit, remove);
    article.append(actions);
  }
  openDetailPanel(elements, article);
  state.map.flyTo({
    center: [Number(checkpoint.longitude), Number(checkpoint.latitude)],
    zoom: Math.max(state.map.getZoom(), 14),
    essential: true,
    padding: detailPanelPadding(),
  });
}

function createDetailBadge(text, modifier) {
  const badge = document.createElement("span");
  badge.className = `map-detail-badge ${modifier}`;
  badge.textContent = text;
  return badge;
}

function appendDetailRow(details, labelText, valueText) {
  const row = document.createElement("div");
  const label = document.createElement("dt");
  label.textContent = labelText;
  const value = document.createElement("dd");
  value.textContent = valueText;
  row.append(label, value);
  details.append(row);
}

function formatDetailDate(value) {
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? ""
    : new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" }).format(date);
}

function bindCheckpointManagement(elements, state) {
  const startPicking = () => beginCheckpointPicking(elements, state);
  elements.newCheckpointButton?.addEventListener("click", startPicking);
  elements.pickCheckpointButton.addEventListener("click", startPicking);
  elements.cancelPickCheckpointButton.addEventListener("click", () => {
    cancelCheckpointPicking(elements, state);
  });
  elements.cancelCheckpointButton.addEventListener("click", () => {
    closeCheckpointForm(elements, state);
  });
  elements.checkpointDialogCloseButton.addEventListener("click", () => {
    closeCheckpointForm(elements, state);
  });
  elements.checkpointImageInput.addEventListener("change", () => {
    const [file] = elements.checkpointImageInput.files || [];
    if (!file) {
      clearCheckpointImagePreview(elements, state);
      return;
    }
    const validationMessage = validateCheckpointImage(file);
    if (validationMessage) {
      elements.checkpointFormStatus.textContent = validationMessage;
      elements.checkpointImageInput.value = "";
      clearCheckpointImagePreview(elements, state);
      return;
    }
    elements.checkpointFormStatus.textContent = "";
    showCheckpointImagePreview(elements, state, file, file.name, "New photo selected");
  });
  state.map.on("click", (event) => {
    if (!state.isPickingCheckpointLocation) return;
    const latitude = Number(event.lngLat.lat.toFixed(6));
    const longitude = Number(event.lngLat.lng.toFixed(6));
    finishCheckpointPicking(elements, state, latitude, longitude);
  });
  document.addEventListener("keydown", (event) => {
    if (event.key !== "Escape") return;
    if (!elements.checkpointDialog.hidden) {
      closeCheckpointForm(elements, state);
    } else if (state.isPickingCheckpointLocation) {
      cancelCheckpointPicking(elements, state);
    }
  });
  elements.checkpointForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    const form = new FormData(elements.checkpointForm);
    const checkpointId = String(form.get("checkpointId") || "");
    const image = form.get("image");
    if (image instanceof File && image.size > 0) {
      const validationMessage = validateCheckpointImage(image);
      if (validationMessage) {
        elements.checkpointFormStatus.textContent = validationMessage;
        return;
      }
    }
    const request = new FormData();
    request.append("checkpointName", String(form.get("checkpointName") || "").trim());
    request.append("description", String(form.get("description") || "").trim());
    if (state.canManageCheckpoints) {
      request.append("latitude", String(form.get("latitude") || ""));
      request.append("longitude", String(form.get("longitude") || ""));
      request.append("riskLevel", String(form.get("riskLevel") || "unknown"));
      request.append("status", String(form.get("status") || "pending"));
      if (image instanceof File && image.size > 0) request.append("image", image, image.name);
    }
    elements.checkpointFormStatus.textContent = "";
    setCheckpointFormDisabled(elements, true);
    try {
      await mapService.saveCheckpoint(checkpointId, request);
      closeCheckpointForm(elements, state);
      if (state.canManageCheckpoints) {
        if (elements.checkpointStatus) elements.checkpointStatus.textContent = "Checkpoint saved.";
        state.checkpoints = await mapService.loadManagedCheckpoints();
        renderCheckpointManagement(elements, state);
      } else {
        await loadLatestCheckpoints(elements, state);
        window.alert("Your checkpoint update was sent for moderator approval.");
      }
      closeDetailPanel(elements, state);
      renderCheckpointMarkers(elements, state, state.checkpoints);
    } catch (error) {
      elements.checkpointFormStatus.textContent = error.message
        || `Unable to save checkpoint (HTTP ${error.status || "error"}).`;
    } finally {
      setCheckpointFormDisabled(elements, false);
    }
  });
}

function renderCheckpointManagement(elements, state) {
  if (!elements.checkpointList) return;
  const fragment = document.createDocumentFragment();
  if (!state.checkpoints.length) {
    const empty = document.createElement("p");
    empty.textContent = "No checkpoints found.";
    fragment.append(empty);
  }
  state.checkpoints.forEach((checkpoint) => {
    const row = document.createElement("article");
    row.className = "checkpoint-list__item";
    const content = document.createElement("div");
    const title = document.createElement("strong");
    title.textContent = checkpoint.checkpointName;
    const meta = document.createElement("span");
    meta.textContent = `${checkpoint.status} · ${checkpoint.riskLevel} · ${Number(checkpoint.latitude).toFixed(5)}, ${Number(checkpoint.longitude).toFixed(5)}`;
    content.append(title, meta);
    const actions = document.createElement("div");
    const edit = document.createElement("button");
    edit.type = "button";
    edit.className = "map-button map-button--secondary";
    edit.textContent = "Edit";
    edit.addEventListener("click", () => openCheckpointForm(elements, state, checkpoint));
    const remove = document.createElement("button");
    remove.type = "button";
    remove.className = "map-button map-button--danger";
    remove.textContent = "Delete";
    remove.addEventListener("click", () => deleteCheckpoint(elements, state, checkpoint));
    actions.append(edit, remove);
    row.append(content, actions);
    fragment.append(row);
  });
  elements.checkpointList.replaceChildren(fragment);
}

function beginCheckpointPicking(elements, state) {
  closeCheckpointForm(elements, state);
  closeDetailPanel(elements, state);
  state.isPickingCheckpointLocation = true;
  elements.pickCheckpointHint.hidden = false;
  elements.pickCheckpointButton.classList.add("is-active");
  elements.pickCheckpointButton.setAttribute("aria-pressed", "true");
  state.map.getCanvas().classList.add("is-picking-checkpoint");
  elements.canvas.focus({ preventScroll: true });
}

function cancelCheckpointPicking(elements, state) {
  state.isPickingCheckpointLocation = false;
  elements.pickCheckpointHint.hidden = true;
  elements.pickCheckpointButton.classList.remove("is-active");
  elements.pickCheckpointButton.setAttribute("aria-pressed", "false");
  state.map.getCanvas().classList.remove("is-picking-checkpoint");
  state.draftCheckpointMarker?.remove();
  state.draftCheckpointMarker = null;
}

function finishCheckpointPicking(elements, state, latitude, longitude) {
  state.isPickingCheckpointLocation = false;
  elements.pickCheckpointHint.hidden = true;
  elements.pickCheckpointButton.classList.remove("is-active");
  elements.pickCheckpointButton.setAttribute("aria-pressed", "false");
  state.map.getCanvas().classList.remove("is-picking-checkpoint");

  state.draftCheckpointMarker?.remove();
  const markerElement = document.createElement("div");
  markerElement.className = "checkpoint-draft-marker";
  markerElement.setAttribute("aria-hidden", "true");
  state.draftCheckpointMarker = new window.mapboxgl.Marker({
    element: markerElement,
    anchor: "bottom",
  })
    .setLngLat([longitude, latitude])
    .addTo(state.map);

  openCheckpointForm(elements, state, null, { latitude, longitude });
}

function openCheckpointForm(elements, state, checkpoint = null, coordinates = null) {
  const form = elements.checkpointForm;
  const sequence = ++state.checkpointFormSequence;
  form.reset();
  clearCheckpointImagePreview(elements, state);
  elements.checkpointFormStatus.textContent = "";
  form.elements.checkpointId.value = checkpoint?.checkpointId || "";
  form.elements.checkpointName.value = checkpoint?.checkpointName || "";
  form.elements.description.value = checkpoint?.description || "";
  form.elements.latitude.value = checkpoint?.latitude ?? coordinates?.latitude ?? "";
  form.elements.longitude.value = checkpoint?.longitude ?? coordinates?.longitude ?? "";
  form.elements.riskLevel.value = checkpoint?.riskLevel || "unknown";
  form.elements.status.value = checkpoint?.status || "pending";
  const isUserRequest = checkpoint && !state.canManageCheckpoints;
  elements.checkpointDialogTitle.textContent = isUserRequest
    ? "Request checkpoint edit"
    : checkpoint ? "Edit checkpoint" : "New checkpoint";
  elements.checkpointDialog.querySelectorAll("[data-checkpoint-manager-field]").forEach((field) => {
    field.hidden = Boolean(isUserRequest);
  });
  const latitude = Number(form.elements.latitude.value);
  const longitude = Number(form.elements.longitude.value);
  elements.checkpointDialogLocation.textContent = isUserRequest
    ? "The checkpoint location, risk level, and photo will remain unchanged."
    : isCoordinate(latitude, longitude)
    ? `Selected location: ${latitude.toFixed(6)}, ${longitude.toFixed(6)}`
    : "Enter the checkpoint coordinates.";
  elements.checkpointDialog.hidden = false;
  if (checkpoint?.imageUrl && !isUserRequest) {
    elements.checkpointImagePreview.hidden = false;
    elements.checkpointImageName.textContent = "Current checkpoint photo";
    elements.checkpointImageNote.textContent = "Choose a new file only if you want to replace it.";
    mapService.loadCheckpointImage(checkpoint.checkpointId)
      .then((blob) => {
        if (sequence !== state.checkpointFormSequence || elements.checkpointDialog.hidden) return;
        setCheckpointPreviewSource(elements, state, blob);
      })
      .catch(() => {
        if (sequence === state.checkpointFormSequence) {
          elements.checkpointImagePreview.hidden = true;
        }
      });
  }
  window.requestAnimationFrame(() => form.elements.checkpointName.focus());
}

function closeCheckpointForm(elements, state) {
  state.checkpointFormSequence++;
  elements.checkpointDialog.hidden = true;
  elements.checkpointForm.reset();
  elements.checkpointFormStatus.textContent = "";
  clearCheckpointImagePreview(elements, state);
  cancelCheckpointPicking(elements, state);
}

function validateCheckpointImage(file) {
  if (!file.type.startsWith("image/")) return "Please select a valid image file.";
  if (file.size <= 0 || file.size > MAX_CHECKPOINT_IMAGE_BYTES) {
    return "Checkpoint photos must be no larger than 10 MB.";
  }
  return "";
}

function showCheckpointImagePreview(elements, state, file, name, note) {
  setCheckpointPreviewSource(elements, state, file);
  elements.checkpointImageName.textContent = name;
  elements.checkpointImageNote.textContent = note;
  elements.checkpointImagePreview.hidden = false;
}

function setCheckpointPreviewSource(elements, state, blob) {
  if (state.checkpointPreviewUrl) URL.revokeObjectURL(state.checkpointPreviewUrl);
  state.checkpointPreviewUrl = URL.createObjectURL(blob);
  elements.checkpointImagePreviewImage.src = state.checkpointPreviewUrl;
}

function clearCheckpointImagePreview(elements, state) {
  if (state.checkpointPreviewUrl) URL.revokeObjectURL(state.checkpointPreviewUrl);
  state.checkpointPreviewUrl = null;
  elements.checkpointImagePreviewImage.removeAttribute("src");
  elements.checkpointImageName.textContent = "";
  elements.checkpointImageNote.textContent = "";
  elements.checkpointImagePreview.hidden = true;
}

async function deleteCheckpoint(elements, state, checkpoint) {
  const prompt = state.canManageCheckpoints
    ? `Delete checkpoint "${checkpoint.checkpointName}"?`
    : `Send a request to delete checkpoint "${checkpoint.checkpointName}"?`;
  if (!window.confirm(prompt)) return;
  try {
    await mapService.deleteCheckpoint(checkpoint.checkpointId);
    if (state.canManageCheckpoints) {
      state.checkpoints = state.checkpoints.filter(
        (item) => item.checkpointId !== checkpoint.checkpointId,
      );
      renderCheckpointManagement(elements, state);
    } else {
      await loadLatestCheckpoints(elements, state);
    }
    closeDetailPanel(elements, state);
    renderCheckpointMarkers(elements, state, state.checkpoints);
    if (state.canManageCheckpoints) {
      if (elements.checkpointStatus) elements.checkpointStatus.textContent = "Checkpoint deleted.";
    } else {
      window.alert("Your checkpoint deletion was sent for moderator approval.");
    }
  } catch (error) {
    if (!state.canManageCheckpoints) {
      window.alert(error.message || `Unable to request checkpoint deletion (HTTP ${error.status || "error"}).`);
    } else if (elements.checkpointStatus) {
      elements.checkpointStatus.textContent = `Unable to delete checkpoint (HTTP ${error.status || "error"}).`;
    }
  }
}

function mergeCheckpoints(publicCheckpoints, ownedCheckpoints) {
  const checkpoints = new Map(publicCheckpoints.map((item) => [item.checkpointId, item]));
  ownedCheckpoints.forEach((item) => checkpoints.set(item.checkpointId, item));
  return [...checkpoints.values()];
}

function setCheckpointFormDisabled(elements, disabled) {
  elements.checkpointForm.querySelectorAll("input, textarea, select, button").forEach((control) => {
    control.disabled = disabled;
  });
}

function loadMapboxSdk(version) {
  if (window.mapboxgl?.Map) return Promise.resolve();

  const sdkVersion = /^[0-9.]+$/.test(version ?? "") ? version : DEFAULT_SDK_VERSION;
  const baseUrl = `https://api.mapbox.com/mapbox-gl-js/v${sdkVersion}`;
  loadMapboxStyles(`${baseUrl}/mapbox-gl.css`);

  return new Promise((resolve, reject) => {
    const script = document.createElement("script");
    let timeoutId;
    const cleanup = () => {
      window.clearTimeout(timeoutId);
      script.onload = null;
      script.onerror = null;
    };

    script.async = true;
    script.src = `${baseUrl}/mapbox-gl.js`;
    script.onload = () => {
      cleanup();
      if (window.mapboxgl?.Map) resolve();
      else reject(new Error("The Mapbox SDK loaded but did not initialize."));
    };
    script.onerror = () => {
      cleanup();
      script.remove();
      reject(new Error("The Mapbox SDK could not be loaded. Check the network connection."));
    };
    timeoutId = window.setTimeout(() => {
      cleanup();
      script.remove();
      reject(new Error("The Mapbox SDK did not become ready within 15 seconds."));
    }, 15000);
    document.head.append(script);
  });
}

function loadMapboxStyles(url) {
  if (document.querySelector("link[data-mapbox-styles]")) return;

  const stylesheet = document.createElement("link");
  stylesheet.rel = "stylesheet";
  stylesheet.href = url;
  stylesheet.dataset.mapboxStyles = "true";
  document.head.append(stylesheet);
}

function createMap(canvas, configuration) {
  window.mapboxgl.accessToken = configuration.apiKey;
  const map = new window.mapboxgl.Map({
    container: canvas,
    style: configuration.styleUrl,
    center: DEFAULT_CENTER,
    zoom: DEFAULT_ZOOM,
    language: MAP_LANGUAGE,
    worldview: MAP_WORLDVIEW,
  });
  map.addControl(new window.mapboxgl.NavigationControl(), "top-right");
  map.addControl(
    new window.mapboxgl.GeolocateControl({
      positionOptions: { enableHighAccuracy: true },
      trackUserLocation: true,
      showUserHeading: true,
      showAccuracyCircle: true,
    }),
    "top-right",
  );
  return map;
}

function ensureMapboxSupport() {
  if (typeof window.mapboxgl?.supported === "function" && !window.mapboxgl.supported()) {
    throw new Error(WEBGL_UNAVAILABLE_MESSAGE);
  }
}

function normalizeMapInitializationError(error) {
  const message = String(error?.message ?? error ?? "");
  if (/web\s*gl|graphics context/i.test(message)) {
    return new Error(WEBGL_UNAVAILABLE_MESSAGE);
  }
  return error instanceof Error && error.message
    ? error
    : new Error("Unable to initialize Mapbox.");
}

function applyVietnamLocalization(map) {
  map.setLanguage(MAP_LANGUAGE);
  map.setWorldview(MAP_WORLDVIEW);
}

function addVietnamMaritimeLabels(map) {
  if (!map.getSource(VIETNAM_MARITIME_LABELS_SOURCE)) {
    map.addSource(VIETNAM_MARITIME_LABELS_SOURCE, {
      type: "geojson",
      data: VIETNAM_MARITIME_LABELS,
    });
  }

  if (!map.getLayer(EAST_SEA_LABEL_LAYER)) {
    map.addLayer({
      id: EAST_SEA_LABEL_LAYER,
      type: "symbol",
      source: VIETNAM_MARITIME_LABELS_SOURCE,
      minzoom: 3,
      maxzoom: 9,
      filter: ["==", ["get", "kind"], "sea"],
      layout: {
        "text-field": ["get", "label"],
        "text-font": ["Open Sans Italic", "Arial Unicode MS Regular"],
        "text-size": ["interpolate", ["linear"], ["zoom"], 3, 14, 7, 22],
        "text-letter-spacing": 0.15,
        "text-allow-overlap": true,
        "text-ignore-placement": true,
      },
      paint: {
        "text-color": "#356b8c",
        "text-halo-color": "rgba(255, 255, 255, 0.9)",
        "text-halo-width": 1.5,
      },
    });
  }

  if (!map.getLayer(VIETNAM_ARCHIPELAGO_LABELS_LAYER)) {
    map.addLayer({
      id: VIETNAM_ARCHIPELAGO_LABELS_LAYER,
      type: "symbol",
      source: VIETNAM_MARITIME_LABELS_SOURCE,
      minzoom: 3,
      maxzoom: 8,
      filter: ["==", ["get", "kind"], "archipelago"],
      layout: {
        "text-field": ["get", "label"],
        "text-font": ["Open Sans Semibold", "Arial Unicode MS Bold"],
        "text-size": ["interpolate", ["linear"], ["zoom"], 3, 11, 7, 16],
        "text-max-width": 14,
        "text-allow-overlap": true,
        "text-ignore-placement": true,
      },
      paint: {
        "text-color": "#8a2d1d",
        "text-halo-color": "rgba(255, 255, 255, 0.95)",
        "text-halo-width": 1.5,
      },
    });
  }

  if (!map.getLayer(VIETNAM_ISLAND_POINTS_LAYER)) {
    map.addLayer({
      id: VIETNAM_ISLAND_POINTS_LAYER,
      type: "circle",
      source: VIETNAM_MARITIME_LABELS_SOURCE,
      minzoom: 6,
      filter: ["==", ["get", "kind"], "island"],
      paint: {
        "circle-radius": ["interpolate", ["linear"], ["zoom"], 6, 3, 12, 7, 18, 10],
        "circle-color": "#d63c2f",
        "circle-stroke-color": "#ffffff",
        "circle-stroke-width": 2,
      },
    });
  }

  if (!map.getLayer(VIETNAM_ISLAND_LABELS_LAYER)) {
    map.addLayer({
      id: VIETNAM_ISLAND_LABELS_LAYER,
      type: "symbol",
      source: VIETNAM_MARITIME_LABELS_SOURCE,
      minzoom: 6,
      filter: ["==", ["get", "kind"], "island"],
      layout: {
        "text-field": ["get", "label"],
        "text-font": ["Open Sans Semibold", "Arial Unicode MS Bold"],
        "text-size": ["interpolate", ["linear"], ["zoom"], 6, 11, 12, 15],
        "text-anchor": "left",
        "text-offset": [0.8, 0],
        "text-max-width": 12,
        "text-allow-overlap": true,
        "text-ignore-placement": true,
      },
      paint: {
        "text-color": "#641d14",
        "text-halo-color": "rgba(255, 255, 255, 0.98)",
        "text-halo-width": 2,
      },
    });
  }
}

function waitForMapLoad(map) {
  if (map.loaded()) return Promise.resolve();

  return new Promise((resolve, reject) => {
    let lastError = null;
    const cleanup = () => {
      window.clearTimeout(timeoutId);
      map.off("load", onLoad);
      map.off("error", onError);
    };
    const onLoad = () => {
      cleanup();
      resolve();
    };
    const onError = (event) => {
      lastError = event?.error || null;
      console.warn("Mapbox resource failed while loading.", lastError);
    };
    const timeoutId = window.setTimeout(() => {
      cleanup();
      const message = String(lastError?.message ?? lastError ?? "");
      reject(
        message.toLowerCase().includes("failed to fetch")
          ? new Error(
              "Mapbox could not load map resources. Check the public token and its URL restrictions.",
            )
          : lastError ||
              new Error(
                "The Mapbox base map did not load within 20 seconds. Check the token and allowed URLs.",
              ),
      );
    }, 20000);
    map.on("load", onLoad);
    map.on("error", onError);
  });
}

function bindSearch(elements, state) {
  elements.searchForm.addEventListener("submit", async (event) => {
    event.preventDefault();
    const query = elements.searchInput.value.trim();
    if (query.length < 2) {
      elements.searchStatus.textContent = "Enter at least 2 characters to search.";
      elements.searchInput.focus();
      return;
    }

    setSearchLoading(elements, true);
    elements.searchStatus.textContent = "Searching addresses and places...";
    elements.searchResults.hidden = true;

    try {
      const results = await mapService.searchPlaces(query);
      renderSearchResults(elements, state, results);
      elements.searchStatus.textContent = results.length
        ? `${results.length} place${results.length === 1 ? "" : "s"} found.`
        : "No places matched your search.";
      elements.clearSearchButton.hidden = false;
    } catch (error) {
      console.error("Place search failed.", error);
      elements.searchStatus.textContent =
        "Location search failed. Check the network and Mapbox AccessToken, then try again.";
    } finally {
      setSearchLoading(elements, false);
    }
  });

  elements.clearSearchButton.addEventListener("click", () => clearSelection(elements, state));
}

function renderSearchResults(elements, state, results) {
  const fragment = document.createDocumentFragment();
  results.forEach((place) => {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "map-search-result";

    const title = document.createElement("strong");
    title.textContent = place.name || place.display;
    const address = document.createElement("span");
    address.textContent = place.address || place.display;

    button.append(title, address);
    button.addEventListener("click", () => selectPlace(elements, state, place));
    fragment.append(button);
  });
  elements.searchResults.replaceChildren(fragment);
  elements.searchResults.hidden = results.length === 0;
}

async function selectPlace(elements, state, place) {
  state.selectedRefId = place.refId;
  elements.searchStatus.textContent = "Loading location details...";

  try {
    const detail = await mapService.loadPlaceDetail(place.refId);
    if (state.selectedRefId !== place.refId) return;
    if (!isCoordinate(detail.latitude, detail.longitude)) {
      throw new Error("Mapbox returned invalid coordinates for this place.");
    }

    showPlaceOnMap(elements, state, detail, place);
    elements.searchResults.hidden = true;
    elements.searchStatus.textContent = "Location selected.";
  } catch (error) {
    console.error("Place detail failed.", error);
    if (state.selectedRefId === place.refId) {
      elements.searchStatus.textContent = "Unable to load this location's details.";
    }
  }
}

function showPlaceOnMap(elements, state, detail, suggestion) {
  state.selectedMarker?.remove();
  const coordinate = [Number(detail.longitude), Number(detail.latitude)];
  const markerElement = document.createElement("div");
  markerElement.className = "place-marker";
  markerElement.setAttribute("aria-hidden", "true");
  const marker = new window.mapboxgl.Marker({ element: markerElement, anchor: "bottom" })
    .setLngLat(coordinate)
    .addTo(state.map);
  state.selectedMarker = marker;
  state.activeCheckpointElement?.classList.remove("is-active");
  state.activeCheckpointElement = null;
  openDetailPanel(elements, createLocationDetail(detail, suggestion));
  state.map.flyTo({
    center: coordinate,
    zoom: LOCATION_ZOOM,
    essential: true,
    padding: detailPanelPadding(),
  });
}

function createLocationDetail(detail, suggestion) {
  const article = document.createElement("article");
  article.className = "map-detail-card";

  const eyebrow = document.createElement("p");
  eyebrow.className = "map-detail-card__eyebrow";
  eyebrow.textContent = "Selected place";

  const title = document.createElement("h2");
  title.className = "map-detail-card__title";
  title.textContent = detail.name || suggestion.name || "Selected location";

  const address = document.createElement("p");
  address.className = "map-detail-card__address";
  address.textContent = detail.display || detail.address || suggestion.display || "";

  const details = document.createElement("dl");
  details.className = "map-detail-card__details";
  const rows = [
    ["Street", detail.street],
    ["Ward", detail.ward],
    ["District", detail.district],
    ["City / Province", detail.city],
    [
      "Coordinates",
      `${Number(detail.latitude).toFixed(6)}, ${Number(detail.longitude).toFixed(6)}`,
    ],
  ];
  rows
    .filter(([, value]) => String(value ?? "").trim())
    .forEach(([labelText, valueText]) => {
      appendDetailRow(details, labelText, valueText);
    });

  article.append(eyebrow, title);
  if (address.textContent) article.append(address);
  article.append(details);
  return article;
}

function openDetailPanel(elements, content) {
  elements.detailContent.replaceChildren(content);
  elements.detailPanel.inert = false;
  elements.detailPanel.classList.add("is-open");
  elements.detailPanel.closest(".map-page")?.classList.add("is-detail-open");
  elements.detailPanel.setAttribute("aria-hidden", "false");
}

function closeDetailPanel(elements, state) {
  elements.detailPanel.classList.remove("is-open");
  elements.detailPanel.closest(".map-page")?.classList.remove("is-detail-open");
  elements.detailPanel.setAttribute("aria-hidden", "true");
  elements.detailPanel.inert = true;
  state.activeCheckpointElement?.classList.remove("is-active");
  state.activeCheckpointElement = null;
}

function detailPanelPadding() {
  return window.matchMedia("(max-width: 40rem)").matches
    ? { top: 40, right: 20, bottom: 300, left: 20 }
    : { top: 40, right: 40, bottom: 40, left: 420 };
}

function clearSelection(elements, state) {
  elements.searchInput.value = "";
  elements.searchStatus.textContent = "";
  elements.searchResults.replaceChildren();
  elements.searchResults.hidden = true;
  elements.clearSearchButton.hidden = true;
  state.selectedRefId = null;
  state.selectedMarker?.remove();
  state.selectedMarker = null;
  closeDetailPanel(elements, state);
  state.map.flyTo({ center: DEFAULT_CENTER, zoom: DEFAULT_ZOOM });
  elements.searchInput.focus();
}

function setLoading(elements, isLoading) {
  elements.loading.hidden = !isLoading;
}

function setSearchLoading(elements, isLoading) {
  elements.searchInput.disabled = isLoading;
  elements.searchButton.disabled = isLoading;
}

function showMapError(elements, message) {
  elements.error.textContent = message;
  elements.error.hidden = false;
  elements.retryButton.hidden = false;
}

function isCoordinate(latitude, longitude) {
  const lat = Number(latitude);
  const lng = Number(longitude);
  return Number.isFinite(lat) && Number.isFinite(lng) && lat >= -90 && lat <= 90 && lng >= -180 && lng <= 180;
}
