"""Convert Google's MoveNet SinglePose Lightning v4 SavedModel to a Core ML image model."""
import argparse
from pathlib import Path

import coremltools as ct
import tensorflow as tf
from tensorflow.python.framework.convert_to_constants import convert_variables_to_constants_v2


def convert(saved_model, output):
    loaded = tf.saved_model.load(str(saved_model))
    original = loaded.signatures["serving_default"]
    frozen = convert_variables_to_constants_v2(original)
    graph = frozen.graph.as_graph_def()

    # An RGB image feature supplies 0..255 floats. Enter immediately after
    # Google's int32-to-float cast, preserving the original normalization and decoder.
    @tf.function(input_signature=[tf.TensorSpec([1, 192, 192, 3], tf.float32, "image")])
    def predict(image):
        pose, = tf.import_graph_def(
            graph, input_map={"StatefulPartitionedCall/Cast:0": image},
            return_elements=[frozen.outputs[0].name], name="movenet"
        )
        return tf.identity(pose, name="keypoints")

    model = ct.convert(
        [predict.get_concrete_function()], source="tensorflow",
        inputs=[ct.ImageType(name="image", shape=(1, 192, 192, 3), channel_first=False)],
        minimum_deployment_target=ct.target.macOS13,
        compute_precision=ct.precision.FLOAT32, skip_model_load=True,
    )
    spec = model.get_spec()
    ct.utils.rename_feature(spec, spec.description.output[0].name, "keypoints")
    result = ct.models.MLModel(spec, weights_dir=model.weights_dir, skip_model_load=True)
    result.author = "Google"
    result.license = "Apache-2.0"
    result.short_description = "MoveNet SinglePose Lightning v4. Keypoints are (y, x, confidence)."
    result.save(str(output))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("saved_model", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    convert(args.saved_model, args.output)
