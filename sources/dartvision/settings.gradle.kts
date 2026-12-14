// DartVision – automatische Dart-Erkennung für Android (unabhängig von der Darts-IQ-Web-Anwendung)
pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}

dependencyResolutionManagement {
    repositories {
        google()
        mavenCentral()
    }
}

rootProject.name = "dartvision"

include(":geometry")
include(":vision")
include(":app")
