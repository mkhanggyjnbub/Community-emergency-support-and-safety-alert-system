import 'package:material_ui/material_ui.dart';

import 'app/app.dart';
import 'app/app_initializer.dart';
import 'config/api_config.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  ApiConfig.validate();
  await AppInitializer.initialize();
  runApp(const SosApp());
}
