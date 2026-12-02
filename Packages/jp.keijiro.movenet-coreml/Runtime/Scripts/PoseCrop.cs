using System;
using UnityEngine;

namespace MoveNet.CoreML {

static class PoseCrop
{
    // Rects use bottom-left source UVs. A square in pixels can extend outside [0, 1].
    static Rect Square(Vector2 center, float side, Vector2Int image)
    {
        var size = new Vector2(side / image.x, side / image.y);
        return new Rect(center - size * 0.5f, size);
    }

    public static Rect FullFrame(Vector2Int image)
        => Square(new Vector2(0.5f, 0.5f), Mathf.Max(image.x, image.y), image);

    public static Rect FromPose(ReadOnlySpan<Keypoint> points, Vector2Int image)
    {
        const float threshold = 0.2f;
        var leftShoulder = points[(int)BodyJoint.LeftShoulder];
        var rightShoulder = points[(int)BodyJoint.RightShoulder];
        var leftHip = points[(int)BodyJoint.LeftHip];
        var rightHip = points[(int)BodyJoint.RightHip];
        // One visible shoulder and one visible hip establish a torso. Once it
        // is visible, MoveNet uses both hips to keep the center between them.
        if (Mathf.Max(leftShoulder.Confidence, rightShoulder.Confidence) <= threshold ||
            Mathf.Max(leftHip.Confidence, rightHip.Confidence) <= threshold)
            return FullFrame(image);

        var center = (leftHip.Position + rightHip.Position) * 0.5f;
        var torsoRange = 0f;
        var bodyRange = 0f;
        // A square must contain the largest displacement along either pixel
        // axis. All four torso joints set its minimum span, while a distant
        // wrist or ankle only enlarges it if the model is confident.
        for (var i = 0; i < points.Length; i++)
        {
            var delta = points[i].Position - center;
            var distance = Mathf.Max(Mathf.Abs(delta.x) * image.x, Mathf.Abs(delta.y) * image.y);
            if (points[i].Confidence >= threshold) bodyRange = Mathf.Max(bodyRange, distance);
            if ((BodyJoint)i is BodyJoint.LeftShoulder or BodyJoint.RightShoulder or
                                BodyJoint.LeftHip or BodyJoint.RightHip)
                torsoRange = Mathf.Max(torsoRange, distance);
        }

        // MoveNet's video crop uses a larger margin for the torso than for the limbs.
        var half = Mathf.Max(1.9f * torsoRange, 1.2f * bodyRange);
        var farX = Mathf.Max(center.x, 1 - center.x) * image.x;
        var farY = Mathf.Max(center.y, 1 - center.y) * image.y;
        half = Mathf.Min(half, Mathf.Max(farX, farY));
        // An oversized or collapsed estimate gives no useful zoom. Recenter
        // the full image so the next frame can reacquire the subject anywhere.
        return half > 0 && half * 2 <= Mathf.Max(image.x, image.y)
            ? Square(center, half * 2, image) : FullFrame(image);
    }
}

} // namespace MoveNet.CoreML
