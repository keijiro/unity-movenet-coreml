"""Convert a Google MoveNet SinglePose v4 SavedModel to a Core ML image model."""
import argparse
from pathlib import Path

import coremltools as ct
import numpy as np
import tensorflow as tf
from tensorflow.python.framework.convert_to_constants import convert_variables_to_constants_v2


NETWORK_OP_PREFIXES = tuple("movenet/StatefulPartitionedCall/" + scope for scope in (
    "center_net_mobile_net_v2fpn_feature_extractor/",
    "center_0/", "kpt_heatmap_0/", "kpt_regress_0/", "kpt_offset_0/",
))


def use_float16(op):
    # Half precision lets Core ML place convolutions and prediction heads on
    # the Neural Engine. Keep peak selection in float32 because rounding can
    # change which heatmap location wins, moving the joint to another pixel.
    return op.op_type == "conv" or op.name.startswith(NETWORK_OP_PREFIXES)


def convert(saved_model, output, variant):
    size = {"lightning": 192, "thunder": 256}[variant]
    shape = (1, size, size, 3)
    loaded = tf.saved_model.load(str(saved_model))
    original = loaded.signatures["serving_default"]
    frozen = convert_variables_to_constants_v2(original)
    if tuple(frozen.inputs[0].shape) != shape:
        raise ValueError(f"Expected {shape} input for {variant}, got {frozen.inputs[0].shape}.")
    graph = frozen.graph.as_graph_def()

    # An RGB image feature supplies 0..255 floats. Enter immediately after
    # Google's int32-to-float cast, preserving the original normalization and decoder.
    @tf.function(input_signature=[tf.TensorSpec(shape, tf.float32, "image")])
    def predict(image):
        pose, = tf.import_graph_def(
            graph, input_map={"StatefulPartitionedCall/Cast:0": image},
            return_elements=[frozen.outputs[0].name], name="movenet"
        )
        return tf.identity(pose, name="keypoints")

    model = ct.convert(
        [predict.get_concrete_function()], source="tensorflow",
        inputs=[ct.ImageType(name="image", shape=shape, channel_first=False)],
        outputs=[ct.TensorType(dtype=np.float32)],
        minimum_deployment_target=ct.target.macOS13,
        compute_precision=ct.transform.FP16ComputePrecision(op_selector=use_float16),
        skip_model_load=True,
    )
    spec = model.get_spec()
    # Export a stable feature name for the native reader even if conversion
    # assigns a generated name to the TensorFlow identity.
    ct.utils.rename_feature(spec, spec.description.output[0].name, "keypoints")
    result = ct.models.MLModel(spec, weights_dir=model.weights_dir, skip_model_load=True)
    result.author = "Google"
    result.license = "Apache-2.0"
    result.short_description = f"MoveNet SinglePose {variant.title()} v4. Keypoints are (y, x, confidence)."
    result.save(str(output))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("saved_model", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--variant", choices=("lightning", "thunder"), default="lightning")
    args = parser.parse_args()
    convert(args.saved_model, args.output, args.variant)
