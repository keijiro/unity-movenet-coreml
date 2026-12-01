using System.Collections;
using System.IO;
using MoveNet.CoreML;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Video;

namespace MoveNet.Tests {

public sealed class PoseDetectorTests
{
    internal const string TestVideo = "8929214-hd_1920_1080_30fps.mp4";

    [UnityTest]
    public IEnumerator DetectsPoseInVideoFrameAndWideRenderTexture([Values] MoveNetModel model)
    {
        var host = new GameObject("Pose detector test");
        host.SetActive(false);
        var detector = host.AddComponent<PoseDetector>();
        detector.Model = model;
        var player = host.AddComponent<VideoPlayer>();
        var wide = new RenderTexture(640, 384, 0);
        try
        {
            host.SetActive(true);
            player.renderMode = VideoRenderMode.APIOnly;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.url = new System.Uri(Path.Combine(Application.streamingAssetsPath, TestVideo)).AbsoluteUri;
            player.Play();
            var frameDeadline = Time.realtimeSinceStartup + 10;
            while ((player.texture == null || player.frame < 0) && Time.realtimeSinceStartup < frameDeadline)
                yield return null;
            player.Pause();
            var image = player.texture;
            Assert.That(image, Is.Not.Null);
            Graphics.Blit(image, wide);
            foreach (var source in new Texture[] { image, wide })
            {
                var deadline = Time.realtimeSinceStartup + 30;
                while (!detector.IsReady && detector.LastError == null &&
                       Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(detector.Process(source), Is.True, detector.LastError);
                Assert.That(detector.Process(source), Is.False);

                var version = detector.OutputVersion;
                while (detector.OutputVersion == version && detector.LastError == null &&
                       Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(detector.OutputVersion, Is.EqualTo(version + 1), detector.LastError);
                Assert.That(detector.Keypoints.Length, Is.EqualTo(17));
                var nose = detector.Keypoints[(int)BodyJoint.Nose];
                Assert.That(nose.Confidence, Is.GreaterThan(0.3f));
                Assert.That(nose.Position.x, Is.EqualTo(0.46f).Within(0.04f));
                Assert.That(nose.Position.y, Is.EqualTo(0.80f).Within(0.04f));

                // Tear down while the render event still owns the submitted frame.
                Assert.That(detector.Process(source), Is.True);
                detector.enabled = false;
                detector.enabled = true;
            }
        }
        finally
        {
            Object.Destroy(wide);
            Object.Destroy(host);
        }
    }
}

} // namespace MoveNet.Tests
