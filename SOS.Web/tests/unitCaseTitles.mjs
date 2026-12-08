import { format } from 'node:util';

export function reportCaseTitle(title, titles) {
  return titles[title] ?? title;
}

export function reportEach(test, titles, cases) {
  return (pattern, callback, options) => {
    for (const row of cases) {
      const args = Array.isArray(row) ? row : [row];
      const expanded = pattern.replace(/\$(\w+)/g, (token, key) => row?.[key] ?? token);
      const count = [...expanded.matchAll(/%[sdifjoO]/g)].length;
      const title = count ? format(expanded, ...args.slice(0, count)) : expanded;
      test(reportCaseTitle(title, titles), () => callback(...args), options);
    }
  };
}
