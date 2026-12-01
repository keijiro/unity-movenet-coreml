# Building the native plugin

The UPM package already contains the compiled model and a signed macOS universal bundle. To rebuild the native code, install Xcode and the Unity Editor version in `ProjectSettings/ProjectVersion.txt`, then run this from the project root.

```sh
Plugin/build.sh
```

## Regenerating the bundled model

These commands use Python 3.11, TensorFlow 2.15.1 and coremltools 8.3.0. The source archive SHA-256 is `8a84714411011f5996231aa84e15488c4d6d2a394af872a6ca167a383ffb03c8`.

```sh
work=$(mktemp -d)
curl -fL 'https://www.kaggle.com/api/v1/models/google/movenet/tensorFlow2/singlepose-lightning/4/download' -o "$work/lightning.tar.gz"
mkdir "$work/model"
tar -xzf "$work/lightning.tar.gz" -C "$work/model"
uv venv --python 3.11 "$work/venv"
uv pip install --python "$work/venv/bin/python" tensorflow==2.15.1 coremltools==8.3.0
"$work/venv/bin/python" Plugin/convert_model.py "$work/model" "$work/MoveNet.mlpackage"
Plugin/build.sh "$work/MoveNet.mlpackage"
```

The conversion keeps float32 precision for the network and decoder. Core ML selects compute units at runtime. Reopen the Unity Editor after replacing a native plugin that has already been loaded.
