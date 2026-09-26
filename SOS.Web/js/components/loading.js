export function setLoading(element, isLoading) {
  element.hidden = !isLoading;
  element.setAttribute("aria-busy", String(isLoading));
}
