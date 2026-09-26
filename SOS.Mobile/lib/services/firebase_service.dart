import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';

class FirebaseService {
  FirebaseService({FirebaseMessaging? messaging})
    : messaging = messaging ?? FirebaseMessaging.instance;

  final FirebaseMessaging messaging;

  Future<FirebaseApp> initialize() => Firebase.initializeApp();
}
