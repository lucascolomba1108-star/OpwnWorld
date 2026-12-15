#!/bin/bash
set -euo pipefail
src="$(cd "$(dirname "$0")" && pwd)"
cd "$1"
: "${TEST_PASS:?Defina TEST_PASS para assinatura de teste}"
python3 "$src/build.py" package assets
mkdir -p classes
java -jar ecj.jar -8 -proc:none -cp android.jar -d classes "$src/Main.java"
java -cp r8.jar com.android.tools.r8.D8 --min-api 26 --lib android.jar --output . classes/br/opwnworld/playtest/*.class
./aapt2 link -I android.jar --manifest "$src/AndroidManifest.xml" --min-sdk-version 26 --target-sdk-version 34 -A assets -o base.apk
zip -q base.apk classes.dex
if [ ! -f test.p12 ]; then
  keytool -genkeypair -storetype PKCS12 -keystore test.p12 -storepass:env TEST_PASS -alias test -keyalg RSA -keysize 2048 -validity 3660 -dname "CN=OpwnWorld Test"
fi
java -jar ecj.jar -17 -proc:none -cp sign.jar -d . "$src/Sign.java"
java -cp .:sign.jar Sign "$2"
