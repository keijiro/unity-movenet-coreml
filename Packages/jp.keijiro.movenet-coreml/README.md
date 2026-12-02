# MoveNet Core ML

Add `MoveNet.CoreML.PoseDetector` to a GameObject. Assign a regular 2D texture or RenderTexture to `Input` for continuous inference. The model loads asynchronously. The component accepts one frame at a time and publishes its result on the Unity main thread.

Select the model in the **Model** field in the Inspector or set `detector.Model = MoveNet.CoreML.MoveNetModel.Thunder` on the main thread. The default is `Lightning`.

Select **Compute Units** in the Inspector or set `detector.ComputeUnits = MoveNet.CoreML.MoveNetComputeUnits.CpuAndNeuralEngine` on the main thread. The default is **All (Automatic)**. The other options are **CPU Only**, **CPU + GPU**, and **CPU + Neural Engine**. The last option permits Core ML to use the ANE on supported hardware and to run other operations on the CPU.

You can change either setting while the component is enabled. `IsReady` becomes true after the new configuration loads, and the most recent result stays available until it publishes a pose.

For explicit frame selection, leave `Input` empty and call `Process(texture)` on the main thread. A return value of `true` means the GPU preprocessing was queued. `false` means the detector is unavailable, busy, or the source is invalid. `IsReady` reports whether a new frame can be submitted. Check `LastError` for platform, model or inference failures.

Enable **Track Pose** in the Inspector or set `detector.TrackPose = true` for consecutive frames of one subject. The first inference uses the full frame. Each completed pose sets a square crop for the next submission using the hips, shoulders and other confident joints. When the torso is lost or the crop becomes too large, the next submission uses the full frame again. Tracking is off by default. [MoveNet video cropping algorithm](https://www.tensorflow.org/hub/tutorials/movenet#video_image_sequence_example)

Call `detector.ResetTracking()` on the main thread when seeking or switching streams through `Process`, even if the new stream has the same dimensions. Alternating textures from the same stream can share tracking history. Changing the assigned `Input`, changing frame dimensions or restarting the model session resets the crop automatically. A pending prediction still publishes its original coordinates after a reset, and the next frame starts with the full image.

Read the latest result after `OutputVersion` changes. Zero means the component has yet to publish a pose since it was enabled. For example, in a MonoBehaviour with a `PoseDetector detector` field and a `ulong lastVersion` field:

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

`Keypoints` is a read-only view of the latest 17 results in MoveNet order. Copy the points if you need to keep a particular pose across updates. `Position` uses normalized source UV coordinates, with the origin at the bottom left. Positions in the padded part of the model input can fall outside the source rectangle. Confidence ranges from zero to one. `InferenceTime` measures the completed Core ML prediction in milliseconds.

## Platform requirements

The macOS native bundle contains both the arm64 and x86_64 executable slices and the compiled Lightning and Thunder models. Unity includes it in macOS players automatically. The package requires Unity 6.7, Metal and macOS 13 or later.

## License

This package is licensed under the [Apache License, Version 2.0](LICENSE). See the [third-party notices](THIRD_PARTY_NOTICES.md) for the original MoveNet models and a description of their conversion to Core ML.
