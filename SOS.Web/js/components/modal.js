export function createModal({ title = "", content = "" } = {}) {
  const element = document.createElement("dialog");
  element.className = "modal";
  element.innerHTML = `<h2></h2><div class="modal__content"></div>`;
  element.querySelector("h2").textContent = title;
  element.querySelector(".modal__content").textContent = content;
  return element;
}
