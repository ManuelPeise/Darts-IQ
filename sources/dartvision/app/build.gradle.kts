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
        versionCode = 1
        versionName = "0.1.0"
    }

    buildTypes {
        // Release zum Messen der Geschwindigkeit (Debug-Builds rechnen auf Android deutlich langsamer);
        // mit dem Debug-Schlüssel signiert, damit installRelease ohne eigenen Schlüssel geht
        release {
            isMinifyEnabled = false
            signingConfig = signingConfigs.getByName("debug")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    buildFeatures {
        compose = true
    }
}

dependencies {
    implementation(project(":vision"))
    implementation(libs.opencv.android)
    implementation(libs.onnxruntime.android)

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
