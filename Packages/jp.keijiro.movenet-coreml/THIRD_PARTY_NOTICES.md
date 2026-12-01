# Google MoveNet

The compiled model in `Runtime/Plugins/macOS/MoveNetPlugin.bundle/Contents/Resources/MoveNet.mlmodelc` is derived from Google's MoveNet SinglePose Lightning v4 TensorFlow SavedModel. It is licensed under the Apache License, Version 2.0. The conversion exposes an RGB image input, preserves the model's normalization and keypoint decoder, names the output `keypoints`, and compiles the result with Apple's Core ML compiler.

[Original model](https://www.kaggle.com/models/google/movenet/tensorFlow2/singlepose-lightning/4) · [Google model card](https://storage.googleapis.com/movenet/MoveNet.SinglePose%20Model%20Card.pdf) · [Apache License 2.0](LICENSE-MoveNet.txt)
