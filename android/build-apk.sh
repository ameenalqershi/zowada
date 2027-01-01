#!/usr/bin/env bash
# Builds the three APKs without Gradle, Google Maven or Android Studio, using Debian/Ubuntu packages only:
#   apt install aapt apksigner zipalign dalvik-exchange android-sdk-platform-23 android-framework-res default-jdk
# Android Studio users can open this folder and use the Gradle build instead.
set -euo pipefail
cd "$(dirname "$0")"
export JAVA_TOOL_OPTIONS=; unset JAVA_TOOL_OPTIONS
SDK=/usr/lib/android-sdk/platforms/android-23/android.jar
RES=/usr/share/android-framework-res/framework-res.apk
WEB=../backend/src/Zowada.Api/wwwroot
KEY=keystore/demo.jks; PASS=${KEYSTORE_PASS:-zowada-demo}
# The signing key is never in the repository; a test key is made on first use. Keep your own release key safe and backed up.
if [ ! -f "$KEY" ]; then
  mkdir -p keystore
  keytool -genkeypair -keystore "$KEY" -storepass "$PASS" -keypass "$PASS" -alias demo -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Zowada Test" 2>/dev/null
  echo "created a new test key: android/$KEY"
fi
OUT=../dist; mkdir -p "$OUT" "$WEB/downloads"
for APP in customer captain admin; do
  B=build/$APP; rm -rf "$B"; mkdir -p "$B"/{gen,classes,stubs,res,assets/www}
  [ -f "$WEB/$APP/index.html" ] || { echo "Run 'npm run build' in ../apps first"; exit 1; }
  cp -r "$WEB/$APP/." "$B/assets/www/"
  python3 tools/merge_manifest.py app/src/main/AndroidManifest.xml app/src/$APP/AndroidManifest.xml "$B/AndroidManifest.xml"
  aapt package -f -m -J "$B/gen" --custom-package com.zowada.app --rename-manifest-package "com.zowada.$APP" \
    --min-sdk-version 24 --target-sdk-version 35 --version-code 3 --version-name 1.2.0 \
    -M "$B/AndroidManifest.xml" -S app/src/$APP/res -S app/src/main/res -A "$B/assets" -0 webp -0 woff2 -I "$RES" -F "$B/app.apk" --auto-add-overlay
  javac -nowarn --release 8 -cp "$SDK" -d "$B/stubs" tools/stubs/android/webkit/*.java 2>/dev/null
  javac -nowarn -Xlint:-options -source 8 -target 8 -bootclasspath "$SDK" -cp "$B/stubs" -d "$B/classes" $(find app/src/main/java "$B/gen" -name '*.java') 2>&1 | grep -v '^Note' || true
  dalvik-exchange --dex --min-sdk-version=24 --output="$B/classes.dex" "$B/classes"
  (cd "$B" && aapt add app.apk classes.dex >/dev/null)
  zipalign -f 4 "$B/app.apk" "$B/aligned.apk"
  apksigner sign --ks "$KEY" --ks-pass "pass:$PASS" --v1-signing-enabled true --v2-signing-enabled true --out "$OUT/zowada-$APP.apk" "$B/aligned.apk"
  rm -f "$OUT/zowada-$APP.apk.idsig"
  cp "$OUT/zowada-$APP.apk" "$WEB/downloads/"
  echo "built dist/zowada-$APP.apk"
done
