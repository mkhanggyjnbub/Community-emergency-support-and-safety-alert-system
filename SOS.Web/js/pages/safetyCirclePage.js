import { safetyCircleService } from "../services/safetyCircleService.js";
import { createModal } from "../components/modal.js";
import { setLoading } from "../components/loading.js";
import { qrcode } from "../vendor/qrcode.mjs";
import { liveLocationSharingService } from "../services/liveLocationSharingService.js";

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
  const circleName = root.querySelector("[data-circle-name]");
  const centerCount = root.querySelector("[data-center-count]");
  const sharingSummary = root.querySelector("[data-sharing-summary]");
  const count = root.querySelector("[data-member-count]");
  const membersTotal = root.querySelector("[data-members-total]");
  const sharingCount = root.querySelector("[data-sharing-count]");
  const overviewName = root.querySelector("[data-overview-name]");
  const feedback = root.querySelector("[data-feedback]");
  const heading = root.querySelector("#safety-circle-title");
  const addMember = root.querySelector("[data-add-member]");
  const membershipsList = root.querySelector("[data-memberships-list]");
  const membershipsLoading = root.querySelector("[data-memberships-loading]");
  const membershipsError = root.querySelector("[data-memberships-error]");
  const membershipsEmpty = root.querySelector("[data-memberships-empty]");
  const membershipsRefresh = root.querySelector("[data-memberships-refresh]");
  const membershipsRetry = root.querySelector("[data-memberships-retry]");
  const ownerLiveControl = root.querySelector("[data-owner-live-control]");
  heading.tabIndex = -1;
  let owner = null;
  let ownerCode = "";
  let members = [];
  let isLoading = false;
  let ownLiveStatus = liveLocationSharingService.getStatus();
  const shareControls = new Map();
  let freshnessTimer = null;
  const consentPending = new Set();
  const shareBusy = new Set();
  const compactOrbit = window.matchMedia("(max-width: 22rem)");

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
          ? `🟢 Sharing live · Last update ${new Date(state.lastCapturedAt).toLocaleTimeString()}`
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
    sharingSummary.textContent = `${stats.sharingConsentCount} ${stats.sharingConsentCount === 1 ? "member" : "members"} with location sharing consent`;
    layout.hidden = false;

    const ownerButton = makeElement("button", "safety-circle__person safety-circle__person--owner");
    ownerButton.type = "button";
    ownerButton.append(memberAvatar(owner));
    const crown = makeElement("span", "safety-circle__owner-crown", "👑");
    crown.setAttribute("aria-hidden", "true");
    ownerButton.append(crown);
    ownerButton.append(makeElement("strong", "safety-circle__name", owner.fullName || "Circle owner"));
    ownerButton.append(makeElement("span", "safety-circle__label", "You · Circle Owner"));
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
    element.style.left = `${(50 + 34 * Math.cos(radians)).toFixed(2)}%`;
    const radiusY = compactOrbit.matches ? 36 : 34;
    element.style.top = `${(53 + radiusY * Math.sin(radians)).toFixed(2)}%`;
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

  function openOwnerDetail(person, trigger) {
    const dialog = createModal({ title: "Circle owner" });
    const content = dialog.querySelector(".modal__content");
    content.append(detailHeader(person, "You · Circle Owner"), closeAction(dialog));
    openDialog(dialog, trigger, heading);
  }

  function openAddMember(trigger) {
    const dialog = createModal({ title: "Add a member" });
    const content = dialog.querySelector(".modal__content");
    content.append(makeElement("p", "safety-circle__dialog-member", "Invite someone you trust to join your Safety Circle."));
    const qr = makeElement("img", "safety-circle__qr");
    qr.alt = "Personal connection QR code";
    qr.hidden = true;
    const qrStatus = makeElement("p", "safety-circle__qr-status", "Generating QR code…");
    qrStatus.setAttribute("role", "status");
    const scanLabel = makeElement("p", "safety-circle__scan-label", "Scan to request to join");
    const divider = makeElement("div", "safety-circle__invite-divider", "OR");
    const codeLabel = makeElement("p", "safety-circle__code-label", "Safety Circle Code");
    const codeRow = makeElement("div", "safety-circle__code-row");
    const code = makeElement("strong", "safety-circle__invite-code", ownerCode);
    const copy = makeElement("button", "safety-circle__button", "Copy");
    copy.type = "button";
    const copyStatus = makeElement("p", "safety-circle__field-help");
    copyStatus.setAttribute("role", "status");
    copy.addEventListener("click", async () => {
      try {
        await navigator.clipboard.writeText(ownerCode);
        copy.textContent = "Copied";
      } catch {
        copyStatus.textContent = "Select and copy the code manually.";
      }
    });
    codeRow.append(code, copy);
    const trustNote = makeElement("p", "safety-circle__field-help safety-circle__trust-note", "Only share this with people you trust.");
    const actions = makeElement("div", "safety-circle__dialog-actions");
    const done = makeElement("button", "safety-circle__button", "Done");
    done.type = "button";
    done.addEventListener("click", () => dialog.close());
    actions.append(done);
    content.append(qr, qrStatus, scanLabel, divider, codeLabel, codeRow, copyStatus, trustNote, actions);
    openDialog(dialog, trigger, heading);
    qr.addEventListener("load", () => {
      qr.hidden = false;
      qrStatus.hidden = true;
    });
    qr.addEventListener("error", () => {
      qr.hidden = true;
      qr.removeAttribute("src");
      qrStatus.textContent = "QR unavailable. Share the code below instead.";
    });
    try {
      if (!ownerCode) throw new Error("Missing connection code.");
      const personalQr = qrcode(0, "M");
      personalQr.addData(ownerCode);
      personalQr.make();
      qr.src = personalQr.createDataURL(6, 24);
    } catch {
      qrStatus.textContent = "QR unavailable. Share the code below instead.";
    }
  }

  function openMemberDetail(member, trigger) {
    const dialog = createModal({ title: "Member details" });
    const content = dialog.querySelector(".modal__content");
    content.append(detailHeader(member, "Real account name"));
    const facts = makeElement("dl", "safety-circle__detail-facts");
    facts.append(makeElement("dt", "", "Status"), makeElement("dd", "", member.status === "accepted" ? "Member" : "Join request pending"));
    facts.append(makeElement("dt", "", "Location sharing consent"), makeElement("dd", "", member.locationSharingConsent ? "On" : "Off"));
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
    remove.addEventListener("click", () => { dialog.close(); openRemove(member, trigger); });
    actions.append(save, remove);
    form.append(label, helper, validation, actions);
    content.append(form);

    let saving = false;
    dialog.addEventListener("cancel", (event) => { if (saving) event.preventDefault(); });
    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      if (saving) return;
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
      const status = membership.status === "accepted" ? "Member" : "Waiting for approval";
      const title = makeElement("h3", "", membership.circleName);
      const badge = makeElement("span", "safety-circle__joined-status", status);
      const owner = makeElement("div", "safety-circle__joined-owner");
      owner.append(memberAvatar({
        fullName: membership.ownerName,
        avatarUrl: membership.ownerAvatarUrl,
      }));
      owner.append(makeElement("span", "", `Owned by ${membership.ownerName}`));
      card.append(title, badge, owner);

      if (membership.status === "accepted") {
        const consentLabel = makeElement("label", "safety-circle__consent-label", "Share location with this circle");
        const consentInput = document.createElement("input");
        consentInput.type = "checkbox";
        consentInput.checked = membership.locationSharingConsent === true;
        consentInput.disabled = consentPending.has(membership.circleId);
        consentInput.addEventListener("change", async () => {
          const consent = consentInput.checked;
          const previousConsent = membership.locationSharingConsent === true;
          consentInput.disabled = true;
          consentPending.add(membership.circleId);
          try {
            const result = await safetyCircleService.updateLocationConsent(membership.circleId, consent);
            membership.locationSharingConsent = result.locationSharingConsent;
            renderMemberships(memberships);
            showFeedback(result.locationSharingConsent
              ? "This circle may see your live location while you share."
              : "This circle can no longer see your live location.");
          } catch (error) {
            membership.locationSharingConsent = previousConsent;
            consentInput.checked = previousConsent;
            renderMemberships(memberships);
            showFeedback(error?.message || "Could not update consent.", true);
          } finally {
            consentPending.delete(membership.circleId);
            refreshShareControls();
          }
        });
        consentLabel.prepend(consentInput);
        card.append(consentLabel);
        const members = makeElement("div", "safety-circle__joined-members");
        members.append(makeElement("strong", "", `${membership.members.length} ${membership.members.length === 1 ? "member" : "members"}`));
        const list = makeElement("ul", "");
        membership.members.forEach((member) => {
          const item = makeElement("li", "");
          item.append(memberAvatar(member), makeElement("span", "", member.fullName));
          list.append(item);
        });
        members.append(list);
        card.append(members);
      } else {
        card.append(makeElement("p", "safety-circle__joined-note", "The owner needs to approve your request before you can see members."));
      }
      return card;
    });
    membershipsList.replaceChildren(...cards);
    refreshShareControls();
    membershipsEmpty.hidden = memberships.length !== 0;
  }

  async function loadMemberships() {
    if (membershipsRefresh.disabled) return;
    membershipsRefresh.disabled = true;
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
      membershipsRefresh.disabled = false;
    }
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
      ownerCode = result.owner.connectionCode;
      members = result.members;
      circleName.textContent = result.circleName || "Safety Circle";
      overviewName.textContent = result.circleName || "Safety Circle";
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
    }
  }

  retry.addEventListener("click", loadOverview);
  membershipsRefresh.addEventListener("click", loadMemberships);
  membershipsRetry.addEventListener("click", loadMemberships);
  addMember.addEventListener("click", () => openAddMember(addMember));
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
  loadOverview();
  void loadMemberships();
}
