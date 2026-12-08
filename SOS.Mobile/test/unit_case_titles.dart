/// Resolves the report ID while keeping the original test arguments intact.
String reportCaseTitle(String title, Map<String, String> titles) {
  final exact = titles[title];
  if (exact != null) return exact;

  final matches = titles.entries.where((entry) => entry.key.endsWith(' $title'));
  return matches.length == 1 ? matches.single.value : title;
}
