import com.google.gms.googleservices.GoogleServicesPlugin
import com.google.gms.googleservices.GoogleServicesTask
import groovy.json.JsonSlurper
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
    id("com.google.gms.google-services") apply false
}

val userApplicationId = "com.example.community_emergency_sos"
val staffApplicationId = "com.example.community_emergency_sos_staff"
// Firebase client configuration is environment-specific and ignored by Git.
val legacyFirebase = file("google-services.json")
val flavorFirebase = fileTree("src") { include("**/google-services.json") }
fun firebaseConfigSupports(configFile: File, applicationId: String): Boolean =
    configFile.isFile && runCatching {
        val config = JsonSlurper().parse(configFile) as Map<*, *>
        (config["client"] as List<*>).any { client ->
            val clientInfo = (client as Map<*, *>)["client_info"] as? Map<*, *>
            val androidInfo = clientInfo?.get("android_client_info") as? Map<*, *>
            androidInfo?.get("package_name") == applicationId
        }
    }.getOrDefault(false)

val checkUserFirebase by tasks.registering {
    doLast {
        check(firebaseConfigSupports(file("src/user/google-services.json"), userApplicationId) ||
            firebaseConfigSupports(legacyFirebase, userApplicationId)) {
            "User release requires google-services.json with Android package $userApplicationId."
        }
    }
}
val checkStaffFirebase by tasks.registering {
    doLast {
        check(firebaseConfigSupports(file("src/staff/google-services.json"), staffApplicationId) ||
            firebaseConfigSupports(legacyFirebase, staffApplicationId)) {
            "Staff push requires src/staff/google-services.json with Android package $staffApplicationId."
        }
    }
}
if (legacyFirebase.isFile || !flavorFirebase.isEmpty) {
    apply(plugin = "com.google.gms.google-services")
    extensions.configure<GoogleServicesPlugin.GoogleServicesPluginConfig> {
        missingGoogleServicesStrategy = GoogleServicesPlugin.MissingGoogleServicesStrategy.WARN
    }
    // A legacy root file may contain only the User registration.
    val legacySupportsStaff = legacyFirebase.isFile && runCatching {
        val config = JsonSlurper().parse(legacyFirebase) as Map<*, *>
        (config["client"] as List<*>).any { client ->
            val clientInfo = (client as Map<*, *>)["client_info"] as? Map<*, *>
            val androidInfo = clientInfo?.get("android_client_info") as? Map<*, *>
            androidInfo?.get("package_name") == staffApplicationId
        }
    }.getOrDefault(false)
    if (legacyFirebase.isFile && !legacySupportsStaff) {
        tasks.withType<GoogleServicesTask>().matching { it.name.startsWith("processStaff") }.configureEach {
            googleServicesJsonFiles.set(googleServicesJsonFiles.get().filterNot { it == legacyFirebase })
        }
    }
}

val releaseKeyFile = rootProject.file("key.properties")
val staffReleaseKeyFile = rootProject.file("staff-key.properties")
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
fun readSigningKeys(settings: File) = Properties().apply {
    if (settings.isFile) settings.inputStream().use { load(it) }
}

fun hasSigningSettings(keys: Properties) = listOf("storeFile", "storePassword", "keyAlias", "keyPassword").all {
    val value = keys.getProperty(it)
    !value.isNullOrBlank() && !value.startsWith("REPLACE_WITH_")
}

val releaseKeys = readSigningKeys(releaseKeyFile)
val hasReleaseKeySettings = hasSigningSettings(releaseKeys)
val releaseStoreFile = if (hasReleaseKeySettings) rootProject.file(releaseKeys.getProperty("storeFile")) else null
val hasReleaseKeystore = releaseStoreFile?.isFile == true
val staffReleaseKeys = readSigningKeys(staffReleaseKeyFile)
val staffReleaseStoreFile = if (hasSigningSettings(staffReleaseKeys)) {
    rootProject.file(staffReleaseKeys.getProperty("storeFile"))
} else null

val checkReleaseKey by tasks.registering {
    doLast {
        check(hasReleaseKeySettings) { "Configure android/key.properties with your local release signing settings." }
        check(hasReleaseKeystore) { "Release keystore does not exist at the configured storeFile path." }
    }
}

val checkStaffReleaseKey by tasks.registering {
    doLast {
        check(!staffReleaseKeyFile.isFile || staffReleaseStoreFile?.isFile == true) {
            "Configure valid Staff signing settings and storeFile in android/staff-key.properties."
        }
    }
}

android {
    namespace = userApplicationId
    compileSdk = 37
    ndkVersion = flutter.ndkVersion

    compileOptions {
        isCoreLibraryDesugaringEnabled = true
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        // TODO: Specify your own unique Application ID (https://developer.android.com/studio/build/application-id.html).
        applicationId = userApplicationId
        // You can update the following values to match your application needs.
        // For more information, see: https://flutter.dev/to/review-gradle-config.
        minSdk = flutter.minSdkVersion
        targetSdk = flutter.targetSdkVersion
        versionCode = flutter.versionCode
        versionName = flutter.versionName
    }

    flavorDimensions += "app"
    productFlavors {
        create("user") {
            dimension = "app"
            applicationId = userApplicationId
            manifestPlaceholders["appLabel"] = "community_emergency_sos"
            manifestPlaceholders["launcherActivity"] = "$userApplicationId.MainActivity"
            manifestPlaceholders["notificationChannel"] = "emergency_alerts"
        }
        create("staff") {
            dimension = "app"
            applicationId = staffApplicationId
            manifestPlaceholders["appLabel"] = "Community SOS Staff"
            manifestPlaceholders["launcherActivity"] = "$staffApplicationId.MainActivity"
            manifestPlaceholders["notificationChannel"] = "staff_notifications"
        }
    }

    signingConfigs {
        val defaultDebug = getByName("debug")
        create("staffDebug") {
            storeFile = defaultDebug.storeFile
            storePassword = defaultDebug.storePassword
            keyAlias = defaultDebug.keyAlias
            keyPassword = defaultDebug.keyPassword
        }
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
        if (staffReleaseStoreFile?.isFile == true) {
            create("staffRelease") {
                keyAlias = staffReleaseKeys.getProperty("keyAlias")
                keyPassword = staffReleaseKeys.getProperty("keyPassword")
                storePassword = staffReleaseKeys.getProperty("storePassword")
                storeFile = staffReleaseStoreFile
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

androidComponents.onVariants(androidComponents.selector().withFlavor("app" to "staff")) { variant ->
    val config = if (variant.buildType == "release") {
        android.signingConfigs.findByName("staffRelease")
    } else null
    variant.signingConfig.setConfig(config ?: android.signingConfigs.getByName("staffDebug"))
}

dependencies {
    coreLibraryDesugaring("com.android.tools:desugar_jdk_libs:2.1.4")
}

tasks.matching { it.name == "preUserReleaseBuild" }.configureEach {
    dependsOn(checkReleaseKey, checkReleaseConnection, checkUserFirebase)
}
tasks.matching { it.name == "preStaffReleaseBuild" }.configureEach {
    dependsOn(checkStaffReleaseKey, checkReleaseConnection, checkStaffFirebase)
}
tasks.matching { it.name == "preStaffDebugBuild" }.configureEach {
    dependsOn(checkStaffFirebase)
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

tasks.matching { it.name == "assembleUserDebug" }.configureEach {
    finalizedBy(forwardDebugBackend)
}
