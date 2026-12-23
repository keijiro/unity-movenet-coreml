# How a frame travels through MoveNet

One enabled `PoseDetector` owns a native session for its chosen model and compute units. A session has space for one image and one result. This bounds both memory and latency for live input. A caller can submit the current frame when the detector becomes ready, even if its source advanced several frames during prediction.

## Who owns the frame

| Session transition | Owner | What the transition guarantees |
| --- | --- | --- |
| `Loading → Idle` | Native serial queue | The model, pixel buffer and input feature provider are ready for the first frame. |
| `Idle → InFlight` | Unity main thread, through `MNBegin` | The accepted submission has exclusive use of the session's surface. |
| Within `InFlight` | Unity render thread → Metal → native serial queue | The preprocessing blit and the copy to the Core ML input run in order. The worker can start prediction once Metal signals completion. |
| `InFlight → Complete` | Native serial queue | The keypoint triples and prediction time are available together. |
| `Complete → Idle` | Unity main thread, through `MNRead` | Unity has copied the result. The detector maps the joints to source coordinates and increments `OutputVersion` before its next automatic submission. |

A load, copy or prediction error moves the native session to `Failed`. The detector exposes the message through `LastError`. A model or compute-unit change creates a fresh session. Work already queued for the old session can finish independently, and the detector polls only the current one.

The demo leaves `Input` empty and drives submission from `LateUpdate`. That gives the overlay control over which image accompanies a result. On a source switch the detector may still publish the previous prediction, so the overlay also tracks whether it is waiting for a result belonging to the selected source.

## Image and result formats

| Boundary | Representation |
| --- | --- |
| Source texture → preprocessing shader | The crop is a rectangle in bottom-left source UVs and is square in source pixels. It can extend past the image edges. |
| Metal → Core ML | A BGRA8 staging texture is copied into a Metal view of an IOSurface-backed BGRA pixel buffer. The model sees an RGB image feature named `image`, with the top row first. |
| Core ML → native plugin | The `keypoints` feature is a float32 array of shape `[1, 1, 17, 3]`. Each joint carries normalized crop coordinates in `(y, x)` order and a confidence score. |
| Native plugin → Unity | The plugin returns 17 packed triples (204 bytes) and a separate prediction time. Unity publishes positions in the original source UVs, in `BodyJoint` order. |

The submitted crop belongs to the image being predicted. The crop for the following image is a separate piece of tracking history. This distinction matters whenever an application seeks, changes streams or requests several independent poses at the same resolution. The [package API](../README.md#posedetector) describes which changes a caller must signal.

## Model variants

| Inspector setting | Input size in pixels | Resource in the native bundle (`StreamingAssets/MoveNet` on iOS) |
| --- | --- | --- |
| Lightning | 192 × 192 | `MoveNet.mlmodelc` |
| Thunder | 256 × 256 | `MoveNetThunder.mlmodelc` |

The variant is selected across three boundaries. The [converter](../Plugin/convert_model.py) establishes the image dimensions, the [detector](../Packages/jp.keijiro.movenet-coreml/Runtime/Scripts/PoseDetector.cs) allocates the matching texture, and the [native loader](../Plugin/MoveNetPlugin.mm) resolves the bundled resource and checks its image constraint. Both variants share the same result format. See the [native build instructions](NativeBuild.md) to regenerate either resource.
