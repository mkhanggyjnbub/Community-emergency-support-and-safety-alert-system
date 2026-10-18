export const validator = {
  isRequired: (value) => String(value ?? "").trim().length > 0,
  isEmail: (value) => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(String(value ?? "")),
  isPhone: (value) => /^\+?[0-9][0-9 ]{7,18}[0-9]$/.test(String(value ?? "").trim()),
  // Mirrors the backend RegisterRequestValidator so users get early feedback; the backend still decides.
  passwordRules: (value) => {
    const text = String(value ?? "");
    return {
      length: text.length >= 8,
      case: /[a-z]/.test(text) && /[A-Z]/.test(text),
      number: /\d/.test(text),
      special: /[!@#$%^&*)(+=._-]/.test(text),
    };
  },
  isStrongPassword: (value) => Object.values(validator.passwordRules(value)).every(Boolean),
};
