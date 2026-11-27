package com.example.community_emergency_sos

import android.Manifest
import android.app.Activity
import android.bluetooth.BluetoothAdapter
import android.bluetooth.BluetoothManager
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import androidx.core.content.ContextCompat
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.EventChannel
import io.flutter.plugin.common.MethodChannel

class IotBleBridge(private val activity: Activity, engine: FlutterEngine) {
    private var permissionResult: MethodChannel.Result? = null
    private var events: EventChannel.EventSink? = null
    private val methods = MethodChannel(engine.dartExecutor.binaryMessenger, "community_sos/iot/methods")
    private val channel = EventChannel(engine.dartExecutor.binaryMessenger, "community_sos/iot/events")
    private val observer: (Map<String, Any?>) -> Unit = { state -> events?.success(state) }

    init {
        methods.setMethodCallHandler { call, result ->
            try {
                when (call.method) {
                    "getState" -> result.success(IotBleService.snapshot(activity))
                    "bindSosSession" -> {
                        IotBleService.bindSosSession(call.argument<String>("sessionTag"))
                        result.success(IotBleService.snapshot(activity))
                    }
                    "reportSosStatus" -> {
                        IotBleService.reportSosStatus(call.argument<String>("sessionTag"),
                            call.argument<String>("message"), call.argument<Boolean>("releaseWake") != false)
                        result.success(IotBleService.snapshot(activity))
                    }
                    "ensurePermissions" -> requestPermissions(result)
                    "syncSosState" -> {
                        IotBleService.syncSosState(call.argument<String>("sessionTag"),
                            call.argument<Boolean>("active") == true)
                        result.success(IotBleService.snapshot(activity))
                    }
                    "scan", "connect", "disconnect", "forget", "stopScan" -> {
                        val address = call.argument<String>("address")
                        if (call.method in listOf("connect", "forget") &&
                            (address == null || !BluetoothAdapter.checkBluetoothAddress(address))) {
                            result.error("invalid_device", "Select a valid Bluetooth device.", null)
                        } else if (call.method == "forget" &&
                            IotBleService.snapshot(activity)["address"] != address) {
                            IotBleService.removeSaved(activity, address)
                            result.success(IotBleService.snapshot(activity))
                        } else if (call.method in listOf("disconnect", "stopScan") &&
                            IotBleService.snapshot(activity)["status"] == "disconnected" &&
                            IotBleService.snapshot(activity)["scanning"] != true) {
                            result.success(IotBleService.snapshot(activity))
                        } else {
                            if (call.method in listOf("scan", "connect")) {
                                checkPermissions()
                                val adapter = activity.getSystemService(BluetoothManager::class.java)?.adapter
                                check(adapter?.isEnabled == true) { "Turn on Bluetooth in phone settings and retry." }
                            }
                            val intent = Intent(activity, IotBleService::class.java).setAction(call.method)
                                .putExtra("address", address).putExtra("name", call.argument<String>("name"))
                            ContextCompat.startForegroundService(activity, intent)
                            result.success(IotBleService.snapshot(activity))
                        }
                    }
                    else -> result.notImplemented()
                }
            } catch (e: Exception) {
                result.error("bluetooth_unavailable", e.message ?: "Unable to access Bluetooth.", null)
            }
        }
        channel.setStreamHandler(object : EventChannel.StreamHandler {
            override fun onListen(arguments: Any?, sink: EventChannel.EventSink?) {
                events = sink
                IotBleService.addObserver(observer)
                sink?.success(IotBleService.snapshot(activity))
            }
            override fun onCancel(arguments: Any?) {
                IotBleService.removeObserver(observer)
                events = null
            }
        })
    }

    private fun requiredPermissions() = if (Build.VERSION.SDK_INT >= 31) {
        listOf(Manifest.permission.BLUETOOTH_SCAN, Manifest.permission.BLUETOOTH_CONNECT)
    } else listOf(Manifest.permission.ACCESS_FINE_LOCATION)

    private fun checkPermissions() {
        check(requiredPermissions().all { ContextCompat.checkSelfPermission(activity, it) == PackageManager.PERMISSION_GRANTED }) {
            "Bluetooth permission is required. Allow Nearby devices in app settings."
        }
    }

    private fun requestPermissions(result: MethodChannel.Result) {
        if (permissionResult != null) {
            result.error("permission_busy", "Another Bluetooth permission request is active.", null)
            return
        }
        val required = requiredPermissions() + if (Build.VERSION.SDK_INT >= 33) listOf(Manifest.permission.POST_NOTIFICATIONS) else emptyList()
        val missing = required.filter { ContextCompat.checkSelfPermission(activity, it) != PackageManager.PERMISSION_GRANTED }
        if (missing.isEmpty()) { result.success(emptyMap<String, Any>()); return }
        permissionResult = result
        activity.requestPermissions(missing.toTypedArray(), 7402)
    }

    fun onPermissionResult(requestCode: Int): Boolean {
        if (requestCode != 7402) return false
        try {
            checkPermissions()
            permissionResult?.success(emptyMap<String, Any>())
        } catch (e: IllegalStateException) {
            permissionResult?.error("permission_denied", e.message, null)
        }
        permissionResult = null
        return true
    }

    fun dispose() {
        IotBleService.removeObserver(observer)
        events = null
        permissionResult?.error("activity_closed", "Bluetooth permission request was interrupted.", null)
        permissionResult = null
        methods.setMethodCallHandler(null)
        channel.setStreamHandler(null)
    }
}
