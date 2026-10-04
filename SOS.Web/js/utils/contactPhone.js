export function normalizeContactPhone(value) {
  if (!value?.trim()) return null;
  const phone = value.trim();
  return /^0(?:3[2-9]|5[25689]|7[06789]|8[1-9]|9[0-9])[0-9]{7}$/.test(phone)
    ? phone : null;
}
