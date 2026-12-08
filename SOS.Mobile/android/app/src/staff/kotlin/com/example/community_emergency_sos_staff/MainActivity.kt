package com.example.community_emergency_sos_staff

import com.example.community_emergency_sos.registerAuthDeviceChannel
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine

class MainActivity : FlutterActivity() {
    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        registerAuthDeviceChannel(flutterEngine, contentResolver)
    }
}
