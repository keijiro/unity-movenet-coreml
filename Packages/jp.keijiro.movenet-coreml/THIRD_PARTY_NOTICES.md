# Google MoveNet

The `MoveNet.mlmodelc` and `MoveNetThunder.mlmodelc` resources in `Runtime/Plugins/macOS/MoveNetPlugin.bundle/Contents/Resources/` (copied into `StreamingAssets/MoveNet/` in iOS players) are derived from Google's MoveNet SinglePose Lightning v4 and Thunder v4 TensorFlow SavedModels, respectively. Both are licensed under the Apache License, Version 2.0. The conversion exposes an RGB image input, preserves each model's normalization and keypoint decoder, names the output `keypoints`, and compiles the result with Apple's Core ML compiler.

[Original Lightning model](https://www.kaggle.com/models/google/movenet/tensorFlow2/singlepose-lightning/4) · [Original Thunder model](https://www.kaggle.com/models/google/movenet/tensorFlow2/singlepose-thunder/4) · [Google model card](https://storage.googleapis.com/movenet/MoveNet.SinglePose%20Model%20Card.pdf) · [Apache License 2.0](LICENSE)
