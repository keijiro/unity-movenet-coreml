# MoveNet Core ML for Unity

This macOS Unity plugin estimates one person's 17 body keypoints from a texture using Google's MoveNet SinglePose Lightning v4. The package includes the native Metal plugin and the compiled Core ML model.

Open this project with Unity **6000.7.0b11**, open `Assets/Main.unity`, and press Play to see the estimated pose on the sample photograph. To try another source, assign a texture or RenderTexture to **Pose preview → Pose Detector → Input**. The package requires macOS 13 or later and Metal.

## Project layout

| Path | Contents |
| --- | --- |
| `Packages/jp.keijiro.movenet-coreml/` | Installable UPM package, C# API, preprocessing shader and macOS universal bundle |
| `Plugin/` | Objective-C++ source, native build script and reproducible model conversion |
| `Assets/` | Demo scene, example overlay and Play Mode integration test |

To install in another project, choose **Package Manager → Install package from disk** and select the embedded package's `package.json`. See the [component API and frame lifecycle](Packages/jp.keijiro.movenet-coreml/README.md) and [native build instructions](Plugin/README.md).

The sample photograph of astronaut Eileen Collins is from NASA, distributed in [scikit-image's example data](https://scikit-image.org/docs/stable/api/skimage.data.html#skimage.data.astronaut). Model credits and license terms are in the [package notices](Packages/jp.keijiro.movenet-coreml/THIRD_PARTY_NOTICES.md).
