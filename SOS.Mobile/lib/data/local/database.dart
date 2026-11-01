import 'package:path/path.dart' as path;
import 'package:sqflite/sqflite.dart';

import '../../constants/storage_constants.dart';
import 'database_schema.dart';

class LocalDatabase {
  static final LocalDatabase shared = LocalDatabase();

  LocalDatabase({String databaseName = StorageConstants.databaseName})
    : _databaseName = databaseName;

  final String _databaseName;

  Database? _database;

  Future<Database> get instance async {
    return _database ??= await openDatabase(
      path.join(await getDatabasesPath(), _databaseName),
      version: LocalDatabaseSchema.version,
      onConfigure: _onConfigure,
      onCreate: _onCreate,
      onUpgrade: _onUpgrade,
    );
  }

  Future<void> _onConfigure(Database database) async {
    await database.execute('PRAGMA foreign_keys = ON');
  }

  Future<void> _onCreate(Database database, int version) async {
    await LocalDatabaseSchema.create(database);
  }

  Future<void> _onUpgrade(
    Database database,
    int oldVersion,
    int newVersion,
  ) async {
    await LocalDatabaseSchema.migrate(database, oldVersion, newVersion);
  }

  Future<void> close() async {
    final database = _database;
    _database = null;
    await database?.close();
  }
}
