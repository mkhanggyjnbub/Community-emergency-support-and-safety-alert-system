import { safetyCircleService } from "../services/safetyCircleService.js";
import { createModal } from "../components/modal.js";
import { setLoading } from "../components/loading.js";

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
    (trigger?.isConnected ? trigger : fallbackFocus)?.focus();
  }, { once: true });
  dialog.showModal();
}

export function mountSafetyCircle(root) {
  const loading = root.querySelector("[data-loading]");
  const error = root.querySelector("[data-error]");
  const errorText = root.querySelector("[data-error-message]");
  const retry = root.querySelector("[data-retry]");
  const signIn = root.querySelector("[data-sign-in]");
  const empty = root.querySelector("[data-empty]");
  const grid = root.querySelector("[data-members]");
  const count = root.querySelector("[data-member-count]");
  const feedback = root.querySelector("[data-feedback]");
  const heading = root.querySelector("#safety-circle-title");
  heading.tabIndex = -1;
  let members = [];
  let isLoading = false;

  function showFeedback(message, isError = false) {
    feedback.textContent = message;
    feedback.hidden = !message;
    feedback.setAttribute("role", isError ? "alert" : "status");
    feedback.classList.toggle("safety-circle__feedback--error", isError);
  }

  function render() {
    grid.replaceChildren();
    count.textContent = `${members.length} ${members.length === 1 ? "person" : "people"}`;
    count.hidden = members.length === 0;
    empty.hidden = members.length !== 0;

    for (const member of members) {
      const card = makeElement("article", "safety-circle__member");
      card.append(memberAvatar(member));

      const details = makeElement("div", "safety-circle__details");
      details.append(makeElement("h2", "safety-circle__name", member.fullName || "Unnamed member"));
      if (member.evocativeName) {
        details.append(makeElement("p", "safety-circle__label", member.evocativeName));
      }
      const status = makeElement("span", "safety-circle__badge", member.status);
      if (member.status === "accepted") {
        status.classList.add("safety-circle__badge--accepted");
        status.textContent = "Member";
      } else if (member.status === "invited") {
        status.classList.add("safety-circle__badge--invited");
        status.textContent = "Invitation pending";
      }
      details.append(status);
      card.append(details);

      if (member.status === "accepted") {
        const actions = makeElement("div", "safety-circle__actions");
        const edit = makeElement("button", "safety-circle__button", "Edit name");
        edit.type = "button";
        edit.setAttribute("aria-label", `Edit name for ${member.fullName}`);
        edit.addEventListener("click", () => openEdit(member, edit));
        const remove = makeElement("button", "safety-circle__button safety-circle__button--danger", "Remove");
        remove.type = "button";
        remove.setAttribute("aria-label", `Remove ${member.fullName} from your Safety Circle`);
        remove.addEventListener("click", () => openRemove(member, remove));
        actions.append(edit, remove);
        card.append(actions);
      }
      grid.append(card);
    }
  }

  function openEdit(member, trigger) {
    const dialog = createModal({ title: "Edit name" });
    const content = dialog.querySelector(".modal__content");
    content.append(makeElement("p", "safety-circle__dialog-member", member.fullName));
    const form = makeElement("form", "safety-circle__form");
    form.noValidate = true;
    const label = makeElement("label", "safety-circle__field-label", "Name in your circle");
    const input = document.createElement("input");
    input.type = "text";
    input.value = member.evocativeName || "";
    input.maxLength = 50;
    input.autocomplete = "off";
    label.append(input);
    const validation = makeElement("p", "safety-circle__validation");
    validation.id = `name-error-${Math.random().toString(36).slice(2)}`;
    validation.setAttribute("role", "alert");
    validation.hidden = true;
    input.setAttribute("aria-describedby", validation.id);
    input.addEventListener("input", () => { validation.hidden = true; });
    const buttons = makeElement("div", "safety-circle__dialog-actions");
    const cancel = makeElement("button", "safety-circle__button", "Cancel");
    cancel.type = "button";
    cancel.addEventListener("click", () => dialog.close());
    const save = makeElement("button", "safety-circle__button safety-circle__button--primary", "Save");
    save.type = "submit";
    buttons.append(cancel, save);
    form.append(label, validation, buttons);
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
      cancel.disabled = true;
      save.textContent = "Saving…";
      validation.hidden = true;
      try {
        await safetyCircleService.updateEvocativeName(member.circleMemberId, newName);
        members = members.map((item) => item.circleMemberId === member.circleMemberId
          ? { ...item, evocativeName: newName }
          : item);
        render();
        dialog.close();
        showFeedback(`Name updated for ${member.fullName}.`);
      } catch (requestError) {
        validation.textContent = errorMessage(requestError);
        validation.hidden = false;
      } finally {
        saving = false;
        save.disabled = false;
        cancel.disabled = false;
        save.textContent = "Save";
      }
    });
    openDialog(dialog, trigger, heading);
    input.focus();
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

  async function loadMembers() {
    if (isLoading) return;
    isLoading = true;
    setLoading(loading, true);
    grid.setAttribute("aria-busy", "true");
    error.hidden = true;
    empty.hidden = true;
    showFeedback("");
    try {
      const result = await safetyCircleService.getMembers();
      if (!Array.isArray(result)) throw new Error("Unexpected Safety Circle response.");
      members = result;
      render();
    } catch (requestError) {
      grid.replaceChildren();
      count.hidden = true;
      errorText.textContent = errorMessage(requestError);
      error.hidden = false;
      retry.hidden = requestError?.status === 401 || requestError?.status === 403;
      signIn.hidden = requestError?.status !== 401;
    } finally {
      isLoading = false;
      setLoading(loading, false);
      grid.setAttribute("aria-busy", "false");
    }
  }

  retry.addEventListener("click", loadMembers);
  loadMembers();
}
