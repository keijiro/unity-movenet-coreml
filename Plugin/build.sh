#!/bin/zsh
set -euo pipefail

cd "${0:A:h}/.."
version=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)
headers="/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/Resources/PluginAPI"
bundle="Packages/jp.keijiro.movenet-coreml/Runtime/Plugins/macOS/MoveNetPlugin.bundle"
contents="$bundle/Contents"
mkdir -p "$contents/MacOS" "$contents/Resources"
cp Plugin/Info.plist "$contents/"
# coremlcompiler derives the resource directory name from the input basename.
# Accept only names the native loader can resolve in the finished bundle.
for model in "$@"; do
    case "${model:t}" in
        MoveNet.mlpackage|MoveNetThunder.mlpackage) ;;
        *) echo "Expected MoveNet.mlpackage or MoveNetThunder.mlpackage: $model" >&2; exit 1 ;;
    esac
    xcrun coremlcompiler compile "$model" "$contents/Resources/"
done
# A native-only rebuild reuses the checked-in models. Both choices must still
# be present even when the caller regenerates just one of them.
for model in MoveNet MoveNetThunder; do
    [[ -d "$contents/Resources/$model.mlmodelc" ]] || { echo "Supply $model.mlpackage to compile the model." >&2; exit 1; }
done
xcrun --sdk macosx clang++ -std=c++17 -O2 -fobjc-arc -fvisibility=hidden \
    -arch arm64 -arch x86_64 -mmacosx-version-min=13.0 -bundle -I "$headers" \
    -framework Foundation -framework CoreML -framework CoreVideo -framework Metal \
    Plugin/MoveNetPlugin.mm -o "$contents/MacOS/MoveNetPlugin"
codesign --force --sign - "$bundle"

# iOS links plugins statically into UnityFramework. The models stay in the
# macOS bundle, and the package's build processor copies them into the app.
ios="Packages/jp.keijiro.movenet-coreml/Runtime/Plugins/iOS"
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
object="$work/MoveNetPlugin.o"
mkdir -p "$ios"
xcrun --sdk iphoneos clang++ -std=c++17 -O2 -fobjc-arc -fvisibility=hidden \
    -arch arm64 -miphoneos-version-min=16.0 -c -I "$headers" \
    Plugin/MoveNetPlugin.mm -o "$object"
rm -f "$ios/libMoveNetPlugin.a"
xcrun libtool -static -o "$ios/libMoveNetPlugin.a" "$object"
