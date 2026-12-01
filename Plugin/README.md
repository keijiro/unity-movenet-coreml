# Building the native plugin

The UPM package already contains the compiled models and a signed macOS universal bundle. To rebuild the native code, install Xcode and the Unity Editor version in `ProjectSettings/ProjectVersion.txt`, then run this from the project root.

```sh
Plugin/build.sh
```

## Regenerating the bundled models

These commands use Python 3.11, TensorFlow 2.15.1 and coremltools 8.3.0. The source archive SHA-256 values are listed below.

| Variant | SHA-256 |
| --- | --- |
| Lightning v4 | `8a84714411011f5996231aa84e15488c4d6d2a394af872a6ca167a383ffb03c8` |
| Thunder v4 | `7ef04dc4d8f55b01375d93a27da2160394b7e7a8b1ebf01a1f71c19793098c8c` |

```sh
work=$(mktemp -d)
curl -fL 'https://www.kaggle.com/api/v1/models/google/movenet/tensorFlow2/singlepose-lightning/4/download' -o "$work/lightning.tar.gz"
curl -fL 'https://www.kaggle.com/api/v1/models/google/movenet/tensorFlow2/singlepose-thunder/4/download' -o "$work/thunder.tar.gz"
mkdir "$work/lightning" "$work/thunder"
tar -xzf "$work/lightning.tar.gz" -C "$work/lightning"
tar -xzf "$work/thunder.tar.gz" -C "$work/thunder"
uv venv --python 3.11 "$work/venv"
uv pip install --python "$work/venv/bin/python" tensorflow==2.15.1 coremltools==8.3.0
"$work/venv/bin/python" Plugin/convert_model.py "$work/lightning" "$work/MoveNet.mlpackage" --variant lightning
"$work/venv/bin/python" Plugin/convert_model.py "$work/thunder" "$work/MoveNetThunder.mlpackage" --variant thunder
Plugin/build.sh "$work/MoveNet.mlpackage" "$work/MoveNetThunder.mlpackage"
```

The conversion uses float16 for the feature extractor and prediction heads so Core ML can run them on the Neural Engine. The pose decoder and the keypoint output use float32. Core ML assigns operations at runtime according to the selected compute units. Reopen the Unity Editor after replacing a native plugin that has already been loaded.
