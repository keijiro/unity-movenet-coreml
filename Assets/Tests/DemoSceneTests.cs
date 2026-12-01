using System.Collections;
using System.Linq;
using MoveNet.CoreML;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace MoveNet.Tests {

public sealed class DemoSceneTests
{
    [UnityTest]
    public IEnumerator SwitchesBetweenVideoAndPhoto()
    {
        const string key = "MoveNet.Demo.Source";
        const string videoChoice = "Video · Astronaut.mp4";
        var saved = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;
        PlayerPrefs.SetString(key, videoChoice);
        var scene = default(Scene);
        try
        {
            yield return SceneManager.LoadSceneAsync("Assets/Main.unity", LoadSceneMode.Additive);
            scene = SceneManager.GetSceneByPath("Assets/Main.unity");
            Assert.That(GraphicsSettings.currentRenderPipeline, Is.InstanceOf<UniversalRenderPipelineAsset>());
            var panel = scene.GetRootGameObjects().Select(go => go.GetComponent<PanelRenderer>())
                .Single(component => component != null);
            var detector = panel.GetComponent<PoseDetector>();
            var player = panel.GetComponent<VideoPlayer>();
            VisualElement root = null;
            void OnReload(PanelRenderer renderer, VisualElement tree, int version) => root = tree;
            panel.RegisterUIReloadCallback(OnReload);
            var uiDeadline = Time.realtimeSinceStartup + 5;
            while (root == null && Time.realtimeSinceStartup < uiDeadline) yield return null;
            panel.UnregisterUIReloadCallback(OnReload);
            Assert.That(root, Is.Not.Null);
            var menu = root.Q<DropdownField>("sourceDropdown");
            var input = root.Q<Image>("inputImage");
            var pose = root.Q<Image>("poseImage");
            var status = root.Q<Label>("statusLabel");

            Assert.That(menu.value, Is.EqualTo(videoChoice));
            foreach (var choice in new[] { videoChoice, "Photo · Astronaut", videoChoice })
            {
                menu.value = choice;
                var movie = choice == videoChoice;
                var version = detector.OutputVersion;
                var deadline = Time.realtimeSinceStartup + 30;
                while ((pose.image == null || detector.OutputVersion < version + (movie ? 2UL : 1UL)) &&
                       detector.LastError == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(detector.LastError, Is.Null);
                Assert.That(detector.OutputVersion, Is.GreaterThanOrEqualTo(version + (movie ? 2UL : 1UL)));
                Assert.That(pose.image, Is.Not.Null, root.Q<Label>("sourceStatus").text);
                Assert.That(input.image.width, Is.EqualTo(movie ? 480 : 512));
                Assert.That(pose.image.width, Is.EqualTo(input.image.width));
                Assert.That(status.text, Does.EndWith(" ms"));
                Assert.That(player.isPrepared, Is.EqualTo(movie));
                Assert.That(detector.Keypoints[(int)BodyJoint.Nose].Confidence, Is.GreaterThan(0.3f));
            }
        }
        finally
        {
            if (scene.IsValid()) SceneManager.UnloadSceneAsync(scene);
            if (saved == null) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key, saved);
        }
    }
}

} // namespace MoveNet.Tests
