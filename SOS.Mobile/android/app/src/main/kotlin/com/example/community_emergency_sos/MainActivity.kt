package com.example.community_emergency_sos

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.telephony.SmsManager
import android.telephony.SubscriptionManager
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodCall
import io.flutter.plugin.common.MethodChannel

class MainActivity : FlutterActivity() {
    companion object {
        private const val CHANNEL = "community_emergency_sos/emergency_communication"
        private const val PERMISSION_REQUEST_CODE = 4107
    }

    private var permissionResult: MethodChannel.Result? = null
    private var requestedSms = false
    private var requestedCall = false

    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, CHANNEL)
            .setMethodCallHandler { call, result ->
                when (call.method) {
                    "requestPermissions" -> requestEmergencyPermissions(call, result)
                    "sendSms" -> sendSms(call, result)
                    "placeCall" -> placeCall(call, result)
                    else -> result.notImplemented()
                }
            }
    }

    private fun requestEmergencyPermissions(call: MethodCall, result: MethodChannel.Result) {
        if (permissionResult != null) {
            result.error("permission_request_active", "A permission request is already active.", null)
            return
        }
        requestedSms = call.argument<Boolean>("sms") == true
        requestedCall = call.argument<Boolean>("call") == true
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.M) {
            result.success(permissionState())
            return
        }

        val missing = mutableListOf<String>()
        if (requestedSms && checkSelfPermission(Manifest.permission.SEND_SMS) != PackageManager.PERMISSION_GRANTED) {
            missing.add(Manifest.permission.SEND_SMS)
        }
        if (requestedCall && checkSelfPermission(Manifest.permission.CALL_PHONE) != PackageManager.PERMISSION_GRANTED) {
            missing.add(Manifest.permission.CALL_PHONE)
        }
        if (missing.isEmpty()) {
            result.success(permissionState())
            return
        }
        permissionResult = result
        requestPermissions(missing.toTypedArray(), PERMISSION_REQUEST_CODE)
    }

    override fun onRequestPermissionsResult(
        requestCode: Int,
        permissions: Array<out String>,
        grantResults: IntArray,
    ) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults)
        if (requestCode != PERMISSION_REQUEST_CODE) return
        permissionResult?.success(permissionState())
        permissionResult = null
    }

    private fun permissionState(): Map<String, Boolean> = mapOf(
        "smsGranted" to (!requestedSms || hasPermission(Manifest.permission.SEND_SMS)),
        "callGranted" to (!requestedCall || hasPermission(Manifest.permission.CALL_PHONE)),
    )

    private fun hasPermission(permission: String): Boolean =
        Build.VERSION.SDK_INT < Build.VERSION_CODES.M ||
            checkSelfPermission(permission) == PackageManager.PERMISSION_GRANTED

    @Suppress("DEPRECATION")
    private fun sendSms(call: MethodCall, result: MethodChannel.Result) {
        if (!hasPermission(Manifest.permission.SEND_SMS)) {
            result.error("sms_permission_denied", "SEND_SMS permission is required.", null)
            return
        }
        val phone = call.argument<String>("phone")?.trim().orEmpty()
        val message = call.argument<String>("message")?.trim().orEmpty()
        if (phone.isEmpty() || message.isEmpty()) {
            result.error("invalid_sms", "Phone and message are required.", null)
            return
        }
        try {
            val manager = smsManagerForActiveSubscription()
            val parts = manager.divideMessage(message)
            if (parts.size > 1) {
                manager.sendMultipartTextMessage(phone, null, parts, null, null)
            } else {
                manager.sendTextMessage(phone, null, message, null, null)
            }
            result.success(null)
        } catch (error: Exception) {
            result.error("sms_failed", error.message ?: "Unable to send SMS.", null)
        }
    }

    @Suppress("DEPRECATION")
    private fun smsManagerForActiveSubscription(): SmsManager {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.N) {
            return SmsManager.getDefault()
        }
        val subscriptionId = sequenceOf(
            SubscriptionManager.getDefaultSmsSubscriptionId(),
            SubscriptionManager.getDefaultVoiceSubscriptionId(),
            SubscriptionManager.getDefaultDataSubscriptionId(),
        ).firstOrNull { it != SubscriptionManager.INVALID_SUBSCRIPTION_ID }

        return if (subscriptionId == null) {
            SmsManager.getDefault()
        } else {
            SmsManager.getSmsManagerForSubscriptionId(subscriptionId)
        }
    }

    private fun placeCall(call: MethodCall, result: MethodChannel.Result) {
        if (!hasPermission(Manifest.permission.CALL_PHONE)) {
            result.error("call_permission_denied", "CALL_PHONE permission is required.", null)
            return
        }
        val phone = call.argument<String>("phone")?.trim().orEmpty()
        if (phone.isEmpty()) {
            result.error("invalid_phone", "Phone is required.", null)
            return
        }
        try {
            startActivity(Intent(Intent.ACTION_CALL, Uri.fromParts("tel", phone, null)))
            result.success(null)
        } catch (error: Exception) {
            result.error("call_failed", error.message ?: "Unable to place call.", null)
        }
    }
}
