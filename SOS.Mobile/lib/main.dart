import 'package:flutter/material.dart';
import 'package:sqflite_common_ffi/sqflite_ffi.dart';

import 'app/app.dart';
import 'app/app_initializer.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();

  // Khởi tạo SQLite cho Windows desktop.
  sqfliteFfiInit();
  databaseFactory = databaseFactoryFfi;

  await AppInitializer.initialize();
  runApp(const SosApp());
}
