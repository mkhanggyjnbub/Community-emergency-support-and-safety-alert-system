package com.example.community_emergency_sos

import android.content.ContentResolver
import android.provider.Settings
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel

internal fun registerAuthDeviceChannel(engine: FlutterEngine, resolver: ContentResolver) {
    MethodChannel(engine.dartExecutor.binaryMessenger, "community_sos/auth_device")
        .setMethodCallHandler { call, result ->
            when (call.method) {
                "getAndroidId" -> result.success(
                    Settings.Secure.getString(resolver, Settings.Secure.ANDROID_ID),
                )
                else -> result.notImplemented()
            }
        }
}
