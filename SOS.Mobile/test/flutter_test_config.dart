import 'dart:async';
import 'dart:io';

import 'package:sqflite_common_ffi/sqflite_ffi.dart';

Future<void> testExecutable(FutureOr<void> Function() testMain) async {
  // DAO tests use LocalDatabase.shared; keep them away from the app's database.
  final directory = await Directory.systemTemp.createTemp('sos_mobile_test_');
  sqfliteFfiInit();
  databaseFactory = databaseFactoryFfi;
  await databaseFactory.setDatabasesPath(directory.path);
  try {
    await testMain();
  } finally {
    await directory.delete(recursive: true);
  }
}
