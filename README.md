# MoveNet Core ML Package for Unity

![MoveNet tracking a street dancer’s joints through a leap](Docs/Demo.gif)

This macOS Unity package uses Core ML and Metal to estimate 17 body keypoints
for one person in a texture. It includes both Lightning and Thunder variants
of Google's MoveNet SinglePose v4.

## Running the demo

Open the project in Unity `6000.7.0b11`, download the sample videos when
prompted, then open [Assets/Main.unity](Assets/Main.unity) and press Play.
The Editor and standalone player require Metal and macOS 13 or later.

Choose a video or webcam from the source dropdown. To use your own video,
place an MP4 in `Assets/StreamingAssets` or a subfolder before starting the
scene. The demo overlays each skeleton on the frame that produced it and
displays the Core ML prediction time in milliseconds.

Use the model dropdown to compare Lightning (192 × 192, the default) and
Thunder (256 × 256). The compute units dropdown selects which processors
Core ML may use. To measure Neural Engine activity on Apple silicon, keep
the video and model fixed and compare **CPU Only** with **CPU + Neural
Engine** in [Instruments][instruments].

## Installing the package in your project

In a Unity 6.7 project, open Package Manager and choose **Install package
from disk**. Select `Packages/jp.keijiro.movenet-coreml/package.json` from
a local checkout of this repository. The package includes the native plugin
and both compiled models.

## PoseDetector

Add `MoveNet.CoreML.PoseDetector` to a GameObject and assign a 2D texture
or RenderTexture to its **Input** for continuous inference. For a video or
webcam, enable **Track Pose** to crop around the previous pose. The detector
starts with the full frame and returns to it when it loses the torso.

Read `Keypoints` when `OutputVersion` changes. Each keypoint has a confidence
score from 0 to 1 and a position in the original texture's UV coordinates,
with the origin at the bottom left. This example logs the left wrist's
position when its confidence reaches 0.3.

```csharp
var wrist = detector.Keypoints[(int)MoveNet.CoreML.BodyJoint.LeftWrist];
if (wrist.Confidence >= 0.3f)
    Debug.Log(wrist.Position);
```

To submit individual frames, leave **Input** empty and call
`detector.Process(texture)` on the main thread. A return value of `true`
means the detector accepted the frame. See the [component API][api] for
readiness, result lifetime and tracking resets.

## License and attribution

The project code and the bundled [Google MoveNet SinglePose models][notices]
are licensed under the [Apache License, Version 2.0](LICENSE).
See the [native build instructions][build] to reproduce the conversion and
the [runtime architecture][architecture] for how Unity passes frames to Core ML.

The sample videos and the footage used in the demo GIF are covered by the
[Pexels License][pexels]. The GIF features [*Woman Dancing on the Street*
by RDNE Stock project][video].

[api]: Packages/jp.keijiro.movenet-coreml/README.md
[architecture]: Docs/Architecture.md
[build]: Docs/NativeBuild.md
[instruments]: https://developer.apple.com/videos/play/wwdc2022/10027/
[notices]: Packages/jp.keijiro.movenet-coreml/THIRD_PARTY_NOTICES.md
[pexels]: https://www.pexels.com/license/
[video]: https://www.pexels.com/video/woman-dancing-on-the-street-8929214/
