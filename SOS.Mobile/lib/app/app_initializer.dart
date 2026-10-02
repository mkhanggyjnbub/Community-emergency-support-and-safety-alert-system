import 'package:flutter/widgets.dart';

import '../data/local/database.dart';

abstract final class AppInitializer {
  static Future<void> initialize() async {
    WidgetsFlutterBinding.ensureInitialized();
    await LocalDatabase.shared.instance;
  }
}
