# MoveNet Core ML for Unity

This macOS Unity plugin estimates one person's 17 body keypoints from a texture using Google's MoveNet SinglePose Lightning v4. The package includes the native Metal plugin and the compiled Core ML model.

## Running the demo

Open [Assets/Main.unity](Assets/Main.unity) in Unity **6000.7.0b11** on macOS 13 or later with Metal, then press Play. The URP scene shows the model input and its estimated skeleton side by side, with the Core ML inference time in milliseconds.

Use the source dropdown to switch between the included looping MP4, the sample photo and connected webcams. To try your own movie, put an MP4 in `Assets/StreamingAssets` (subfolders are supported) before starting the scene. Selecting a webcam requests camera access if needed. The demo remembers the last source.

## Project layout

| Path | Contents |
| --- | --- |
| `Packages/jp.keijiro.movenet-coreml/` | Installable UPM package, C# API, preprocessing shader and macOS universal bundle |
| `Plugin/` | Objective-C++ source, native build script and reproducible model conversion |
| `Assets/` | Demo scene, example overlay and Play Mode integration test |

To install in another project, choose **Package Manager → Install package from disk** and select the embedded package's `package.json`. See the [component API and frame lifecycle](Packages/jp.keijiro.movenet-coreml/README.md) and [native build instructions](Plugin/README.md).

The bundled test video pans across the sample photograph. The photograph of astronaut Eileen Collins is from NASA, distributed in [scikit-image's example data](https://scikit-image.org/docs/stable/api/skimage.data.html#skimage.data.astronaut). Model credits and license terms are in the [package notices](Packages/jp.keijiro.movenet-coreml/THIRD_PARTY_NOTICES.md).
