const templateUrl = new URL("../../components/layout/navbar.html", import.meta.url);

export async function mountNavbar(element) {
  const response = await fetch(templateUrl);
  element.innerHTML = await response.text();
}
