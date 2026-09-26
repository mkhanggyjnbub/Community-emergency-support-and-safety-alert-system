export const validator = {
  isRequired: (value) => String(value ?? "").trim().length > 0,
  isEmail: (value) => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(String(value ?? "")),
};
