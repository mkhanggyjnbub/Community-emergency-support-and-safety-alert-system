export function normalizeContactPhone(value) {
  if (!value?.trim()) return null;
  let phone = value.trim().replace(/[\s().-]/g, "");
  if (phone.startsWith("00")) phone = `+${phone.slice(2)}`;
  else if (/^0[35789][0-9]{8}$/.test(phone)) phone = `+84${phone.slice(1)}`;
  else if (/^84[35789][0-9]{8}$/.test(phone)) phone = `+${phone}`;
  return /^\+[1-9][0-9]{7,14}$/.test(phone) ? phone : null;
}
