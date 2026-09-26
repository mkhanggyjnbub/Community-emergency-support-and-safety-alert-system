export const formatter = {
  dateTime: (value, locale) => new Intl.DateTimeFormat(locale, {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(value)),
};
