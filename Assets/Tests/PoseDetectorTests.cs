using System.Collections;
using MoveNet.CoreML;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MoveNet.Tests {

public sealed class PoseDetectorTests
{
    [UnityTest]
    public IEnumerator DetectsFaceInTextureAndWideRenderTexture()
    {
        yield return SceneManager.LoadSceneAsync("Assets/Main.unity", LoadSceneMode.Additive);
        var scene = SceneManager.GetSceneByPath("Assets/Main.unity");
        var detector = scene.GetRootGameObjects()[0].GetComponent<PoseDetector>();
        var image = detector.Input;
        detector.Input = null;
        var wide = new RenderTexture(640, 384, 0);
        try
        {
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
                Assert.That(nose.Position.x, Is.EqualTo(0.43f).Within(0.04f));
                Assert.That(nose.Position.y, Is.EqualTo(0.76f).Within(0.04f));

                // Tear down while the render event still owns the submitted frame.
                Assert.That(detector.Process(source), Is.True);
                detector.enabled = false;
                detector.enabled = true;
            }
        }
        finally
        {
            Object.Destroy(wide);
            SceneManager.UnloadSceneAsync(scene);
        }
    }
}

} // namespace MoveNet.Tests
