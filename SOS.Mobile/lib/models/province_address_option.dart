class ProvinceAddressOption {
  const ProvinceAddressOption(this.name, this.wards);
  final String name;
  final List<String> wards;

  factory ProvinceAddressOption.fromJson(Map<String, dynamic> json) =>
      ProvinceAddressOption(
        json['name'] as String,
        List<String>.from(json['wards'] as List),
      );
}

String addressSearchKey(String value) {
  var result = value.trim().toLowerCase();
  const groups = {
    'a': 'àáạảãâầấậẩẫăằắặẳẵ',
    'e': 'èéẹẻẽêềếệểễ',
    'i': 'ìíịỉĩ',
    'o': 'òóọỏõôồốộổỗơờớợởỡ',
    'u': 'ùúụủũưừứựửữ',
    'y': 'ỳýỵỷỹ',
    'd': 'đ',
  };
  for (final entry in groups.entries) {
    for (final rune in entry.value.runes) {
      result = result.replaceAll(String.fromCharCode(rune), entry.key);
    }
  }
  return result.replaceAll(RegExp(r'[\u0300-\u036f]'), '');
}

String? matchAddressOption(Iterable<String> options, String text) {
  final exact = options.where(
    (o) => o.toLowerCase() == text.trim().toLowerCase(),
  );
  if (exact.length == 1) return exact.single;
  final folded = options.where(
    (o) => addressSearchKey(o) == addressSearchKey(text),
  );
  return folded.length == 1 ? folded.single : null;
}
