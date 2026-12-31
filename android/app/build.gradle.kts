plugins { id("com.android.application") }

android {
    namespace = "com.antreaskouloumis.vitagrade"
    compileSdk = 35
    defaultConfig {
        applicationId = "com.antreaskouloumis.vitagrade"
        minSdk = 26
        targetSdk = 35
        versionCode = 1
        versionName = "0.1.0"
    }
    buildTypes {
        release {
            isMinifyEnabled = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"))
            // The same key as the eight apps, because they open their door only to an app signed with it
            signingConfig = signingConfigs.getByName("debug")
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

dependencies { testImplementation("junit:junit:4.13.2") }
