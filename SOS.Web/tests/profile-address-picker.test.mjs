// @vitest-environment jsdom
import { afterEach, expect, test } from "vitest";
import { matchAddressOption, mountProfileAddressPicker } from "../js/components/profileAddressPicker.js";

const catalog = [{ name: "Vĩnh Long", wards: ["Trà Ôn", "Long Hồ"] }, { name: "Hà Nội", wards: ["Hoàn Kiếm"] }];
afterEach(() => document.body.replaceChildren());
async function mount(load = async () => catalog) {
  document.body.innerHTML = `<div id="picker"><input data-address-province><input data-address-ward>
    <datalist data-address-provinces></datalist><datalist data-address-wards></datalist>
    <p data-address-feedback></p><button data-address-retry></button></div>`;
  const root = document.querySelector("#picker");
  const picker = mountProfileAddressPicker(root, load);
  await picker.loading;
  return { root, picker, province: root.querySelector("[data-address-province]"), ward: root.querySelector("[data-address-ward]") };
}
function type(input, value) {
  input.value = value;
  input.dispatchEvent(new Event("input"));
}

test("ward is disabled until an exact province match; exact typing is sufficient without a click", async () => {
  const { picker, province, ward } = await mount();
  expect(ward.disabled).toBe(true);
  type(province, "vinh");
  expect(ward.disabled).toBe(true);
  expect(() => picker.getUpdateFields()).toThrow("province/city first");
  type(province, "vinh long");
  expect(ward.disabled).toBe(false);
  type(ward, "tra on");
  expect(picker.getUpdateFields()).toEqual({ address: "Vĩnh Long - Trà Ôn", clearAddress: "false" });
});

test("changing province clears the ward and rejects a cross-province ward", async () => {
  const { picker, province, ward } = await mount();
  picker.reset("Vĩnh Long - Trà Ôn");
  type(province, "Hà Nội");
  expect(ward.value).toBe("");
  type(ward, "Trà Ôn");
  expect(() => picker.getUpdateFields()).toThrow("ward/commune");
  type(ward, "Hoàn Kiếm");
  expect(picker.getUpdateFields().address).toBe("Hà Nội - Hoàn Kiếm");
});

test("a legacy or empty address requires province and ward selection", async () => {
  const { root, picker } = await mount();
  picker.reset("Old street address");
  expect(() => picker.getUpdateFields()).toThrow("province/city first");
  expect(root.textContent).toContain("Old street address");
  expect(root.querySelector("[data-address-clear]")).toBeNull();
});

test("a load failure prevents saving until required address options are available", async () => {
  const { picker, province, root } = await mount(async () => { throw new Error("Offline"); });
  picker.reset("Old address");
  expect(province.disabled).toBe(true);
  expect(() => picker.getUpdateFields()).toThrow("Load address options");
  expect(root.querySelector("[data-address-retry]").hidden).toBe(false);
});

test("accent-insensitive matching rejects ambiguity instead of choosing an arbitrary ward", () => {
  expect(matchAddressOption(["Hòa", "Hóa"], "hoa")).toBeNull();
  expect(matchAddressOption(["Hòa", "Hóa"], "HÒA")).toBe("Hòa");
});

test.each([404, 401, 403, 500])("a failed address request exposes HTTP %s without leaking server details", async status => {
  const { root, province } = await mount(async () => {
    throw Object.assign(new Error("private server details"), { status });
  });
  expect(root.querySelector("[data-address-feedback]").textContent).toContain(`HTTP ${status}`);
  expect(root.textContent).not.toContain("private server details");
  expect(province.disabled).toBe(true);
});
