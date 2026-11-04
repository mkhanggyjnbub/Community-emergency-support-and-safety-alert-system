import 'dart:io';
import 'dart:typed_data';
import 'package:flutter/foundation.dart' show debugPrint;
import 'package:image_picker/image_picker.dart';
import '../models/app_failure.dart';

class EkycCameraService {
  EkycCameraService({ImagePicker? picker}) : picker = picker ?? ImagePicker();
  final ImagePicker picker;
  Future<Uint8List?> capture(String slot, {bool demoGallery = false}) async {
    XFile? image;
    try {
      image = await picker.pickImage(
        source: demoGallery ? ImageSource.gallery : ImageSource.camera,
        preferredCameraDevice: slot == 'selfie'
            ? CameraDevice.front
            : CameraDevice.rear,
        imageQuality: 85,
        maxWidth: 1800,
        maxHeight: 1800,
      );
      if (image == null) return null;
      final bytes = await image.readAsBytes();
      if (bytes.length > 5 * 1024 * 1024) {
        bytes.fillRange(0, bytes.length, 0);
        throw const AppFailure(
          FailureKind.validation,
          'Each photo must be no larger than 5 MB.',
        );
      }
      return bytes;
    } on AppFailure {
      rethrow;
    } catch (_) {
      throw const AppFailure(
        FailureKind.validation,
        'Camera/photo access is unavailable. Allow permission or use a supported Android/iOS camera.',
      );
    } finally {
      if (!demoGallery && image != null) {
        try {
          final temporary = File(image.path);
          if (await temporary.exists()) await temporary.delete();
        } catch (_) {
          debugPrint('Temporary eKYC camera cache cleanup could not complete.');
        }
      }
    }
  }
}
