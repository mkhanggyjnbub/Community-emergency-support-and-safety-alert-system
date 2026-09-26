abstract final class Formatters {
  static String dateTime(DateTime value) => value.toLocal().toIso8601String();
}
