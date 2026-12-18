#!/usr/bin/env bash
set -euo pipefail
umask 077
cd "$(dirname "$0")"
bt="${BT:-$PWD/android-16}"
jar="${ANDROID_JAR:-$PWD/android-35/android.jar}"
mkdir -p keys output
out="$(mktemp -d "$PWD/output/build_XXXXXX")"
echo "$out"
mkdir -p "$out"/{gen,classes,dex}
vision="../Assets/Thoughtss/Vision.androidlib/src/main"
python3 app/generate.py "$out"
cp -R "$vision/assets/." "$out/assets/"
if [ ! -e ort/classes.jar ]; then
  echo '04a4617a9c797cf49225595e45b5546081cb34c86ac817581141577d3b7dbfe2  model/ort.aar' | sha256sum -c
  python3 -m zipfile -e model/ort.aar ort
fi
echo "4f61307602fc089ce20488a31d4e4614e3c9753a7d6c41578c854858b183e1a9  $out/assets/expression.onnx" | sha256sum -c
if [ ! -e ar/classes.jar ]; then
  echo 'c09cd71c96ad56682f0f3b852f64454ad6e1c67377ab8cd13cd70af89d0e7246  core.aar' | sha256sum -c
  python3 -m zipfile -e core.aar ar
fi
"$bt/aapt2" compile --dir ar/res -o "$out/ar.zip"
"$bt/aapt2" compile --dir app/res -o "$out/res.zip"
"$bt/aapt2" link -o "$out/base.apk" --manifest app/AndroidManifest.xml -I "$jar" --java "$out/gen" --extra-packages com.google.ar.core -A "$out/assets" "$out/ar.zip" "$out/res.zip"
java -m jdk.compiler/com.sun.tools.javac.Main -source 8 -target 8 -encoding UTF-8 -Xlint:-options -bootclasspath "$jar:$bt/core-lambda-stubs.jar" -cp ar/classes.jar:ort/classes.jar -d "$out/classes" "$out/gen"/com/google/ar/core/R.java "$out/gen"/com/thoughtss/playtest/R.java app/src/*.java "$out/src/"*.java "$vision"/java/com/thoughtss/vision/*.java
java -m jdk.jartool/sun.tools.jar.Main cf "$out/game.jar" -C "$out/classes" .
"$bt/d8" --lib "$jar" --min-api 26 --output "$out/dex" "$out/game.jar" ar/classes.jar ort/classes.jar
python3 - "$out" <<'PY'
import sys,zipfile
from pathlib import Path
out=Path(sys.argv[1])
with zipfile.ZipFile(out/'base.apk','a',zipfile.ZIP_DEFLATED) as z:
    for f in sorted((out/'dex').glob('*.dex')):z.write(f,f.name)
    for f in sorted(Path('ort/jni').glob('*/*.so')):z.write(f,'lib/'+f.parent.name+'/'+f.name)
    for f in sorted(Path('ar/jni').glob('*/*.so')):z.write(f,'lib/'+f.parent.name+'/'+f.name)
PY
"$bt/zipalign" -f -P 16 4 "$out/base.apk" "$out/aligned.apk"
if [ ! -e keys/playtest.p12 ]; then
  python3 -c 'import secrets;print(secrets.token_hex(24))' > keys/private.txt
  keytool -genkeypair -storetype PKCS12 -keystore keys/playtest.p12 -alias playtest -storepass:file keys/private.txt -keypass:file keys/private.txt -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Thoughtss Test"
fi
apk="$out/Thoughtss-Test-1.4.5.apk"
"$bt/apksigner" sign --ks keys/playtest.p12 --ks-pass file:keys/private.txt --v4-signing-enabled false --out "$apk" "$out/aligned.apk"
"$bt/apksigner" verify --verbose --print-certs "$apk"
"$bt/zipalign" -c -P 16 4 "$apk"
"$bt/aapt" dump badging "$apk" | grep -E '^package:|^sdkVersion:|^targetSdkVersion:|^uses-permission|^native-code|^launchable|^application-label:'
cp "$apk" output/
echo "APK $apk"
