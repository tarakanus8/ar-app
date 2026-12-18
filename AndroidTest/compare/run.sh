#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
project="$(cd ../.. && pwd)"
mkdir -p classes
python3 ../app/generate.py generated
python3 instrument.py "$project"
mcs -langversion:7.2 -warnaserror+ -out:Trace.exe Models.cs FaceReactions_trace.cs Check.cs
mono Trace.exe
java -m jdk.compiler/com.sun.tools.javac.Main -d classes generated/src/FaceReactions.java ../app/test/Compare.java ../app/test/ReadoutTest.java
java -cp classes com.thoughtss.playtest.Compare mesh.bin

java -cp classes com.thoughtss.playtest.ReadoutTest

java -m jdk.compiler/com.sun.tools.javac.Main -d classes "$project"/Assets/Thoughtss/Vision.androidlib/src/main/java/com/thoughtss/vision/{FaceCrop,ExpressionFilter}.java ../app/test/VisionTest.java
java -cp classes com.thoughtss.vision.VisionTest
