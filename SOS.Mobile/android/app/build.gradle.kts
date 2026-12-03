import java.io.IOException
import java.util.Properties
import java.util.Base64
import java.net.URI
import java.util.concurrent.TimeUnit

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
}

// Firebase client configuration is environment-specific and ignored by Git.
// Keep ordinary builds working until google-services.json is provisioned.
if (file("google-services.json").isFile) {
    apply(plugin = "com.google.gms.google-services")
}

val releaseKeyFile = rootProject.file("key.properties")
// Flutter encodes both --dart-define and --dart-define-from-file here.
val dartDefines = (project.findProperty("dart-defines") as? String).orEmpty()
    .split(',').filter { it.isNotBlank() }.associate {
        val value = String(Base64.getDecoder().decode(it), Charsets.UTF_8)
        value.substringBefore('=') to value.substringAfter('=', "")
    }
val connection = dartDefines["API_CONNECTION"] ?: "auto"
val wanRelease = connection == "wan" || listOf("API_BASE_URL", "SIGNALR_HUB_URL").any {
    dartDefines[it].orEmpty().startsWith("https:")
}
val checkReleaseConnection by tasks.registering {
    doLast {
        check(connection in listOf("auto", "usb", "lan", "wan")) { "Invalid API_CONNECTION." }
        if (wanRelease) {
            mapOf("API_BASE_URL" to "/api", "SIGNALR_HUB_URL" to "/hubs/safety-alerts").forEach { (key, path) ->
                val uri = runCatching { URI(dartDefines[key].orEmpty()) }.getOrNull()
                check(uri != null && uri.scheme == "https" && !uri.host.isNullOrBlank() &&
                    uri.rawUserInfo == null && uri.rawQuery == null && uri.rawFragment == null &&
                    uri.path == path && uri.host !in listOf("localhost", "127.0.0.1", "10.0.2.2", "[::1]")) {
                    "$key must be an explicit public HTTPS URL ending in $path for WAN release."
                }
            }
            val clientId = dartDefines["GOOGLE_SERVER_CLIENT_ID"]
            check(clientId == null || clientId.matches(Regex("[A-Za-z0-9-]+\\.apps\\.googleusercontent\\.com"))) {
                "GOOGLE_SERVER_CLIENT_ID must be a Web OAuth client ID."
            }
        }
    }
}
val releaseKeys = Properties().apply {
    if (releaseKeyFile.isFile) releaseKeyFile.inputStream().use { load(it) }
}

val hasReleaseKeySettings = listOf("storeFile", "storePassword", "keyAlias", "keyPassword").all {
    val value = releaseKeys.getProperty(it)
    !value.isNullOrBlank() && !value.startsWith("REPLACE_WITH_")
}
val releaseStoreFile = if (hasReleaseKeySettings) rootProject.file(releaseKeys.getProperty("storeFile")) else null
val hasReleaseKeystore = releaseStoreFile?.isFile == true

val checkReleaseKey by tasks.registering {
    doLast {
        check(hasReleaseKeySettings) { "Configure android/key.properties with your local release signing settings." }
        check(hasReleaseKeystore) { "Release keystore does not exist at the configured storeFile path." }
    }
}

android {
    namespace = "com.example.community_emergency_sos"
    compileSdk = 37
    ndkVersion = flutter.ndkVersion

    compileOptions {
        isCoreLibraryDesugaringEnabled = true
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        // TODO: Specify your own unique Application ID (https://developer.android.com/studio/build/application-id.html).
        applicationId = "com.example.community_emergency_sos"
        // You can update the following values to match your application needs.
        // For more information, see: https://flutter.dev/to/review-gradle-config.
        minSdk = flutter.minSdkVersion
        targetSdk = flutter.targetSdkVersion
        versionCode = flutter.versionCode
        versionName = flutter.versionName
    }

    signingConfigs {
        getByName("debug") {
            val requestedKeystore = dartDefines["ANDROID_DEBUG_KEYSTORE"]
            val sharedDebugKeystore = rootProject.file(requestedKeystore ?: "debug.keystore")
            check(requestedKeystore == null || sharedDebugKeystore.isFile) {
                "Android debug keystore does not exist at the configured ANDROID_DEBUG_KEYSTORE path."
            }
            if (sharedDebugKeystore.isFile) {
                storeFile = sharedDebugKeystore
                keyAlias = "androiddebugkey"
                keyPassword = "android"
                storePassword = "android"
            }
        }

        if (hasReleaseKeystore) {
            create("release") {
                keyAlias = releaseKeys.getProperty("keyAlias")
                keyPassword = releaseKeys.getProperty("keyPassword")
                storePassword = releaseKeys.getProperty("storePassword")
                storeFile = releaseStoreFile
            }
        }
    }

    buildTypes {
        release {
            signingConfig = signingConfigs.findByName("release")
            manifestPlaceholders["releaseNetworkSecurityConfig"] =
                if (wanRelease) "@xml/wan_network_security_config" else "@xml/release_network_security_config"
        }
    }
}

dependencies {
    coreLibraryDesugaring("com.android.tools:desugar_jdk_libs:2.1.4")
}

tasks.matching { it.name == "preReleaseBuild" }.configureEach {
    dependsOn(checkReleaseKey, checkReleaseConnection)
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

flutter {
    source = "../.."
}

// A plain `flutter run` uses localhost in debug mode. Recreate forwarding on
// every assembly, including incremental builds, because reconnecting loses it.
val debugAdb = androidComponents.sdkComponents.adb
val forwardDebugBackend by tasks.registering {
    doLast {
        val adb = debugAdb.get().asFile.absolutePath
        fun adbCommand(vararg arguments: String): Pair<Int, String> {
            val process = ProcessBuilder(listOf(adb) + arguments)
                .redirectErrorStream(true).start()
            if (!process.waitFor(10, TimeUnit.SECONDS)) {
                process.destroyForcibly()
                return -1 to "ADB timed out"
            }
            return process.exitValue() to process.inputStream.bufferedReader().use { it.readText() }
        }
        try {
            val (status, output) = adbCommand("devices")
            if (status != 0) {
                logger.warn("Could not prepare local backend forwarding: $output")
            } else {
                val devices = output.lineSequence().mapNotNull {
                    Regex("^(\\S+)\\s+device(?:\\s|$)").find(it)?.groupValues?.get(1)
                }.toList()
                if (devices.isEmpty()) {
                    logger.warn("No authorized Android device: backend forwarding skipped. Connect and authorize USB debugging before flutter run.")
                }
                devices.forEach { serial ->
                    val (result, message) = adbCommand("-s", serial, "reverse", "tcp:5080", "tcp:5080")
                    if (result == 0) {
                        logger.lifecycle("Local backend forwarding ready on $serial (port 5080)")
                    } else {
                        logger.warn("Backend forwarding failed on $serial: $message")
                    }
                }
            }
        } catch (error: IOException) {
            logger.warn("Could not run ADB for local backend forwarding: ${error.message}")
        }
    }
}

tasks.matching { it.name == "assembleDebug" }.configureEach {
    finalizedBy(forwardDebugBackend)
}
