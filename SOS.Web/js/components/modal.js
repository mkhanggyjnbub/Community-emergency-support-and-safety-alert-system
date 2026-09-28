export function createModal({ title = "", content = "" } = {}) {
  const element = document.createElement("dialog");
  element.className = "modal";
  element.innerHTML = `<h2></h2><div class="modal__content"></div>`;
  const heading = element.querySelector("h2");
  heading.id = `modal-title-${Math.random().toString(36).slice(2)}`;
  heading.textContent = title;
  element.setAttribute("aria-labelledby", heading.id);
  element.querySelector(".modal__content").textContent = content;
  return element;
}
