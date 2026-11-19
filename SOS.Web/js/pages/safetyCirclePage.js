import { safetyCircleService } from "../services/safetyCircleService.js";
import { createModal } from "../components/modal.js";
import { setLoading } from "../components/loading.js";
import { liveLocationSharingService } from "../services/liveLocationSharingService.js";
import { isSafetyCircleVisible, setSafetyCircleVisible } from "../utils/safetyCircleMapPreferences.js";
import { credibilityService } from "../services/credibilityService.js";

function errorMessage(error) {
  if (error?.status === 401) return "Your session is missing or has expired. Please sign in again.";
  if (error?.status === 403) return "You do not have access to this Safety Circle.";
  return "Something went wrong. Please try again.";
}

function makeElement(tag, className, text) {
  const element = document.createElement(tag);
  if (className) element.className = className;
  if (text !== undefined) element.textContent = text;
  return element;
}

function memberAvatar(member) {
  const avatar = makeElement("div", "safety-circle__avatar");
  const initials = String(member.fullName ?? "")
    .trim()
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0].toUpperCase())
    .join("") || "?";
  const fallback = makeElement("span", "safety-circle__initials", initials);
  fallback.setAttribute("aria-hidden", "true");
  avatar.append(fallback);
  if (member.avatarUrl) {
    const image = document.createElement("img");
    image.alt = "";
    image.src = member.avatarUrl;
    image.addEventListener("load", () => { fallback.hidden = true; });
    image.addEventListener("error", () => { image.remove(); });
    avatar.append(image);
  }
  return avatar;
}

function openDialog(dialog, trigger, fallbackFocus) {
  document.body.append(dialog);
  dialog.addEventListener("close", () => {
    dialog.remove();
    if (!document.querySelector("dialog[open]")) {
      (trigger?.isConnected ? trigger : fallbackFocus)?.focus();
    }
  }, { once: true });
  dialog.showModal();
}

