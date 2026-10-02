import 'dart:io';

import 'package:path/path.dart' as path;
import 'package:path_provider/path_provider.dart';

class EvidenceFileOutbox {
  const EvidenceFileOutbox();

  Future<OutboxFile> persist(String sourcePath, String localEvidenceId) async {
    final source = File(sourcePath);
    if (!await source.exists()) {
      throw ArgumentError('The selected Evidence file no longer exists.');
    }
    final root = await getApplicationSupportDirectory();
    final directory = Directory(path.join(root.path, 'evidence_outbox'));
    await directory.create(recursive: true);
    final extension = path.extension(sourcePath).toLowerCase();
    final destination = File(
      path.join(directory.path, '$localEvidenceId$extension'),
    );
    await source.copy(destination.path);
    return OutboxFile(
      path: destination.path,
      sizeBytes: await destination.length(),
      mediaType: _mediaType(extension),
    );
  }

  Future<void> remove(String? filePath) async {
    if (filePath == null) return;
    final file = File(filePath);
    if (await file.exists()) await file.delete();
  }

  String _mediaType(String extension) => switch (extension) {
    '.m4a' || '.aac' || '.mp3' || '.wav' || '.ogg' => 'audio',
    _ => 'image',
  };
}

class OutboxFile {
  const OutboxFile({
    required this.path,
    required this.sizeBytes,
    required this.mediaType,
  });

  final String path;
  final int sizeBytes;
  final String mediaType;
}
