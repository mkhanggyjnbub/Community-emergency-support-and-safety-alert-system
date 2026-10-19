/** Local fallback: the same identity colours as the rest of the account UI. */
export function avatarDataUrl(fullName = "") {
  const initials = String(fullName).trim().split(/\s+/).filter(Boolean).slice(-2)
    .map((word) => Array.from(word)[0].toUpperCase()).join("") || "?";
  const text = initials.replace(/[&<>"']/g, (character) => ({
    "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&apos;",
  })[character]);
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128"><rect width="128" height="128" rx="64" fill="#e6edda"/><text x="64" y="66" dy=".35em" text-anchor="middle" font-family="sans-serif" font-size="40" font-weight="600" fill="#2f3a1d">${text}</text></svg>`;
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
}
