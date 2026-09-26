import 'package:flutter/foundation.dart';

import '../data/repositories/notification_repository.dart';

class NotificationProvider extends ChangeNotifier {
  NotificationProvider({this.repository});

  final NotificationRepository? repository;
}
