abstract final class Validators {
  static bool isRequired(String? value) => value?.trim().isNotEmpty ?? false;
}
