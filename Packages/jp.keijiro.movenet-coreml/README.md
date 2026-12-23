# MoveNet Core ML Package for Unity

![MoveNet tracking a street dancer’s joints through a leap](https://raw.githubusercontent.com/keijiro/unity-movenet-coreml/main/Docs/Demo.gif)

This Unity package uses Core ML and Metal on macOS and iOS to estimate 17 body
keypoints for one person in a texture. It includes both Lightning and Thunder variants
of Google's MoveNet SinglePose v4.

## Running the demo

Open the repository project in Unity `6000.7.1f1`, download the sample videos when
prompted, then open [Assets/Main.unity][scene] and press Play.
The Editor and standalone player require Metal and macOS 13 or later. To try the
demo on an iPhone or iPad, switch the build target to iOS and build the scene.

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

Download the signed `.tgz` from [GitHub Releases][releases]. In a Unity 6.7
project, open Package Manager, choose **Install package from tarball**, and
select the downloaded file. It includes the native plugin and both compiled
models. To install from a local checkout, choose **Install package from disk**
and select `Packages/jp.keijiro.movenet-coreml/package.json`.

## PoseDetector

Add `MoveNet.CoreML.PoseDetector` to a GameObject. Assign a regular 2D texture
or RenderTexture to `Input` for continuous inference. The model loads
asynchronously. The component accepts one frame at a time and publishes its
result on the Unity main thread.

Select the model in the **Model** field in the Inspector or set
`detector.Model = MoveNet.CoreML.MoveNetModel.Thunder` on the main thread. The
default is `Lightning`.

Select **Compute Units** in the Inspector or set `detector.ComputeUnits =
MoveNet.CoreML.MoveNetComputeUnits.CpuAndNeuralEngine` on the main thread. The
default is **All (Automatic)**. The other options are **CPU Only**, **CPU +
GPU**, and **CPU + Neural Engine**. The last option permits Core ML to use the
ANE on supported hardware and to run other operations on the CPU.

You can change either setting while the component is enabled. `IsReady`
becomes true after the new configuration loads, and the most recent result
stays available until it publishes a pose.

For explicit frame selection, leave `Input` empty and call `Process(texture)`
on the main thread. A return value of `true` means the GPU preprocessing was
queued. `false` means the detector is unavailable, busy, or the source is
invalid. `IsReady` reports whether a new frame can be submitted. Check
`LastError` for platform, model or inference failures.

Enable **Track Pose** in the Inspector or set `detector.TrackPose = true` for
consecutive frames of one subject. The first inference uses the full frame.
Each completed pose sets a square crop for the next submission using the hips,
shoulders and other confident joints. When the torso is lost or the crop
becomes too large, the next submission uses the full frame again. Tracking is
off by default. [MoveNet video cropping
algorithm](https://www.tensorflow.org/hub/tutorials/movenet#video_image_sequence_example)

Call `detector.ResetTracking()` on the main thread when seeking or switching
streams through `Process`, even if the new stream has the same dimensions.
Alternating textures from the same stream can share tracking history. Changing
the assigned `Input`, changing frame dimensions or restarting the model
session resets the crop automatically. A pending prediction still publishes
its original coordinates after a reset, and the next frame starts with the
full image.

Read the latest result after `OutputVersion` changes. Zero means the component
has yet to publish a pose since it was enabled. This example moves a
GameObject when the detector publishes a confident nose position. It uses a
`PoseDetector detector` field and a `ulong lastVersion` field.

```csharp
void Update()
{
    if (detector.OutputVersion == lastVersion) return;
    lastVersion = detector.OutputVersion;
    var nose = detector.Keypoints[(int)MoveNet.CoreML.BodyJoint.Nose];
    if (nose.Confidence >= 0.3f)
        transform.position = new Vector3(nose.Position.x, nose.Position.y, 0);
}
```

`Keypoints` is a read-only view of the latest 17 results in MoveNet order.
Copy the points if you need to keep a particular pose across updates.
`Position` uses normalized source UV coordinates, with the origin at the
bottom left. Positions in the padded part of the model input can fall outside
the source rectangle. Confidence ranges from zero to one. `InferenceTime`
measures the completed Core ML prediction in milliseconds.

## Performance

Median `InferenceTime` in milliseconds, measured in a release build of the demo
tracking a 1080p 30 fps video:

| Device | Model | All | CPU Only | CPU + GPU | CPU + Neural Engine |
| --- | --- | --- | --- | --- | --- |
| MacBook Pro (M4 Max), macOS 27.3 | Lightning | 2.0 | 6.2 | 6.2 | 2.0 |
| | Thunder | 5.7 | 8.3 | 7.8 | 3.2 |
| iPhone 15 Pro Max (A17 Pro), iOS 27.2.1 | Lightning | 8.2 | 8.7 | 10.0 | 7.8 |
| | Thunder | 10.2 | 10.1 | 20.2 | 10.1 |
| iPad (A16), iPadOS 27.2.1 | Lightning | 4.5 | 12.7 | 14.5 | 4.5 |
| | Thunder | 6.8 | 13.8 | 36.9 | 6.9 |

Each value averages the medians of two runs of 300 frames, taken after 60
warm-up frames. **All** and **CPU + Neural Engine** are the fastest choices on
every device tested, except for Thunder on the Mac, where **All** takes
noticeably longer than **CPU + Neural Engine**. CPU + GPU is the slowest choice
on iOS.

## Platform requirements

The macOS native bundle contains both the arm64 and x86_64 executable slices
and the compiled Lightning and Thunder models. Unity includes it in macOS
players automatically. The package requires Unity 6.7, Metal and macOS 13 or
later.

On iOS, Unity links an arm64 static library into the app, and the package's
build processor copies the compiled models from the macOS bundle into
`StreamingAssets/MoveNet`. The iOS player requires iOS 16 or later and runs on
devices only, not in the Simulator.

## License and attribution

The project code and the bundled [Google MoveNet SinglePose models][notices]
are licensed under the [Apache License, Version 2.0](LICENSE).
See the [native build instructions][build] to reproduce the conversion and
the [runtime architecture][architecture] for how Unity passes frames to Core ML.

The sample videos and the footage used in the demo GIF are covered by the
[Pexels License][pexels]. The GIF features [*Woman Dancing on the Street*
by RDNE Stock project][video].

[scene]: https://github.com/keijiro/unity-movenet-coreml/blob/main/Assets/Main.unity
[architecture]: https://github.com/keijiro/unity-movenet-coreml/blob/main/Docs/Architecture.md
[build]: https://github.com/keijiro/unity-movenet-coreml/blob/main/Docs/NativeBuild.md
[instruments]: https://developer.apple.com/videos/play/wwdc2022/10027/
[notices]: https://github.com/keijiro/unity-movenet-coreml/blob/main/Packages/jp.keijiro.movenet-coreml/THIRD_PARTY_NOTICES.md
[pexels]: https://www.pexels.com/license/
[video]: https://www.pexels.com/video/woman-dancing-on-the-street-8929214/
[releases]: https://github.com/keijiro/unity-movenet-coreml/releases
