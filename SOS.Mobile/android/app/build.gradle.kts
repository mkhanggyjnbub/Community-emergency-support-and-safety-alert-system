import java.io.IOException
import java.util.Properties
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
val releaseKeys = Properties().apply {
    if (releaseKeyFile.isFile) releaseKeyFile.inputStream().use { load(it) }
}

val checkReleaseKey by tasks.registering {
    doLast {
        val required = listOf("storeFile", "storePassword", "keyAlias", "keyPassword")
        check(releaseKeyFile.isFile && required.all {
            val value = releaseKeys.getProperty(it)
            !value.isNullOrBlank() && !value.startsWith("REPLACE_WITH_")
        }) { "Configure android/key.properties with your local release signing settings." }
        check(rootProject.file(releaseKeys.getProperty("storeFile")).isFile) {
            "Release keystore does not exist at the configured storeFile path."
        }
    }
}

android {
    namespace = "com.example.community_emergency_sos"
    compileSdk = flutter.compileSdkVersion
    ndkVersion = flutter.ndkVersion

    compileOptions {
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
        create("release") {
            keyAlias = releaseKeys.getProperty("keyAlias")
            keyPassword = releaseKeys.getProperty("keyPassword")
            storePassword = releaseKeys.getProperty("storePassword")
            storeFile = releaseKeys.getProperty("storeFile")?.let { rootProject.file(it) }
        }
    }

    buildTypes {
        release {
            signingConfig = signingConfigs.getByName("release")
        }
    }
}

tasks.matching { it.name == "validateSigningRelease" }.configureEach {
    dependsOn(checkReleaseKey)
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
