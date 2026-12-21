// DartVision-App (AGP 9: Kotlin ist eingebaut, kein kotlin-android-Plugin nötig)
plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
}

android {
    namespace = "de.dartsiq.dartvision"
    compileSdk = 36

    defaultConfig {
        applicationId = "de.dartsiq.dartvision"
        minSdk = 29
        targetSdk = 36
        versionCode = 11
        versionName = "0.5.5"
        manifestPlaceholders["appLabel"] = "DartMetrics-Vision"
        // Nur Entwickler-Builds dürfen unverschlüsselt ins Heimnetz (passend zu AppConfig.allowHttp)
        manifestPlaceholders["allowHttp"] = "false"
    }

    buildTypes {
        // Was ein Build kann, steht nur in config/AppConfig.kt (über BuildConfig.BUILD_TYPE).
        // Der kurze Name der Entwickler-Builds unterscheidet sie auf dem Startbildschirm, wo lange Namen gekürzt werden.
        debug {
            manifestPlaceholders["appLabel"] = "Debug DM-Vision"
            manifestPlaceholders["allowHttp"] = "true"
        }
        // Spielbetrieb. Noch mit dem Debug-Schlüssel signiert; vor der Weitergabe an andere eigenen Schlüssel anlegen
        release {
            isMinifyEnabled = false
            signingConfig = signingConfigs.getByName("debug")
            // Nur 64-Bit-ARM (S24); die übrigen Plattformen machten rund 168 MB der APK aus
            ndk { abiFilters += "arm64-v8a" }
        }
        // Messen und Trainingsbilder sammeln: rechnet so schnell wie Release, speichert und protokolliert wie Debug.
        // Eigene App-Kennung, daher neben Release installierbar
        create("internal") {
            initWith(getByName("release"))
            applicationIdSuffix = ".internal"
            manifestPlaceholders["appLabel"] = "Intern DM-Vision"
            manifestPlaceholders["allowHttp"] = "true"
            matchingFallbacks += "release"
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    buildFeatures {
        compose = true
        buildConfig = true
    }
}

dependencies {
    implementation(project(":vision"))
    implementation(libs.opencv.android)
    implementation(libs.onnxruntime.android)
    implementation(libs.zxing.core)

    implementation(libs.coroutines.android)

    implementation(libs.camerax.core)
    implementation(libs.camerax.camera2)
    implementation(libs.camerax.lifecycle)
    implementation(libs.camerax.view)

    implementation(platform(libs.compose.bom))
    implementation(libs.compose.ui)
    implementation(libs.compose.foundation)
    implementation(libs.compose.material3)
    implementation(libs.activity.compose)

    testImplementation(libs.junit4)
}
