class PenaltyAppealModel {
  const PenaltyAppealModel(this.data);

  final Map<String, dynamic> data;

  String get id => data['violationRecordId'] as String;
  String get violation => data['violation'] as String? ?? 'Penalty';
  String get status => data['status'] as String? ?? '';
  bool get canAppeal => data['canAppeal'] == true;
  String text(String key) => data[key]?.toString() ?? '';
  DateTime? date(String key) => DateTime.tryParse(text(key))?.toLocal();
}

class PenaltyAppealPageModel {
  PenaltyAppealPageModel.fromJson(Map<String, dynamic> data)
    : items = (data['items'] as List<dynamic>)
          .map((item) => PenaltyAppealModel(item as Map<String, dynamic>))
          .toList(),
      total = data['totalItems'] as int,
      pageSize = data['pageSize'] as int;

  final List<PenaltyAppealModel> items;
  final int total;
  final int pageSize;
}
