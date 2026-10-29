import { createModal } from "./modal.js";

export function confirmLogout() {
  const previousFocus = document.activeElement;
  const dialog = createModal({
    title: "Log out?",
    content: "Are you sure you want to log out of your account?",
  });
  dialog.classList.add("logout-confirmation");
  const actions = document.createElement("div");
  actions.className = "logout-confirmation__actions";
  for (const [label, value] of [["Cancel", "cancel"], ["Log out", "confirm"]]) {
    const button = document.createElement("button");
    button.type = "button";
    button.textContent = label;
    button.dataset.action = value;
    button.addEventListener("click", () => dialog.close(value));
    actions.append(button);
  }
  dialog.append(actions);
  document.body.append(dialog);
  return new Promise((resolve) => {
    dialog.addEventListener("close", () => {
      const confirmed = dialog.returnValue === "confirm";
      dialog.remove();
      previousFocus?.focus();
      resolve(confirmed);
    }, { once: true });
    dialog.showModal();
    actions.querySelector("button").focus();
  });
}
