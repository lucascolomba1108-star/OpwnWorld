#!/bin/bash
# Dependências para um diretório de trabalho separado do repositório.
set -euo pipefail
mkdir -p "$1"
cd "$1"
m=https://repo.maven.apache.org/maven2
g=https://dl.google.com/dl/android/maven2/com/android/tools
curl -fsSL "$m/com/google/android/android/4.1.1.4/android-4.1.1.4.jar" -o android.jar
curl -fsSL "$m/org/eclipse/jdt/ecj/3.36.0/ecj-3.36.0.jar" -o ecj.jar
curl -fsSL "$g/build/aapt2/8.5.2-11315950/aapt2-8.5.2-11315950-linux.jar" -o aapt.jar
curl -fsSL "$g/r8/8.5.35/r8-8.5.35.jar" -o r8.jar
curl -fsSL "$g/build/apksig/8.5.2/apksig-8.5.2.jar" -o sign.jar
curl -fsSL https://registry.npmjs.org/three/-/three-0.160.0.tgz | tar xz package/build/three.min.js package/LICENSE
unzip -o aapt.jar aapt2
chmod +x aapt2
