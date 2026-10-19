// The development static server drops query strings when redirecting .html URLs.
// Fragments survive that redirect and also work on static hosts that require .html.
export function accountPageLink(page, parameters = {}) {
  const fragment = new URLSearchParams(parameters).toString();
  return `${page}.html${fragment ? `#${fragment}` : ''}`;
}

export function accountPageParameters(location) {
  const parameters = new URLSearchParams((location.hash ?? '').replace(/^#\??/, ''));
  // Existing bookmarked query URLs continue to work on hosts that preserve them.
  for (const [key, value] of new URLSearchParams(location.search ?? '')) parameters.set(key, value);
  return parameters;
}
