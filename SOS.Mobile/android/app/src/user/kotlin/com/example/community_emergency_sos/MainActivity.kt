package com.example.community_emergency_sos

import android.Manifest
import android.app.Activity
import android.app.NotificationChannel
import android.app.Notification
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.BatteryManager
import android.location.Geocoder
import android.os.Handler
import android.os.Looper
import android.provider.Settings
import android.telephony.SmsManager
import android.telephony.SubscriptionManager
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodCall
import io.flutter.plugin.common.MethodChannel
import java.util.UUID

class MainActivity : FlutterActivity() {
    companion object {
        private const val CHANNEL = "community_emergency_sos/emergency_communication"
        private const val EMERGENCY_CHANNEL_ID = "emergency_alerts"
        private const val PERMISSION_REQUEST_CODE = 4107
        private const val SMS_RESULT_TIMEOUT_MS = 20_000L
        private const val SMS_PART_INDEX = "partIndex"
    }

    private var permissionResult: MethodChannel.Result? = null
    private var requestedSms = false
    private var requestedCall = false
    private var iotBleBridge: IotBleBridge? = null

    override fun onCreate(savedInstanceState: android.os.Bundle?) {
        super.onCreate(savedInstanceState)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            getSystemService(NotificationManager::class.java).createNotificationChannel(
                NotificationChannel(
                    EMERGENCY_CHANNEL_ID,
                    "Emergency alerts",
                    NotificationManager.IMPORTANCE_HIGH,
                ).apply {
                    description = "Urgent Community SOS alerts"
                    enableVibration(true)
                    lockscreenVisibility = Notification.VISIBILITY_PUBLIC
                },
            )
        }
    }

    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        registerAuthDeviceChannel(flutterEngine, contentResolver)
        iotBleBridge?.dispose()
        iotBleBridge = IotBleBridge(this, flutterEngine)
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, "community_emergency_sos/live_location")
            .setMethodCallHandler { call, result ->
                when (call.method) {
                    "deviceStatus" -> result.success(liveDeviceStatus())
                    "reverseGeocode" -> {
                        val latitude = call.argument<Double>("latitude")
                        val longitude = call.argument<Double>("longitude")
                        if (latitude == null || longitude == null || !Geocoder.isPresent()) {
                            result.success(null)
                        } else {
                            // Geocoder can block on the OS provider; keep it off the UI thread.
                            Thread {
                                try {
                                    @Suppress("DEPRECATION")
                                    val address = Geocoder(applicationContext).getFromLocation(latitude, longitude, 1)
                                        ?.firstOrNull()?.getAddressLine(0)
                                    runOnUiThread { result.success(address) }
                                } catch (_: Exception) {
                                    runOnUiThread { result.error("geocoding_unavailable", "Address unavailable.", null) }
                                }
                            }.start()
                        }
                    }
                    else -> result.notImplemented()
                }
            }
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, "community_emergency_sos/notification_settings")
            .setMethodCallHandler { call, result ->
                val notificationManager = getSystemService(NotificationManager::class.java)
                when (call.method) {
                    "areAppNotificationsEnabled" -> {
                        result.success(Build.VERSION.SDK_INT < Build.VERSION_CODES.N ||
                            notificationManager.areNotificationsEnabled())
                        return@setMethodCallHandler
                    }
                    "isEmergencyChannelEnabled" -> {
                        result.success(Build.VERSION.SDK_INT < Build.VERSION_CODES.O ||
                            (notificationManager.getNotificationChannel(EMERGENCY_CHANNEL_ID)?.importance ?:
                                NotificationManager.IMPORTANCE_NONE) !=
                                NotificationManager.IMPORTANCE_NONE)
                        return@setMethodCallHandler
                    }
                }
                if (call.method != "openChannelSettings" && call.method != "openAppSettings") {
                    result.notImplemented()
                    return@setMethodCallHandler
                }
                try {
                    val intent = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                        Intent(if (call.method == "openChannelSettings")
                            Settings.ACTION_CHANNEL_NOTIFICATION_SETTINGS
                        else Settings.ACTION_APP_NOTIFICATION_SETTINGS).apply {
                            putExtra(Settings.EXTRA_APP_PACKAGE, packageName)
                            if (call.method == "openChannelSettings")
                                putExtra(Settings.EXTRA_CHANNEL_ID, EMERGENCY_CHANNEL_ID)
                        }
                    } else {
                        Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:$packageName"))
                    }
                    startActivity(intent)
                    result.success(true)
                } catch (_: Exception) {
                    try {
                        startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
                            Uri.parse("package:$packageName")))
                        result.success(true)
                    } catch (_: Exception) {
                        result.success(false)
                    }
                }
            }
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

    @Suppress("DEPRECATION")
    private fun liveDeviceStatus(): Map<String, Any?> {
        val battery = registerReceiver(null, IntentFilter(Intent.ACTION_BATTERY_CHANGED))
        val level = battery?.getIntExtra(BatteryManager.EXTRA_LEVEL, -1) ?: -1
        val scale = battery?.getIntExtra(BatteryManager.EXTRA_SCALE, -1) ?: -1
        return mapOf(
            "batteryPercentage" to if (level >= 0 && scale > 0) (level * 100 / scale).coerceIn(0, 100) else null,
        )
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
        if (iotBleBridge?.onPermissionResult(requestCode) == true) return
        if (requestCode != PERMISSION_REQUEST_CODE) return
        permissionResult?.success(permissionState())
        permissionResult = null
    }

    private fun permissionState(): Map<String, Boolean> = mapOf(
        "smsGranted" to (!requestedSms || hasPermission(Manifest.permission.SEND_SMS)),
        "callGranted" to (!requestedCall || hasPermission(Manifest.permission.CALL_PHONE)),
    )

    override fun cleanUpFlutterEngine(flutterEngine: FlutterEngine) {
        iotBleBridge?.dispose()
        iotBleBridge = null
        super.cleanUpFlutterEngine(flutterEngine)
    }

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
        val manager = smsManagerForActiveSubscription()
        val parts = try {
            manager.divideMessage(message)
        } catch (error: Exception) {
            result.error("sms_failed", error.message ?: "Unable to prepare SMS.", null)
            return
        }
        if (parts.isEmpty()) {
            result.error("invalid_sms", "SMS has no sendable content.", null)
            return
        }

        // A queued send is not a successful send. Android reports each part through sentIntent.
        val action = "$packageName.SMS_SENT.${UUID.randomUUID()}"
        val sentParts = mutableSetOf<Int>()
        val handler = Handler(Looper.getMainLooper())
        var finished = false
        var registered = false
        lateinit var receiver: BroadcastReceiver
        lateinit var timeout: Runnable
        fun finish(code: String?, detail: String? = null) {
            if (finished) return
            finished = true
            handler.removeCallbacks(timeout)
            if (registered) unregisterReceiver(receiver)
            if (code == null) result.success(null) else result.error(code, detail, null)
        }
        receiver = object : BroadcastReceiver() {
            override fun onReceive(context: Context, intent: Intent) {
                val partIndex = intent.getIntExtra(SMS_PART_INDEX, -1)
                if (partIndex !in parts.indices || !sentParts.add(partIndex)) return
                if (resultCode != Activity.RESULT_OK) {
                    if (intent.getBooleanExtra("noDefault", false)) {
                        finish("sms_no_default_sim", "No default SMS SIM is selected.")
                    } else {
                        finish("sms_send_failed", "Android SMS send failed (code $resultCode).")
                    }
                } else if (sentParts.size == parts.size) {
                    finish(null)
                }
            }
        }
        timeout = Runnable {
            finish("sms_status_unknown", "Android did not confirm the SMS send in time.")
        }
        try {
            val filter = IntentFilter(action)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                registerReceiver(receiver, filter, Context.RECEIVER_NOT_EXPORTED)
            } else {
                registerReceiver(receiver, filter)
            }
            registered = true
            handler.postDelayed(timeout, SMS_RESULT_TIMEOUT_MS)
            val sentIntents = ArrayList<PendingIntent>(parts.size)
            for (index in parts.indices) {
                val intent = Intent(action).setPackage(packageName).putExtra(SMS_PART_INDEX, index)
                sentIntents.add(
                    PendingIntent.getBroadcast(
                        this, index, intent,
                        PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE,
                    ),
                )
            }
            if (parts.size > 1) {
                manager.sendMultipartTextMessage(phone, null, parts, sentIntents, null)
            } else {
                manager.sendTextMessage(phone, null, message, sentIntents.single(), null)
            }
        } catch (error: Exception) {
            if (!finished) finish("sms_failed", error.message ?: "Unable to send SMS.")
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
