package com.example.community_emergency_sos

import android.Manifest
import android.annotation.SuppressLint
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.bluetooth.*
import android.bluetooth.le.ScanCallback
import android.bluetooth.le.ScanResult
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import android.os.PowerManager
import androidx.core.app.NotificationCompat
import org.json.JSONArray
import org.json.JSONObject
import java.util.UUID

/** BLE transport; the live Flutter coordinator owns authenticated SOS actions. */
@SuppressLint("MissingPermission")
class IotBleService : Service() {
    private val handler = Handler(Looper.getMainLooper())
    private var gatt: BluetoothGatt? = null
    private var adapter: BluetoothAdapter? = null
    private var scanning = false
    private var address: String? = null
    private var name: String? = null
    private var status = "disconnected"
    private var error: String? = null
    private var signal: String? = null
    private var batteryPercentage: Int? = null
    private var sosMessage: String? = null
    private var signalWakeLock: PowerManager.WakeLock? = null
    private var setupComplete = false
    private var syncInFlight = false
    private var pendingSync: Boolean? = null
    private var signalRevision = 0
    private var snapshotRevision = 0
    private val syncTimeout = Runnable { failConnection("Unable to synchronize SOS state. Reconnect the device.") }
    private val scanTimeout = Runnable { stopScan(); publish(); stopIfIdle() }
    private val connectionTimeout = Runnable {
        closeConnection()
        status = "disconnected"
        error = "Connection timed out. Move the device closer and retry."
        publish()
        stopIfIdle()
    }

