// Some static servers remove the query when redirecting .html to clean URLs.
// A fragment survives that redirect and is not sent to the static server.
export function reportContextId(search = '', hash = '') {
  return new URLSearchParams(search).get('reportId')
    || new URLSearchParams(hash.replace(/^#/, '')).get('reportId');
}
