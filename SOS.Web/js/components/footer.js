const templateUrl = new URL("../../components/layout/footer.html", import.meta.url);
const webRoot = new URL("../../", import.meta.url);

export async function mountFooter(element, session = null) {
  const response = await fetch(templateUrl);
  if (!response.ok) throw new Error(`Could not load shared footer (${response.status}).`);
  element.innerHTML = await response.text();
  element.querySelectorAll('a[href^="/"]').forEach((link) => {
    link.href = new URL(link.getAttribute("href").slice(1), webRoot).href;
  });
  element.querySelectorAll('img[src^="/"]').forEach((image) => {
    image.src = new URL(image.getAttribute("src").slice(1), webRoot).href;
  });
  element.querySelector("[data-footer-year]").textContent = String(new Date().getFullYear());

  const isUser = ["Customer", "Supporter"].includes(session?.role);
  const isStaff = session?.loginType === "STAFF";
  if (!isUser) element.querySelectorAll("[data-user-only]").forEach((link) => link.remove());
  if (isStaff) {
    const staffEntry = element.querySelector("[data-staff-entry]");
    staffEntry.textContent = "Staff Area ↗";
    staffEntry.href = new URL("pages/dashboard/dashboard.html", webRoot).href;
  }
  if (isUser) element.querySelector("[data-staff-entry]")?.remove();

  const topLink = element.querySelector("[data-back-to-top]");
  if (!document.getElementById("top")) document.body.id = "top";
  topLink.href = "#top";
}
