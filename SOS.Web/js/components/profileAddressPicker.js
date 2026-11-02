function fold(value) {
  return value.trim().toLocaleLowerCase("vi").normalize("NFD").replace(/[\u0300-\u036f]/g, "").replace(/đ/g, "d");
}

export function matchAddressOption(options, text) {
  const exact = options.find(value => value.normalize("NFC").toLocaleLowerCase("vi") === text.trim().normalize("NFC").toLocaleLowerCase("vi"));
  if (exact) return exact;
  const matches = options.filter(value => fold(value) === fold(text));
  return matches.length === 1 ? matches[0] : null;
}

export function mountProfileAddressPicker(root, loadOptions) {
  const province = root.querySelector("[data-address-province]");
  const ward = root.querySelector("[data-address-ward]");
  const provinceList = root.querySelector("[data-address-provinces]");
  const wardList = root.querySelector("[data-address-wards]");
  const feedback = root.querySelector("[data-address-feedback]");
  const retry = root.querySelector("[data-address-retry]");
  let catalog = [];
  let ready = false;
  let changed = false;
  let initial = "";
  let selectedProvince = null;

  function suggestions(list, values, query) {
    list.replaceChildren(...values.filter(value => fold(value).includes(fold(query))).map(value => {
      const option = document.createElement("option");
      option.value = value;
      return option;
    }));
  }
  function currentProvince() {
    const name = matchAddressOption(catalog.map(item => item.name), province.value);
    return catalog.find(item => item.name === name);
  }
  function refresh() {
    const current = currentProvince();
    province.disabled = !ready;
    ward.disabled = !ready || !current;
    ward.placeholder = current ? "Search or select a ward/commune" : "Select a province/city first";
    suggestions(provinceList, catalog.map(item => item.name), province.value);
    suggestions(wardList, current?.wards || [], ward.value);
    province.setCustomValidity("");
    ward.setCustomValidity("");
  }
  function reset(value = "") {
    initial = value;
    changed = false;
    province.value = ""; ward.value = "";
    const split = value.indexOf(" - ");
    if (ready && split > 0) {
      const name = matchAddressOption(catalog.map(item => item.name), value.slice(0, split));
      const item = catalog.find(p => p.name === name);
      const wardName = matchAddressOption(item?.wards || [], value.slice(split + 3));
      if (item && wardName) { province.value = item.name; ward.value = wardName; }
    }
    selectedProvince = currentProvince()?.name || null;
    if (ready) feedback.textContent = initial && !province.value
      ? `Current address: ${initial}. Select a province and ward to complete your profile.` : "Select a province/city first, then a ward/commune.";
    refresh();
  }
  province.addEventListener("input", () => {
    changed = true;
    const next = currentProvince()?.name || null;
    if (next !== selectedProvince) ward.value = "";
    selectedProvince = next;
    refresh();
  });
  ward.addEventListener("input", () => { changed = true; refresh(); });
  async function load() {
    ready = false;
    refresh(); retry.hidden = true;
    feedback.textContent = "Loading address options…";
    try {
      catalog = await loadOptions();
      ready = true;
      if (!changed) reset(initial);
      else { refresh(); feedback.textContent = "Select a province/city first, then a ward/commune."; }
    } catch (error) {
      const status = Number(error?.status);
      let detail;
      if (status === 404) detail = "The address API was not found (HTTP 404). Update the backend and check the API URL.";
      else if (status === 401) detail = "Your session has expired (HTTP 401). Please sign in again.";
      else if (status === 403) detail = "Address access was denied (HTTP 403). Please contact an administrator.";
      else if (status >= 500) detail = `The address API failed (HTTP ${status}). Check the backend logs and retry.`;
      else if (status >= 400) detail = `The address request failed (HTTP ${status}). Retry before saving your profile.`;
      else detail = "Check the API connection and refresh this page, then retry before saving your profile.";
      feedback.textContent = `Could not load address options. ${detail}`;
      retry.hidden = false;
    }
  }
  retry.addEventListener("click", load);
  const loading = load();
  return {
    loading, reset,
    getUpdateFields() {
      if (!ready) throw new Error("Load address options before saving your profile.");
      const current = currentProvince();
      if (!current) {
        province.setCustomValidity("Select a valid province/city from the list."); province.reportValidity();
        throw new Error("Select a valid province/city first.");
      }
      const name = matchAddressOption(current.wards, ward.value);
      if (!name) {
        ward.setCustomValidity("Select a ward/commune belonging to the selected province."); ward.reportValidity();
        throw new Error("Select a valid ward/commune for this province.");
      }
      province.value = current.name; ward.value = name;
      return { address: `${current.name} - ${name}`, clearAddress: "false" };
    },
  };
}
