export function createPagination({ page = 1, totalPages = 1, onPageChange } = {}) {
  const element = document.createElement("nav");
  element.className = "pagination";
  element.setAttribute("aria-label", "Pagination");

  const previous = document.createElement("button");
  previous.type = "button";
  previous.textContent = "Previous";
  previous.disabled = page <= 1;
  previous.addEventListener("click", () => onPageChange?.(page - 1));

  const status = document.createElement("span");
  status.textContent = `Page ${page} of ${totalPages}`;

  const next = document.createElement("button");
  next.type = "button";
  next.textContent = "Next";
  next.disabled = page >= totalPages;
  next.addEventListener("click", () => onPageChange?.(page + 1));

  element.append(previous, status, next);
  return element;
}
