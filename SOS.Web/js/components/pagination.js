export function createPagination({ page = 1, totalPages = 1 } = {}) {
  const element = document.createElement("nav");
  element.className = "pagination";
  element.setAttribute("aria-label", "Pagination");
  element.textContent = `Page ${page} of ${totalPages}`;
  return element;
}
