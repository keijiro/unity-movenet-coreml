#!/bin/zsh
set -euo pipefail

cd "${0:A:h}/.."
version=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)
headers="/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/Resources/PluginAPI"
bundle="Packages/jp.keijiro.movenet-coreml/Runtime/Plugins/macOS/MoveNetPlugin.bundle"
contents="$bundle/Contents"
mkdir -p "$contents/MacOS" "$contents/Resources"
cp Plugin/Info.plist "$contents/"
if (( $# )); then
    xcrun coremlcompiler compile "$1" "$contents/Resources/"
fi
[[ -d "$contents/Resources/MoveNet.mlmodelc" ]] || { echo "Supply MoveNet.mlpackage to compile the model." >&2; exit 1; }
xcrun --sdk macosx clang++ -std=c++17 -O2 -fobjc-arc -fvisibility=hidden \
    -arch arm64 -arch x86_64 -mmacosx-version-min=13.0 -bundle -I "$headers" \
    -framework Foundation -framework CoreML -framework CoreVideo -framework Metal \
    Plugin/MoveNetPlugin.mm -o "$contents/MacOS/MoveNetPlugin"
codesign --force --sign - "$bundle"
