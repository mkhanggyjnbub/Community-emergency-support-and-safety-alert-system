import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import 'app/app.dart';
import 'app/app_initializer.dart';
import 'config/api_config.dart';
import 'staff/app/app.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  if (appFlavor == 'staff') {
    runApp(const StaffApp());
    return;
  }
  ApiConfig.validate();
  await AppInitializer.initialize();
  runApp(const SosApp());
}
