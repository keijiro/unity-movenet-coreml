using MoveNet.CoreML;
using NUnit.Framework;
using UnityEngine;

namespace MoveNet.Tests {

public sealed class PoseCropTests
{
    [TestCase(600, 300)]
    [TestCase(300, 600)]
    public void TracksInPixelsAndRecoversTheFullImage(int width, int height)
    {
        var image = new Vector2Int(width, height);
        var points = new Keypoint[17];
        var center = new Vector2(0.9f, 0.25f);
        void Set(BodyJoint joint, float dx, float dy, float score)
            => points[(int)joint] = new Keypoint(center + new Vector2(dx / width, dy / height), score);

        Set(BodyJoint.LeftHip, -8, 0, 1);
        Set(BodyJoint.RightHip, 8, 0, 0);
        Set(BodyJoint.LeftShoulder, -10, 40, 0);
        Set(BodyJoint.RightShoulder, 10, 40, 1);
        Set(BodyJoint.LeftWrist, -150, 0, 0.19f);
        var rect = PoseCrop.FromPose(points, image);
        Assert.That(Vector2.Distance(rect.center, center), Is.LessThan(0.00001f));
        Assert.That(rect.width * width, Is.EqualTo(2 * 40 * 1.9f).Within(0.001f));
        Assert.That(rect.height * height, Is.EqualTo(rect.width * width).Within(0.001f));
        Assert.That(rect.xMax, Is.GreaterThan(1));

        // A limb at the cutoff contributes to the body range. A shoulder at
        // the same score cannot establish torso visibility on its own.
        Set(BodyJoint.LeftWrist, -150, 0, 0.2f);
        Assert.That(PoseCrop.FromPose(points, image).width * width,
                    Is.EqualTo(2 * 150 * 1.2f).Within(0.001f));

        var full = PoseCrop.FullFrame(image);
        Assert.That(full.width * width, Is.EqualTo(600).Within(0.001f));
        Assert.That(full.height * height, Is.EqualTo(600).Within(0.001f));
        Assert.That(full.center, Is.EqualTo(new Vector2(0.5f, 0.5f)));
        Set(BodyJoint.LeftWrist, -280, 0, 1);
        Assert.That(PoseCrop.FromPose(points, image), Is.EqualTo(full));
        Set(BodyJoint.LeftWrist, -150, 0, 1);
        Set(BodyJoint.RightShoulder, 10, 40, 0.2f);
        Assert.That(PoseCrop.FromPose(points, image), Is.EqualTo(full));
    }
}

} // namespace MoveNet.Tests