export function mountSafetyCircle(root, session) {
  const loading = root.querySelector("[data-loading]");
  const error = root.querySelector("[data-error]");
  const errorText = root.querySelector("[data-error-message]");
  const retry = root.querySelector("[data-retry]");
  const signIn = root.querySelector("[data-sign-in]");
  const layout = root.querySelector("[data-layout]");
  const scene = root.querySelector("[data-scene]");
  const people = root.querySelector("[data-people]");
  const centerCount = root.querySelector("[data-center-count]");
  const count = root.querySelector("[data-member-count]");
  const membersTotal = root.querySelector("[data-members-total]");
  const sharingCount = root.querySelector("[data-sharing-count]");
  const feedback = root.querySelector("[data-feedback]");
  const heading = root.querySelector("#safety-circle-title");
  const addMember = root.querySelector("[data-add-member]");
  const joinCircle = root.querySelector("[data-join-circle]");
  const membershipsList = root.querySelector("[data-memberships-list]");
  const membershipsLoading = root.querySelector("[data-memberships-loading]");
  const membershipsError = root.querySelector("[data-memberships-error]");
  const membershipsEmpty = root.querySelector("[data-memberships-empty]");
  const membershipsRetry = root.querySelector("[data-memberships-retry]");
  const ownerLiveControl = root.querySelector("[data-owner-live-control]");
  const ownerMapToggle = root.querySelector("[data-owner-map-toggle]");
  heading.tabIndex = -1;
  let owner = null;
  let members = [];
  let isLoading = false;
  let overviewRefreshPending = false;
  let membershipsAreLoading = false;
  let membershipsRefreshPending = false;
  let ownLiveStatus = liveLocationSharingService.getStatus();
  let ownCircleId = null;
  const shareControls = new Map();
  let freshnessTimer = null;
  const consentPending = new Set();
  const shareBusy = new Set();
  const compactOrbit = window.matchMedia("(max-width: 22rem)");
  let manageAccess = null;
  let credibilityScore = null;

  async function loadManageAccess() {
    try {
      const status = await credibilityService.getAccess();
      credibilityScore = Number(status?.score);
      manageAccess = status?.features?.find(
        (item) => item.featureCode === "SAFETY_CIRCLE_MANAGE",
      ) ?? null;
    } catch {
      // The backend remains authoritative if this optional UI pre-check fails.
    }
  }

  async function ensureManageAccess(action) {
    if (!manageAccess) await loadManageAccess();
    if (manageAccess?.isAllowed !== false) return true;
    const required = Number(manageAccess.requiredScore);
    const requiredText = Number.isFinite(required) && required > 0
      ? ` This action requires at least ${required} credibility points.`
      : "";
    const scoreText = Number.isFinite(credibilityScore)
      ? ` Current score: ${credibilityScore}.`
      : "";
    window.alert(`You cannot ${action} at your current credibility level.${requiredText}${scoreText}`);
    return false;
  }

  void loadManageAccess();

  ownerMapToggle.addEventListener("change", () => {
    if (!ownCircleId) return;
    setSafetyCircleVisible(session.userId, ownCircleId, ownerMapToggle.checked);
    showFeedback(ownerMapToggle.checked
      ? "Your Safety Circle members will be shown on the map."
      : "Your Safety Circle members were hidden from the map.");
  });

  function showFeedback(message, isError = false) {
    feedback.textContent = message;
    feedback.hidden = !message;
    feedback.setAttribute("role", isError ? "alert" : "status");
    feedback.classList.toggle("safety-circle__feedback--error", isError);
  }

  function refreshShareControls() {
    if (freshnessTimer !== null) window.clearTimeout(freshnessTimer);
    freshnessTimer = null;
    for (const [circleId, { container }] of shareControls) {
      if (!container.isConnected) continue;
      const state = ownLiveStatus;
      const watching = liveLocationSharingService.isWatching();
      const active = state.active || watching;
      const button = container.querySelector("button");
      const status = container.querySelector("[data-live-status]");
      button.textContent = active ? "Stop sharing" : "Share my location";
      button.disabled = shareBusy.has(circleId);
      status.hidden = !active;
      if (state.active && state.lastCapturedAt) {
        const freshForMs = Date.parse(state.lastCapturedAt) + 30000 - Date.now();
        status.textContent = freshForMs > 0
          ? `Sharing live · Last update ${new Date(state.lastCapturedAt).toLocaleTimeString()}`
          : `Waiting for fresh location · Last update ${new Date(state.lastCapturedAt).toLocaleTimeString()}`;
        if (freshForMs > 0) {
          freshnessTimer = window.setTimeout(refreshShareControls, freshForMs + 20);
        }
      } else if (watching) {
        status.textContent = "Waiting for GPS…";
      } else if (state.active) {
        status.textContent = "Sharing is active on another device or tab.";
      }
    }
  }

  function openShareDialog(circleId, trigger) {
    const dialog = createModal({ title: "Share my live location" });
    const content = dialog.querySelector(".modal__content");
    const label = makeElement("label", "safety-circle__field-label", "Sharing duration");
    const select = document.createElement("select");
    for (const [value, title] of [["15m", "15 minutes"], ["1h", "1 hour"],
      ["8h", "8 hours"], ["untilStopped", "Until stopped"]]) {
      const option = document.createElement("option");
      option.value = value;
      option.textContent = title;
      select.append(option);
    }
    label.append(select);
    const actions = closeAction(dialog);
    const confirm = makeElement("button", "safety-circle__button safety-circle__button--primary", "Start sharing");
    confirm.type = "button";
    confirm.addEventListener("click", () => {
      const duration = select.value;
      dialog.close();
      try { liveLocationSharingService.start(duration); }
      catch (error) { showFeedback(error?.message || "Could not share location.", true); }
      refreshShareControls();
    });
    actions.append(confirm);
    content.append(label, makeElement("p", "safety-circle__field-help",
      "Your accepted circle members can see your current location while sharing is active."), actions);
    openDialog(dialog, trigger, heading);
    select.focus();
  }

  function addShareControl(container, circleId) {
    container.replaceChildren();
    const status = makeElement("span", "safety-circle__live-status");
    status.dataset.liveStatus = "";
    const button = makeElement("button", "safety-circle__button", "Share my location");
    button.type = "button";
    button.addEventListener("click", async () => {
      if (!ownLiveStatus.active && !liveLocationSharingService.isWatching()) {
        if (!await ensureManageAccess("enable Safety Circle location sharing")) return;
        openShareDialog(circleId, button);
        return;
      }
      shareBusy.add(circleId);
      refreshShareControls();
      try {
        await liveLocationSharingService.stop();
        showFeedback("Location sharing stopped.");
      } catch (error) {
        showFeedback(error?.message || "Could not confirm stop sharing with the server. Retry.", true);
      } finally {
        shareBusy.delete(circleId);
        refreshShareControls();
      }
    });
    container.append(status, button);
    shareControls.set(circleId, { container });
    refreshShareControls();
  }

  async function syncOwnLocations() {
    try {
      ownLiveStatus = await liveLocationSharingService.refreshStatus();
      refreshShareControls();
    } catch (error) {
      showFeedback(error?.message || "Could not refresh live sharing status.", true);
    }
  }

  function render() {
    people.replaceChildren();
    const stats = safetyCircleService.getCircleStats(members);
    const countText = `${stats.totalPeople} ${stats.totalPeople === 1 ? "person" : "people"}`;
    count.textContent = String(stats.totalPeople);
    membersTotal.textContent = String(stats.memberCount);
    sharingCount.textContent = String(stats.sharingConsentCount);
    centerCount.textContent = countText;
    layout.hidden = false;

    const ownerButton = makeElement("button", "safety-circle__person safety-circle__person--owner");
    ownerButton.type = "button";
    ownerButton.append(memberAvatar(owner));
    const crown = makeElement("span", "safety-circle__owner-crown", "✓");
    crown.setAttribute("aria-hidden", "true");
    ownerButton.append(crown);
    ownerButton.append(makeElement("strong", "safety-circle__name", owner.fullName || "Circle owner"));
    ownerButton.setAttribute("aria-label", `${owner.fullName}, you are the circle owner`);
    ownerButton.addEventListener("click", () => openOwnerDetail(owner, ownerButton));
    people.append(ownerButton);

    const maxSlots = compactOrbit.matches ? 4 : 6;
    const visible = members.length > maxSlots ? members.slice(0, maxSlots - 1) : members;
    const slotCount = visible.length + (members.length > maxSlots ? 1 : 0);
    visible.forEach((member, index) => {
      const button = makeElement("button", "safety-circle__person safety-circle__person--member");
      button.type = "button";
      const displayName = safetyCircleService.getMemberDisplayName(member);
      positionPerson(button, index, slotCount);
      button.append(memberAvatar(member));
      button.append(makeElement("strong", "safety-circle__name", displayName || "Unnamed member"));
      if (member.status === "invited") {
        button.append(makeElement("span", "safety-circle__label", "Join request pending"));
      }
      button.title = displayName || "Unnamed member";
      button.setAttribute("aria-label", `View ${displayName || "unnamed member"}`);
      button.addEventListener("click", () => openMemberDetail(member, button));
      people.append(button);
    });
    if (members.length > maxSlots) {
      const more = makeElement("button", "safety-circle__person safety-circle__person--more");
      more.type = "button";
      positionPerson(more, slotCount - 1, slotCount);
      more.append(makeElement("span", "safety-circle__avatar", `+${members.length - visible.length}`));
      more.append(makeElement("strong", "safety-circle__name", "More members"));
      more.addEventListener("click", () => openMoreMembers(members.slice(visible.length), more));
      people.append(more);
    }
  }

  function positionPerson(element, index, total) {
    const angle = total === 1 ? 90 : total === 2
      ? 45 + index * 90
      : total === 3 ? 10 + index * 80
      : -45 + index * (270 / (total - 1));
    const radians = angle * Math.PI / 180;
    element.style.left = `${(50 + 40 * Math.cos(radians)).toFixed(2)}%`;
    element.style.top = `${(50 + 40 * Math.sin(radians)).toFixed(2)}%`;
  }

  function detailHeader(person, label) {
    const header = makeElement("div", "safety-circle__detail-header");
    header.append(memberAvatar(person));
    const text = makeElement("div", "safety-circle__detail-heading");
    text.append(makeElement("strong", "safety-circle__name", person.fullName || "Unnamed member"));
    text.append(makeElement("span", "safety-circle__label", label));
    header.append(text);
    return header;
  }

  function closeAction(dialog) {
    const actions = makeElement("div", "safety-circle__dialog-actions");
    const close = makeElement("button", "safety-circle__button", "Close");
    close.type = "button";
    close.addEventListener("click", () => dialog.close());
    actions.append(close);
    return actions;
  }

  function openCircleCodeDialog(mode, trigger) {
    const addMode = mode === "add";
    const dialog = createModal({ title: addMode ? "Add a member" : "Join a Safety Circle" });
    dialog.classList.add("modal--safety-circle-code");
    const content = dialog.querySelector(".modal__content");
    const description = makeElement("p", "safety-circle__dialog-member", addMode
      ? "Enter another user's Profile connection code or scan their QR to add them to your Safety Circle."
      : "Enter the Circle owner's Profile connection code or scan their QR. The owner must approve your request before you join.");
    const form = makeElement("form", "safety-circle__form");
    form.noValidate = true;
    const label = makeElement("label", "safety-circle__field-label", addMode
      ? "Profile connection code"
      : "Safety Circle code");
    const codeInput = document.createElement("input");
    codeInput.type = "text";
    codeInput.maxLength = 100;
    codeInput.autocomplete = "off";
    codeInput.required = true;
    label.append(codeInput);
    const help = makeElement("p", "safety-circle__field-help", addMode
      ? "Preview the user before adding them to your Circle."
      : "Preview the Circle before sending your request.");
    const validation = makeElement("p", "safety-circle__validation");
    validation.setAttribute("role", "alert");
    validation.hidden = true;

    const actions = closeAction(dialog);
    const scan = makeElement("button", "safety-circle__button", "Scan QR");
    scan.type = "button";
    const preview = makeElement("button", "safety-circle__button safety-circle__button--primary",
      addMode ? "Preview member" : "Preview Circle");
    preview.type = "submit";
    actions.append(scan, preview);
    form.append(label, help, validation, actions);

    const previewPanel = makeElement("div", "safety-circle__join-preview");
    previewPanel.hidden = true;
    const previewTitle = makeElement("h3", "");
    const previewOwner = makeElement("p", "");
    const confirm = makeElement("button", "safety-circle__button safety-circle__button--primary",
      addMode ? "Add to my Safety Circle" : "Request to join");
    confirm.type = "button";
    previewPanel.append(previewTitle, previewOwner, confirm);

    const success = makeElement("p", "safety-circle__feedback");
    success.setAttribute("role", "status");
    success.hidden = true;
    const successActions = closeAction(dialog);
    successActions.hidden = true;
    content.append(description, form, previewPanel, success, successActions);

    let currentPreview = null;
    let checking = false;
    let sending = false;

    function showCodeError(message) {
      validation.textContent = message;
      validation.hidden = false;
    }

    function resetPreview() {
      currentPreview = null;
      previewPanel.hidden = true;
      validation.hidden = true;
    }

    codeInput.addEventListener("input", resetPreview);
    dialog.addEventListener("cancel", (event) => {
      if (checking || sending) event.preventDefault();
    });

    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      if (checking || sending) return;
      const code = codeInput.value.trim();
      resetPreview();
      success.hidden = true;
      if (!code) {
        showCodeError(addMode ? "Enter a Profile connection code." : "Enter a Safety Circle code.");
        codeInput.focus();
        return;
      }

      checking = true;
      preview.disabled = true;
      scan.disabled = true;
      preview.textContent = "Checking…";
      try {
        currentPreview = addMode
          ? await safetyCircleService.previewMemberByCode(code)
          : await safetyCircleService.getJoinPreview(code);
        previewTitle.textContent = addMode ? currentPreview.fullName : currentPreview.circleName;
        previewOwner.textContent = addMode
          ? "Profile verified and ready to add."
          : `Owned by ${currentPreview.ownerName}`;
        previewPanel.hidden = false;
        confirm.focus();
      } catch (requestError) {
        const messages = {
          400: addMode ? "Enter a valid Profile connection code." : "Enter a valid Safety Circle code.",
          401: addMode ? "Please sign in before adding a member." : "Please sign in before viewing this Circle.",
          404: addMode ? "No active user was found for this code." : "No active Circle owner was found for this code.",
          409: addMode ? "This is your own code or this user is already in your Circle." : "You cannot join your own Safety Circle.",
        };
        showCodeError(messages[requestError.status] || "Could not check this code. Please try again.");
      } finally {
        checking = false;
        preview.disabled = false;
        scan.disabled = false;
        preview.textContent = addMode ? "Preview member" : "Preview Circle";
      }
    });

    confirm.addEventListener("click", async () => {
      if (!currentPreview || sending) return;
      sending = true;
      validation.hidden = true;
      confirm.disabled = true;
      confirm.textContent = addMode ? "Adding member…" : "Sending request…";
      try {
        const result = addMode
          ? await safetyCircleService.addMemberByCode(currentPreview.connectionCode)
          : await safetyCircleService.requestToJoin(currentPreview.connectionCode);
        const successMessage = addMode
          ? `${result.fullName || currentPreview.fullName} was added to your Safety Circle.`
          : `Your request to join ${result.circleName || currentPreview.circleName} was sent for approval.`;
        success.textContent = successMessage;
        success.hidden = false;
        form.hidden = true;
        previewPanel.hidden = true;
        successActions.hidden = false;
        if (addMode) void loadOverview();
        else void loadMemberships();
        showFeedback(successMessage);
        successActions.querySelector("button").focus();
      } catch (requestError) {
        const messages = {
          401: addMode ? "Please sign in before adding a member." : "Please sign in before requesting to join.",
          404: addMode ? "This user is no longer available." : "This Circle is no longer available.",
        };
        showCodeError(requestError.status === 409
          ? requestError.message
          : messages[requestError.status] || "Could not send your request. Please try again.");
      } finally {
        sending = false;
        confirm.disabled = false;
        confirm.textContent = addMode ? "Add to my Safety Circle" : "Request to join";
      }
    });

    scan.addEventListener("click", async () => {
      validation.hidden = true;
      if (!("BarcodeDetector" in window) || !navigator.mediaDevices?.getUserMedia) {
        showCodeError("QR scanning is not supported by this browser. Enter the connection code instead.");
        return;
      }

      const scanner = document.createElement("dialog");
      scanner.className = "safety-circle__scanner";
      const scannerTitle = makeElement("h2", "", "Scan Profile QR");
      const video = document.createElement("video");
      video.autoplay = true;
      video.playsInline = true;
      video.setAttribute("aria-label", "QR scanner camera preview");
      const message = makeElement("p", "", addMode
        ? "Point the camera at the user's Profile QR."
        : "Point the camera at the Circle owner's Profile QR.");
      const close = makeElement("button", "safety-circle__button", "Cancel");
      close.type = "button";
      close.addEventListener("click", () => scanner.close());
      scanner.append(scannerTitle, video, message, close);
      document.body.append(scanner);

      let stream;
      let active = true;
      let frame = 0;
      const cleanup = () => {
        active = false;
        window.cancelAnimationFrame(frame);
        stream?.getTracks().forEach((track) => track.stop());
        scanner.remove();
        scan.focus();
      };
      scanner.addEventListener("close", cleanup, { once: true });
      scanner.showModal();

      try {
        stream = await navigator.mediaDevices.getUserMedia({
          video: { facingMode: { ideal: "environment" } },
          audio: false,
        });
        if (!active) {
          stream.getTracks().forEach((track) => track.stop());
          return;
        }
        video.srcObject = stream;
        await video.play();
        const detector = new window.BarcodeDetector({ formats: ["qr_code"] });
        const detect = async () => {
          if (!active) return;
          try {
            const codes = await detector.detect(video);
            const value = codes[0]?.rawValue?.trim();
            if (value && /^[A-Za-z0-9_-]{1,100}$/.test(value)) {
              codeInput.value = value;
              scanner.close();
              form.requestSubmit();
              return;
            }
          } catch {
            // A frame can be unavailable while the camera is warming up.
          }
          frame = window.requestAnimationFrame(detect);
        };
        frame = window.requestAnimationFrame(detect);
      } catch {
        scanner.close();
        showCodeError("Camera access is unavailable. Allow camera access or enter the code manually.");
      }
    });

    openDialog(dialog, trigger, heading);
    codeInput.focus();
  }

  function appendProfileFact(facts, label, value) {
    if (!value) return;
    facts.append(makeElement("dt", "", label), makeElement("dd", "", value));
  }

  function formatProfileDate(value) {
    const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(value || "");
    if (!match) return value;
    return new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3])).toLocaleDateString();
  }

  function appendBasicProfileFacts(facts, person) {
    appendProfileFact(facts, "Full name", person.fullName || "Not available");
    appendProfileFact(facts, "Account type", person.userType);
    appendProfileFact(facts, "Date of birth", formatProfileDate(person.dateOfBirth) || "Not provided");
    appendProfileFact(facts, "Phone number", person.phoneNumber || "Not provided");
    appendProfileFact(facts, "Gender", person.gender || "Not provided");
    appendProfileFact(facts, "Address", person.address || "Not provided");
  }

  function openOwnerDetail(person, trigger) {
    const dialog = createModal({ title: "Circle owner" });
    const content = dialog.querySelector(".modal__content");
    const facts = makeElement("dl", "safety-circle__detail-facts");
    appendBasicProfileFacts(facts, person);
    content.append(detailHeader(person, "You · Circle Owner"), facts, closeAction(dialog));
    openDialog(dialog, trigger, heading);
  }

  function openReadOnlyMemberProfile(member, trigger) {
    const dialog = createModal({ title: "Member profile" });
    const content = dialog.querySelector(".modal__content");
    content.append(detailHeader(member, "Safety Circle member"));
    const facts = makeElement("dl", "safety-circle__detail-facts");
    appendBasicProfileFacts(facts, member);
    appendProfileFact(facts, "Status", "Member");
    content.append(facts, closeAction(dialog));
    openDialog(dialog, trigger, heading);
  }

  function openMemberDetail(member, trigger) {
    const dialog = createModal({ title: "Member profile" });
    const content = dialog.querySelector(".modal__content");
    content.append(detailHeader(member, "Safety Circle member"));
    const facts = makeElement("dl", "safety-circle__detail-facts");
    appendBasicProfileFacts(facts, member);
    appendProfileFact(facts, "Display name", member.evocativeName?.trim());
    appendProfileFact(facts, "Status", member.status === "accepted" ? "Member" : "Join request pending");
    appendProfileFact(facts, "Location sharing consent", member.locationSharingConsent ? "On" : "Off");
    content.append(facts);
    if (member.status !== "accepted") {
      const validation = makeElement("p", "safety-circle__validation");
      validation.hidden = true;
      validation.setAttribute("role", "alert");
      const actions = closeAction(dialog);
      const approve = makeElement("button", "safety-circle__button safety-circle__button--primary", "Approve request");
      const decline = makeElement("button", "safety-circle__button safety-circle__button--danger", "Decline");
      approve.type = decline.type = "button";
      async function review(accept) {
        if (!await ensureManageAccess("review Safety Circle join requests")) return;
        approve.disabled = decline.disabled = true;
        validation.hidden = true;
        try {
          if (accept) {
            await safetyCircleService.approveJoinRequest(member.circleMemberId);
            members = members.map((item) => item.circleMemberId === member.circleMemberId
              ? { ...item, status: "accepted", locationSharingConsent: false } : item);
          } else {
            await safetyCircleService.declineJoinRequest(member.circleMemberId);
            members = members.filter((item) => item.circleMemberId !== member.circleMemberId);
          }
          render();
          dialog.close();
          showFeedback(accept ? `${member.fullName} joined your Safety Circle.` : `${member.fullName}'s request was declined.`);
        } catch (requestError) {
          validation.textContent = errorMessage(requestError);
          validation.hidden = false;
        } finally {
          approve.disabled = decline.disabled = false;
        }
      }
      approve.addEventListener("click", () => review(true));
      decline.addEventListener("click", () => review(false));
      actions.append(approve, decline);
      content.append(validation, actions);
      openDialog(dialog, trigger, heading);
      return;
    }

    const form = makeElement("form", "safety-circle__form");
    form.noValidate = true;
    const label = makeElement("label", "safety-circle__field-label", "Your name for this person");
    const input = document.createElement("input");
    input.type = "text";
    input.value = member.evocativeName?.trim() || "";
    input.maxLength = 50;
    input.autocomplete = "off";
    label.append(input);
    const helper = makeElement("p", "safety-circle__field-help", "Only you can see this name.");
    helper.id = `name-help-${Math.random().toString(36).slice(2)}`;
    const validation = makeElement("p", "safety-circle__validation");
    validation.id = `name-error-${Math.random().toString(36).slice(2)}`;
    validation.setAttribute("role", "alert");
    validation.hidden = true;
    input.setAttribute("aria-describedby", `${helper.id} ${validation.id}`);
    input.addEventListener("input", () => { validation.hidden = true; });
    const actions = closeAction(dialog);
    const close = actions.querySelector("button");
    const save = makeElement("button", "safety-circle__button safety-circle__button--primary", "Save name");
    save.type = "submit";
    const remove = makeElement("button", "safety-circle__button safety-circle__button--danger", "Remove member");
    remove.type = "button";
    remove.addEventListener("click", async () => {
      if (!await ensureManageAccess("remove Safety Circle members")) return;
      dialog.close();
      openRemove(member, trigger);
    });
    actions.append(save, remove);
    form.append(label, helper, validation, actions);
    content.append(form);

    let saving = false;
    dialog.addEventListener("cancel", (event) => { if (saving) event.preventDefault(); });
    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      if (saving) return;
      if (!await ensureManageAccess("rename Safety Circle members")) return;
      const newName = input.value.trim();
      if (!newName || newName.length > 50) {
        validation.textContent = "Enter a name between 1 and 50 characters.";
        validation.hidden = false;
        input.focus();
        return;
      }
      saving = true;
      save.disabled = true;
      close.disabled = true;
      remove.disabled = true;
      save.textContent = "Saving…";
      validation.hidden = true;
      try {
        await safetyCircleService.updateEvocativeName(member.circleMemberId, newName);
        members = members.map((item) => item.circleMemberId === member.circleMemberId
          ? { ...item, evocativeName: newName }
          : item);
        render();
        dialog.close();
        showFeedback("Name saved in your Safety Circle.");
      } catch (requestError) {
        validation.textContent = errorMessage(requestError);
        validation.hidden = false;
      } finally {
        saving = false;
        save.disabled = false;
        close.disabled = false;
        remove.disabled = false;
        save.textContent = "Save name";
      }
    });
    openDialog(dialog, trigger, heading);
    input.focus();
  }

  function openMoreMembers(hiddenMembers, trigger) {
    const dialog = createModal({ title: "More members" });
    const content = dialog.querySelector(".modal__content");
    const list = makeElement("div", "safety-circle__more-list");
    hiddenMembers.forEach((member) => {
      const item = makeElement("button", "safety-circle__more-item");
      item.type = "button";
      item.append(memberAvatar(member));
      const text = makeElement("span", "safety-circle__detail-heading");
      text.append(makeElement("strong", "safety-circle__name", safetyCircleService.getMemberDisplayName(member) || "Unnamed member"));
      if (member.status === "invited") {
        text.append(makeElement("span", "safety-circle__label", "Join request pending"));
      }
      item.append(text);
      item.addEventListener("click", () => { dialog.close(); openMemberDetail(member, trigger); });
      list.append(item);
    });
    content.append(list, closeAction(dialog));
    openDialog(dialog, trigger, heading);
  }

  function openRemove(member, trigger) {
    const dialog = createModal({ title: "Remove member" });
    const content = dialog.querySelector(".modal__content");
    content.append(makeElement("p", "", `Remove ${member.fullName} from your Safety Circle?`));
    const requestError = makeElement("p", "safety-circle__validation");
    requestError.setAttribute("role", "alert");
    requestError.hidden = true;
    const buttons = makeElement("div", "safety-circle__dialog-actions");
    const cancel = makeElement("button", "safety-circle__button", "Cancel");
    cancel.type = "button";
    cancel.addEventListener("click", () => dialog.close());
    const confirm = makeElement("button", "safety-circle__button safety-circle__button--danger-solid", "Remove member");
    confirm.type = "button";
    let deleting = false;
    dialog.addEventListener("cancel", (event) => { if (deleting) event.preventDefault(); });
    confirm.addEventListener("click", async () => {
      if (deleting) return;
      deleting = true;
      confirm.disabled = true;
      cancel.disabled = true;
      confirm.textContent = "Removing…";
      requestError.hidden = true;
      try {
        await safetyCircleService.deleteMember(member.circleMemberId);
        members = members.filter((item) => item.circleMemberId !== member.circleMemberId);
        render();
        dialog.close();
        showFeedback(`${member.fullName} was removed from your Safety Circle.`);
      } catch (error) {
        requestError.textContent = errorMessage(error);
        requestError.hidden = false;
      } finally {
        deleting = false;
        confirm.disabled = false;
        cancel.disabled = false;
        confirm.textContent = "Remove member";
      }
    });
    buttons.append(cancel, confirm);
    content.append(requestError, buttons);
    openDialog(dialog, trigger, heading);
    cancel.focus();
  }

  function renderMemberships(memberships) {
    const cards = memberships.map((membership) => {
      const card = makeElement("article", "safety-circle__joined-card");
      const ownerName = membership.ownerName || "Circle owner";
      const status = membership.status === "accepted" ? "Member" : "Waiting for approval";
      const header = makeElement("div", "safety-circle__joined-card-header");
      const toggle = makeElement("button", "safety-circle__joined-toggle");
      toggle.type = "button";
      const panelId = `joined-circle-${membership.circleId}`;
      toggle.setAttribute("aria-expanded", "false");
      toggle.setAttribute("aria-controls", panelId);
      const owner = makeElement("div", "safety-circle__joined-owner");
      owner.append(memberAvatar({
        fullName: ownerName,
        avatarUrl: membership.ownerAvatarUrl,
      }));
      const ownerText = makeElement("span", "safety-circle__joined-owner-text");
      ownerText.append(makeElement("strong", "", ownerName));
      ownerText.append(makeElement("span", "safety-circle__joined-status", status));
      owner.append(ownerText);
      const chevron = makeElement("span", "safety-circle__joined-chevron", "⌄");
      chevron.setAttribute("aria-hidden", "true");
      toggle.append(owner, chevron);
      header.append(toggle);

      const panel = makeElement("div", "safety-circle__joined-panel");
      panel.id = panelId;
      panel.hidden = true;
      toggle.addEventListener("click", () => {
        const expanded = toggle.getAttribute("aria-expanded") === "true";
        toggle.setAttribute("aria-expanded", String(!expanded));
        panel.hidden = expanded;
      });

      if (membership.status === "accepted") {
        const controls = makeElement("div", "safety-circle__joined-controls");
        const mapLabel = makeElement("label", "safety-circle__switch");
        const mapInput = document.createElement("input");
        mapInput.type = "checkbox";
        mapInput.setAttribute("role", "switch");
        mapInput.checked = isSafetyCircleVisible(session.userId, membership.circleId);
        mapLabel.append(mapInput, makeElement("span", "safety-circle__switch-track"),
          makeElement("span", "safety-circle__switch-text", "Show members on map"));
        mapInput.addEventListener("change", () => {
          setSafetyCircleVisible(session.userId, membership.circleId, mapInput.checked);
          showFeedback(mapInput.checked
            ? `${ownerName}'s circle will be shown on the map.`
            : `${ownerName}'s circle was hidden from the map.`);
        });

        const consentLabel = makeElement("label", "safety-circle__switch");
        const consentInput = document.createElement("input");
        consentInput.type = "checkbox";
        consentInput.setAttribute("role", "switch");
        consentInput.checked = membership.locationSharingConsent === true;
        consentInput.disabled = consentPending.has(membership.circleId);
        consentLabel.append(consentInput, makeElement("span", "safety-circle__switch-track"),
          makeElement("span", "safety-circle__switch-text", "Share my location"));
        consentInput.addEventListener("change", async () => {
          const consent = consentInput.checked;
          const previousConsent = membership.locationSharingConsent === true;
          if (consent && !await ensureManageAccess("enable Safety Circle location sharing")) {
            consentInput.checked = previousConsent;
            return;
          }
          consentInput.disabled = true;
          consentPending.add(membership.circleId);
          try {
            const result = await safetyCircleService.updateLocationConsent(membership.circleId, consent);
            membership.locationSharingConsent = result.locationSharingConsent;
            consentInput.checked = result.locationSharingConsent;
            showFeedback(result.locationSharingConsent
              ? "This circle may see your live location while you share."
              : "This circle can no longer see your live location.");
          } catch (error) {
            membership.locationSharingConsent = previousConsent;
            consentInput.checked = previousConsent;
            showFeedback(error?.message || "Could not update consent.", true);
          } finally {
            consentPending.delete(membership.circleId);
            consentInput.disabled = false;
            refreshShareControls();
          }
        });
        controls.append(mapLabel, consentLabel);
        header.append(controls);

        const members = makeElement("div", "safety-circle__joined-members");
        members.append(makeElement("strong", "", `${membership.members.length} ${membership.members.length === 1 ? "member" : "members"}`));
        const list = makeElement("ul", "");
        membership.members.forEach((member) => {
          const item = makeElement("li", "");
          const memberButton = makeElement("button", "safety-circle__joined-member-button");
          memberButton.type = "button";
          memberButton.append(memberAvatar(member), makeElement("span", "", member.fullName));
          memberButton.setAttribute("aria-label", `View ${member.fullName || "member"}'s profile`);
          memberButton.addEventListener("click", () => openReadOnlyMemberProfile(member, memberButton));
          item.append(memberButton);
          list.append(item);
        });
        members.append(list);
        panel.append(members);
      } else {
        panel.append(makeElement("p", "safety-circle__joined-note", "The owner needs to approve your request before you can see members."));
      }
      card.append(header, panel);
      return card;
    });
    membershipsList.replaceChildren(...cards);
    refreshShareControls();
    membershipsEmpty.hidden = memberships.length !== 0;
  }

  async function loadMemberships() {
    if (membershipsAreLoading) return;
    membershipsAreLoading = true;
    membershipsLoading.hidden = false;
    membershipsError.hidden = true;
    try {
      renderMemberships(await safetyCircleService.getMemberships());
    } catch {
      membershipsList.replaceChildren();
      membershipsEmpty.hidden = true;
      membershipsError.hidden = false;
    } finally {
      membershipsLoading.hidden = true;
      membershipsAreLoading = false;
      if (membershipsRefreshPending) {
        membershipsRefreshPending = false;
        void loadMemberships();
      }
    }
  }

  function syncSafetyCircleFromNotification(event) {
    const notificationType = event?.detail?.notificationType;
    if (notificationType && !notificationType.startsWith("safety_circle_")) return;
    if (isLoading) overviewRefreshPending = true;
    else void loadOverview();
    if (membershipsAreLoading) membershipsRefreshPending = true;
    else void loadMemberships();
  }

  async function loadOverview() {
    if (isLoading) return;
    isLoading = true;
    setLoading(loading, true);
    scene.setAttribute("aria-busy", "true");
    error.hidden = true;
    showFeedback("");
    try {
      const result = await safetyCircleService.getOverview();
      owner = result.owner;
      members = result.members;
      ownCircleId = result.circleId;
      ownerMapToggle.checked = isSafetyCircleVisible(session.userId, result.circleId);
      render();
      addShareControl(ownerLiveControl, result.circleId);
      void syncOwnLocations();
      const requestId = new URLSearchParams(window.location.search).get("requestId");
      const requestedMember = members.find((member) => member.circleMemberId === requestId);
      if (requestedMember?.status === "invited") {
        openMemberDetail(requestedMember, addMember);
      }
    } catch (requestError) {
      people.replaceChildren();
      layout.hidden = true;
      errorText.textContent = errorMessage(requestError);
      error.hidden = false;
      retry.hidden = requestError?.status === 401 || requestError?.status === 403;
      signIn.hidden = requestError?.status !== 401;
    } finally {
      isLoading = false;
      setLoading(loading, false);
      scene.setAttribute("aria-busy", "false");
      if (overviewRefreshPending) {
        overviewRefreshPending = false;
        void loadOverview();
      }
    }
  }

  retry.addEventListener("click", loadOverview);
  membershipsRetry.addEventListener("click", loadMemberships);
  addMember.addEventListener("click", async () => {
    if (await ensureManageAccess("add Safety Circle members")) {
      openCircleCodeDialog("add", addMember);
    }
  });
  joinCircle.addEventListener("click", async () => {
    if (await ensureManageAccess("request to join a Safety Circle")) {
      openCircleCodeDialog("join", joinCircle);
    }
  });
  compactOrbit.addEventListener("change", () => { if (owner) render(); });
  document.addEventListener("sos:location-sync", syncOwnLocations);
  document.addEventListener("sos:my-location-status", (event) => {
    ownLiveStatus = event.detail;
    refreshShareControls();
  });
  document.addEventListener("sos:my-location-error", (event) => {
    showFeedback(event.detail?.message || "Could not share location.", true);
  });
  document.addEventListener("sos:location-access-revoked", (event) => {
    void loadMemberships();
  });
  document.addEventListener("sos:notification-received", syncSafetyCircleFromNotification);
  document.addEventListener("sos:notification-sync", syncSafetyCircleFromNotification);
  document.addEventListener("sos:credibility-changed", () => {
    void loadManageAccess();
  });
  loadOverview();
  void loadMemberships();
}
