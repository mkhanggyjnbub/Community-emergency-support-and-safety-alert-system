import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';

import '../data/local/database.dart';
import '../models/user_model.dart';
import '../services/storage_service.dart';

abstract final class AppInitializer {
  static const _debugSampleUser = UserModel(
    id: '0199a001-0000-7000-8000-000000000001',
    fullName: 'Nguyễn Văn An (Demo)',
    email: 'demo.customer@sos.local',
    phoneNumber: '0901234567',
  );

  static Future<void> initialize() async {
    WidgetsFlutterBinding.ensureInitialized();
    await LocalDatabase.shared.instance;
    if (kDebugMode) {
      await _seedDebugProfile();
    }
  }

  static Future<void> _seedDebugProfile() async {
    final storageService = StorageService();
    final currentUser = await storageService.readCurrentUser();
    if (currentUser == null) {
      await storageService.writeCurrentUser(_debugSampleUser);
    }
  }
}
