allprojects {
    repositories {
        google()
        mavenCentral()
    }
}

// Mapbox 2.31.1 assumes AGP 9 always provides built-in Kotlin. Flutter keeps
// built-in Kotlin disabled for compatibility, so apply the Kotlin plugin to
// this library explicitly until Mapbox handles that AGP mode itself.
subprojects {
    if (name == "mapbox_maps_flutter") {
        pluginManager.apply("org.jetbrains.kotlin.android")
    }
}

val newBuildDir: Directory =
    rootProject.layout.buildDirectory
        .dir("../../build")
        .get()
rootProject.layout.buildDirectory.value(newBuildDir)

subprojects {
    val newSubprojectBuildDir: Directory = newBuildDir.dir(project.name)
    project.layout.buildDirectory.value(newSubprojectBuildDir)
}
subprojects {
    project.evaluationDependsOn(":app")
}

tasks.register<Delete>("clean") {
    delete(rootProject.layout.buildDirectory)
}
