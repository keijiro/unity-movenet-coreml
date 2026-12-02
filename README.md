# MoveNet Core ML for Unity

This macOS Unity plugin estimates one person's 17 body keypoints from a texture using Google's MoveNet SinglePose v4. The package includes the native Metal plugin and the compiled Lightning and Thunder Core ML models.

## Running the demo

Open [Assets/Main.unity](Assets/Main.unity) in Unity **6000.7.0b11** on macOS 13 or later with Metal. Use the project's downloader to fetch the sample videos, then press Play. The URP scene draws the estimated skeleton over the frame that produced it and shows the Core ML prediction time in milliseconds.

Use the model dropdown to switch between Lightning (192 × 192, the default) and Thunder (256 × 256) during playback.

For video and webcam input, the demo starts with the full frame and then crops around the previous pose. It returns to the full frame when the model loses the torso. The overlay uses the original image coordinates throughout.

Use the compute units dropdown to switch between **All (Automatic)**, **CPU Only**, **CPU + GPU**, and **CPU + Neural Engine** during playback. Core ML assigns supported operations to the Neural Engine and can run other operations on the CPU.

To measure ANE activity on Apple silicon, keep the model and source fixed, then use the Neural Engine track to record **CPU Only** and **CPU + Neural Engine**. [Instruments Core ML template](https://developer.apple.com/videos/play/wwdc2022/10027/)

Use the source dropdown to switch between looping videos and connected webcams. To try your own movie, put an MP4 in `Assets/StreamingAssets` (subfolders are supported) before starting the scene. Selecting a webcam requests camera access if needed. The demo remembers the last source.

## Project layout

| Path | Contents |
| --- | --- |
| `Packages/jp.keijiro.movenet-coreml/` | Installable UPM package, C# API, preprocessing shader and macOS universal bundle |
| `Plugin/` | Objective-C++ source, native build script and reproducible model conversion |
| `Assets/` | Demo scene, example overlay and Play Mode integration tests |
| `Docs/` | [Runtime architecture and model formats](Docs/Architecture.md) and [native build instructions](Docs/NativeBuild.md) |

To install in another project, choose **Package Manager → Install package from disk** and select the embedded package's `package.json`. See the [component API and frame lifecycle](Packages/jp.keijiro.movenet-coreml/README.md).

The test video, `8929214-hd_1920_1080_30fps.mp4`, is [Woman Dancing on the Street by RDNE Stock project on Pexels](https://www.pexels.com/video/woman-dancing-on-the-street-8929214/). Model credits and license terms are in the [package notices](Packages/jp.keijiro.movenet-coreml/THIRD_PARTY_NOTICES.md).
