const templateUrl = new URL("../../components/layout/navbar.html", import.meta.url);
const webRoot = new URL("../../", import.meta.url);

export async function mountNavbar(element, session) {
  const response = await fetch(templateUrl);
  element.innerHTML = await response.text();
  element.querySelectorAll('a[href^="/"]').forEach((link) => {
    link.href = new URL(link.getAttribute("href").slice(1), webRoot).href;
  });
  element.querySelector("[data-avatar]").textContent = session?.role?.charAt(0) || "U";
  if (!session) {
    element.querySelector("[data-notification-link]").hidden = true;
    element.querySelector("[data-avatar]").hidden = true;
  }
}