    override fun onCreate() {
        super.onCreate()
        instance = this
        adapter = getSystemService(BluetoothManager::class.java)?.adapter
        if (Build.VERSION.SDK_INT >= 26) {
            getSystemService(NotificationManager::class.java).createNotificationChannel(
                NotificationChannel(CHANNEL, "IoT Bluetooth connection", NotificationManager.IMPORTANCE_LOW)
            )
        }
        startForeground(7401, notification())
    }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        try {
            error = null
            when (intent?.action) {
                "scan" -> scan()
                "stopScan" -> { stopScan(); publish(); stopIfIdle() }
                "connect" -> connect(intent.getStringExtra("address")!!, intent.getStringExtra("name") ?: "ESP32")
                "disconnect" -> { closeConnection(); publish(); stopIfIdle() }
                "forget" -> {
                    val target = intent.getStringExtra("address")
                    if (target == address) closeConnection()
                    removeSaved(this, target)
                    publish()
                    stopIfIdle()
                }
            }
        } catch (e: Exception) {
            closeConnection()
            error = "Bluetooth operation failed. Check permissions and Bluetooth, then retry."
            publish()
            stopIfIdle()
        }
        // A user explicitly reconnects after process death; never resurrect a forgotten connection.
        return START_NOT_STICKY
    }

    private fun notification() = NotificationCompat.Builder(this, CHANNEL)
        .setSmallIcon(android.R.drawable.stat_sys_data_bluetooth)
        .setContentTitle("Community SOS · IoT device")
        .setContentText(when (status) {
            "connected" -> sosMessage ?: "Connected to ${name ?: "ESP32"}${signal?.let { " · $it" } ?: ""}"
            "scanning" -> "Searching for nearby BLE devices"
            "connecting" -> "Connecting to ${name ?: "ESP32"}"
            else -> "Bluetooth disconnected"
        })
        .setContentIntent(PendingIntent.getActivity(this, 0,
            packageManager.getLaunchIntentForPackage(packageName)!!,
            PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE))
        .setOngoing(true).setSilent(true).build()

    private fun scan() {
        stopScan()
        check(adapter?.isEnabled == true)
        val scanner = checkNotNull(adapter?.bluetoothLeScanner)
        scanning = true
        // Scanning can coexist with an existing GATT connection.
        scanner.startScan(scanCallback)
        handler.postDelayed(scanTimeout, 15_000)
        publish()
    }

    private fun stopScan() {
        handler.removeCallbacks(scanTimeout)
        if (scanning) {
            try { adapter?.bluetoothLeScanner?.stopScan(scanCallback) }
            catch (_: SecurityException) { error = "Bluetooth permission was revoked." }
        }
        scanning = false
    }

    private val scanCallback = object : ScanCallback() {
        override fun onScanResult(callbackType: Int, result: ScanResult) {
            handler.post {
                if (!scanning) return@post
                val deviceName = result.scanRecord?.deviceName ?: "BLE device"
                emit(mapOf("type" to "device", "address" to result.device.address,
                    "name" to deviceName, "rssi" to result.rssi))
            }
        }
        override fun onScanFailed(errorCode: Int) {
            handler.post {
                stopScan()
                error = "Bluetooth scan failed ($errorCode). Please retry."
                publish()
                stopIfIdle()
            }
        }
    }

    private fun connect(target: String, deviceName: String) {
        stopScan()
        closeConnection()
        check(adapter?.isEnabled == true)
        address = target
        name = deviceName
        status = "connecting"
        signal = null
        publish()
        gatt = adapter!!.getRemoteDevice(target).connectGatt(this, false, callback, BluetoothDevice.TRANSPORT_LE)
        handler.postDelayed(connectionTimeout, 60_000) // Allow time for the system pairing dialog.
    }

    private val callback = object : BluetoothGattCallback() {
        override fun onConnectionStateChange(connection: BluetoothGatt, result: Int, newState: Int) {
            withGatt(connection) {
                if (result == BluetoothGatt.GATT_SUCCESS && newState == BluetoothProfile.STATE_CONNECTED) {
                    if (!connection.discoverServices()) failConnection("Unable to discover BLE services.")
                } else if (newState == BluetoothProfile.STATE_DISCONNECTED || result != BluetoothGatt.GATT_SUCCESS) {
                    failConnection("Device disconnected. Select Connect to reconnect.")
                }
            }
        }

        override fun onServicesDiscovered(connection: BluetoothGatt, result: Int) {
            withGatt(connection) {
                val characteristic = connection.getService(SERVICE_UUID)?.getCharacteristic(CHARACTERISTIC_UUID)
                val descriptor = characteristic?.getDescriptor(CCCD_UUID)
                if (result != BluetoothGatt.GATT_SUCCESS || characteristic == null || descriptor == null ||
                    characteristic.properties and BluetoothGattCharacteristic.PROPERTY_NOTIFY == 0) {
                    failConnection("This device does not provide the ESP32 SOS notification service.")
                    return@withGatt
                }
                if (!connection.setCharacteristicNotification(characteristic, true)) {
                    failConnection("Unable to subscribe to device signals.")
                    return@withGatt
                }
                if (!enableNotifications(connection, descriptor)) {
                    failConnection("Unable to enable device notifications.")
                }
            }
        }

        override fun onDescriptorWrite(connection: BluetoothGatt, descriptor: BluetoothGattDescriptor, result: Int) {
            withGatt(connection) {
                if (descriptor.characteristic.uuid == BATTERY_LEVEL_UUID &&
                    descriptor.characteristic.service.uuid == BATTERY_SERVICE_UUID) {
                    finishSetup()
                    return@withGatt
                }
                if (descriptor.uuid != CCCD_UUID || status != "connecting" ||
                    descriptor.characteristic.uuid != CHARACTERISTIC_UUID ||
                    descriptor.characteristic.service.uuid != SERVICE_UUID) return@withGatt
                if (result != BluetoothGatt.GATT_SUCCESS) {
                    failConnection("Device rejected the notification subscription.")
                    return@withGatt
                }
                status = "connected"
                saveDevice(this@IotBleService, address!!, name ?: "ESP32")
                publish()
                // Subscribe first, then recover an ACTIVE issued while disconnected.
                snapshotRevision = signalRevision
                if (!connection.readCharacteristic(descriptor.characteristic)) {
                    failConnection("Unable to read the device SOS state.")
                }
            }
        }

        @Deprecated("Android 12 and earlier")
        override fun onCharacteristicRead(
            connection: BluetoothGatt,
            characteristic: BluetoothGattCharacteristic,
            result: Int
        ) {
            @Suppress("DEPRECATION")
            characteristicRead(connection, characteristic, characteristic.value?.copyOf(), result)
        }

        override fun onCharacteristicRead(
            connection: BluetoothGatt,
            characteristic: BluetoothGattCharacteristic,
            value: ByteArray,
            result: Int
        ) {
            characteristicRead(connection, characteristic, value, result)
        }

        override fun onCharacteristicWrite(connection: BluetoothGatt, characteristic: BluetoothGattCharacteristic, result: Int) {
            withGatt(connection) {
                if (characteristic.uuid != CHARACTERISTIC_UUID || !syncInFlight) return@withGatt
                handler.removeCallbacks(syncTimeout)
                syncInFlight = false
                if (result != BluetoothGatt.GATT_SUCCESS) {
                    failConnection("Device rejected the SOS state update. Reconnect and retry.")
                } else flushSync()
            }
        }

        @Deprecated("Android 12 and earlier")
        override fun onCharacteristicChanged(connection: BluetoothGatt, characteristic: BluetoothGattCharacteristic) {
            @Suppress("DEPRECATION")
            onNotification(connection, characteristic, characteristic.value?.copyOf() ?: return)
        }

        override fun onCharacteristicChanged(connection: BluetoothGatt, characteristic: BluetoothGattCharacteristic, value: ByteArray) {
            onNotification(connection, characteristic, value)
        }
    }

    private fun enableNotifications(connection: BluetoothGatt, descriptor: BluetoothGattDescriptor): Boolean {
        val value = BluetoothGattDescriptor.ENABLE_NOTIFICATION_VALUE
        return if (Build.VERSION.SDK_INT >= 33) {
            connection.writeDescriptor(descriptor, value) == BluetoothStatusCodes.SUCCESS
        } else {
            @Suppress("DEPRECATION")
            descriptor.value = value
            @Suppress("DEPRECATION")
            connection.writeDescriptor(descriptor)
        }
    }

    private fun isBatteryLevel(characteristic: BluetoothGattCharacteristic) =
        characteristic.uuid == BATTERY_LEVEL_UUID && characteristic.service.uuid == BATTERY_SERVICE_UUID

    private fun subscribeToBattery(connection: BluetoothGatt, characteristic: BluetoothGattCharacteristic) {
        if (characteristic.properties and BluetoothGattCharacteristic.PROPERTY_NOTIFY == 0) {
            finishSetup()
            return
        }
        val descriptor = characteristic.getDescriptor(CCCD_UUID)
        if (descriptor == null) { finishSetup(); return }
        if (connection.setCharacteristicNotification(characteristic, true)) {
            if (enableNotifications(connection, descriptor)) return
        }
        finishSetup()
    }

    private fun characteristicRead(
        connection: BluetoothGatt,
        characteristic: BluetoothGattCharacteristic,
        value: ByteArray?,
        result: Int
    ) {
        withGatt(connection) {
            if (characteristic.uuid == CHARACTERISTIC_UUID && characteristic.service.uuid == SERVICE_UUID) {
                if (result != BluetoothGatt.GATT_SUCCESS || value == null) {
                    failConnection("Unable to read the device SOS state.")
                    return@withGatt
                }
                // A live notification wins over a potentially older read response.
                if (snapshotRevision == signalRevision && value.toString(Charsets.UTF_8).trim() == "ACTIVE") {
                    incoming(connection, characteristic.uuid, value)
                }
                val battery = connection.getService(BATTERY_SERVICE_UUID)?.getCharacteristic(BATTERY_LEVEL_UUID)
                if (battery == null) finishSetup()
                else if (battery.properties and BluetoothGattCharacteristic.PROPERTY_READ == 0 ||
                    !connection.readCharacteristic(battery)) subscribeToBattery(connection, battery)
                return@withGatt
            }
            if (!isBatteryLevel(characteristic)) return@withGatt
            if (result == BluetoothGatt.GATT_SUCCESS && value != null) updateBattery(value)
            subscribeToBattery(connection, characteristic)
        }
    }

    private fun onNotification(
        connection: BluetoothGatt,
        characteristic: BluetoothGattCharacteristic,
        value: ByteArray
    ) {
        if (isBatteryLevel(characteristic)) {
            withGatt(connection) { updateBattery(value) }
        } else if (characteristic.service.uuid == SERVICE_UUID) {
            signalRevision++
            incoming(connection, characteristic.uuid, value)
        }
    }

    private fun updateBattery(value: ByteArray) {
        if (status != "connected" || value.size != 1) return
        val percentage = value[0].toInt() and 0xff
        if (percentage !in 0..100 || batteryPercentage == percentage) return
        batteryPercentage = percentage
        emit(state())
    }

    private fun withGatt(connection: BluetoothGatt, action: () -> Unit) {
        handler.post {
            if (connection !== gatt) return@post
            try {
                action()
            } catch (_: SecurityException) {
                failConnection("Bluetooth permission was revoked. Allow Nearby devices and reconnect.")
            } catch (_: IllegalStateException) {
                failConnection("Bluetooth is unavailable. Turn it on and reconnect.")
            }
        }
    }

    private fun incoming(connection: BluetoothGatt, uuid: UUID, bytes: ByteArray) {
        val value = bytes.toString(Charsets.UTF_8).trim().uppercase()
        handler.post {
            if (connection !== gatt || uuid != CHARACTERISTIC_UUID || value !in setOf("ACTIVE", "RESET")) return@post
            signal = value
            if (sosSessionTag != null) {
                if (value == "ACTIVE") {
                    val lock = signalWakeLock ?: getSystemService(PowerManager::class.java)
                        .newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "$packageName:iot-sos")
                        .apply { setReferenceCounted(false); signalWakeLock = this }
                    // Bounded CPU time for the existing countdown/GPS/local-outbox workflow.
                    lock.acquire(60_000L)
                }
                emit(mapOf("type" to "signal", "id" to UUID.randomUUID().toString(),
                    "sessionTag" to sosSessionTag, "command" to value, "address" to address))
            } else {
                sosMessage = "Sign in to enable the SOS button."
            }
            publish()
        }
    }

    private fun failConnection(message: String) {
        closeConnection()
        error = message
        publish()
        stopIfIdle()
    }

    private fun closeConnection() {
        handler.removeCallbacks(connectionTimeout)
        handler.removeCallbacks(syncTimeout)
        setupComplete = false
        syncInFlight = false
        pendingSync = null
        val old = gatt
        gatt = null // Ignore callbacks from an obsolete connection.
        try { old?.disconnect() } catch (_: SecurityException) { error = "Bluetooth permission was revoked." }
        try { old?.close() } catch (_: SecurityException) { error = "Bluetooth permission was revoked." }
        address = null
        name = null
        signal = null
        batteryPercentage = null
        sosMessage = null
        releaseSignalWakeLock()
        status = "disconnected"
    }

    private fun state(): Map<String, Any?> = mapOf(
        "type" to "state", "status" to status, "scanning" to scanning,
        "address" to address, "signal" to signal, "sosMessage" to sosMessage,
        "batteryPercentage" to batteryPercentage,
        "error" to error, "saved" to saved(this)
    )

    private fun finishSetup() {
        handler.removeCallbacks(connectionTimeout)
        setupComplete = true
        flushSync()
    }

    private fun flushSync() {
        val active = pendingSync ?: return
        val connection = gatt ?: return
        if (!setupComplete || syncInFlight) return
        val characteristic = connection.getService(SERVICE_UUID)?.getCharacteristic(CHARACTERISTIC_UUID) ?: return
        val value = (if (active) "SYNC_ACTIVE" else "SYNC_RESET").toByteArray(Charsets.UTF_8)
        val started = if (Build.VERSION.SDK_INT >= 33) {
            connection.writeCharacteristic(characteristic, value, BluetoothGattCharacteristic.WRITE_TYPE_DEFAULT) == BluetoothStatusCodes.SUCCESS
        } else {
            @Suppress("DEPRECATION")
            characteristic.value = value
            characteristic.writeType = BluetoothGattCharacteristic.WRITE_TYPE_DEFAULT
            @Suppress("DEPRECATION")
            connection.writeCharacteristic(characteristic)
        }
        if (!started) {
            failConnection("Unable to synchronize SOS state. Reconnect the device.")
            return
        }
        pendingSync = null
        syncInFlight = true
        handler.postDelayed(syncTimeout, 10_000)
    }

    private fun releaseSignalWakeLock() {
        signalWakeLock?.let { if (it.isHeld) it.release() }
    }

    private fun publish() {
        emit(state())
        getSystemService(NotificationManager::class.java).notify(7401, notification())
    }

    private fun stopIfIdle() {
        if (gatt == null && !scanning) { stopForeground(STOP_FOREGROUND_REMOVE); stopSelf() }
    }

    override fun onDestroy() {
        stopScan()
        closeConnection()
        handler.removeCallbacksAndMessages(null)
        if (instance === this) instance = null
        super.onDestroy()
    }

    companion object {
        private const val CHANNEL = "community_sos_iot"
        private const val PREFS = "community_sos_iot_devices"
        private var instance: IotBleService? = null
        private var sosSessionTag: String? = null
        private val observers = mutableSetOf<(Map<String, Any?>) -> Unit>()
        private val SERVICE_UUID = UUID.fromString("4fafc201-1fb5-459e-8fcc-c5c9c331914b")
        private val CHARACTERISTIC_UUID = UUID.fromString("4fafc202-1fb5-459e-8fcc-c5c9c331914b")
        private val BATTERY_SERVICE_UUID = UUID.fromString("0000180f-0000-1000-8000-00805f9b34fb")
        private val BATTERY_LEVEL_UUID = UUID.fromString("00002a19-0000-1000-8000-00805f9b34fb")
        private val CCCD_UUID = UUID.fromString("00002902-0000-1000-8000-00805f9b34fb")

        fun addObserver(observer: (Map<String, Any?>) -> Unit) { observers.add(observer) }
        fun removeObserver(observer: (Map<String, Any?>) -> Unit) { observers.remove(observer) }
        fun bindSosSession(tag: String?) {
            if (sosSessionTag == tag) return
            sosSessionTag = tag
            // Logout/account changes cannot leave a button controlling the next account.
            instance?.let {
                it.stopScan()
                it.closeConnection()
                it.publish()
                it.stopIfIdle()
            }
        }

        fun reportSosStatus(tag: String?, message: String?, releaseWake: Boolean) {
            if (tag == null || tag != sosSessionTag) return
            instance?.let {
                it.sosMessage = message
                if (releaseWake) it.releaseSignalWakeLock()
                it.publish()
            }
        }
        fun syncSosState(tag: String?, active: Boolean) {
            if (tag == null || tag != sosSessionTag) return
            instance?.let {
                it.pendingSync = active
                try { it.flushSync() }
                catch (_: SecurityException) { it.failConnection("Bluetooth permission was revoked.") }
            }
        }
        private fun emit(state: Map<String, Any?>) { observers.toList().forEach { it(state) } }
        fun snapshot(context: Context): Map<String, Any?> = instance?.state() ?: mapOf(
            "type" to "state", "status" to "disconnected", "saved" to saved(context)
        )

        private fun saved(context: Context): List<Map<String, String>> {
            val raw = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).getString("saved", "[]")
            val array = try { JSONArray(raw) } catch (_: org.json.JSONException) { JSONArray() }
            return (0 until array.length()).mapNotNull { index ->
                val item = array.optJSONObject(index) ?: return@mapNotNull null
                val id = item.optString("address")
                if (id.isBlank()) null else mapOf("address" to id, "name" to item.optString("name", "ESP32"))
            }
        }

        private fun saveDevice(context: Context, address: String, name: String) {
            writeSaved(context, saved(context).filter { it["address"] != address } + mapOf("address" to address, "name" to name))
        }

        fun removeSaved(context: Context, address: String?) {
            writeSaved(context, saved(context).filter { it["address"] != address })
        }

        private fun writeSaved(context: Context, devices: List<Map<String, String>>) {
            val array = JSONArray()
            devices.forEach { array.put(JSONObject(it)) }
            context.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().putString("saved", array.toString()).apply()
        }
    }
}
