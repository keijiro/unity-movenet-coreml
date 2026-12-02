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
    public IEnumerator DisplaysPoseFromBundledVideoAfterChangingModelAndComputeUnits()
    {
        const string key = "MoveNet.Demo.Source";
        const string videoChoice = "Video · " + PoseDetectorTests.TestVideo;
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
            var player = panel.GetComponentInChildren<VideoPlayer>();
            VisualElement root = null;
            void OnReload(PanelRenderer renderer, VisualElement tree, int version) => root = tree;
            panel.RegisterUIReloadCallback(OnReload);
            var uiDeadline = Time.realtimeSinceStartup + 5;
            while (root == null && Time.realtimeSinceStartup < uiDeadline) yield return null;
            panel.UnregisterUIReloadCallback(OnReload);
            Assert.That(root, Is.Not.Null);
            var menu = root.Q<DropdownField>("sourceDropdown");
            var modelMenu = root.Q<DropdownField>("modelDropdown");
            var computeMenu = root.Q<EnumField>("computeDropdown");
            var pose = root.Q<Image>("poseImage");
            var status = root.Q<Label>("statusLabel");

            Assert.That(menu.value, Is.EqualTo(videoChoice));
            Assert.That(modelMenu.value, Is.EqualTo(nameof(MoveNetModel.Lightning)));
            Assert.That(computeMenu.value, Is.EqualTo(MoveNetComputeUnits.All));
            var settings = new[]
            {
                (MoveNetModel.Lightning, MoveNetComputeUnits.All),
                (MoveNetModel.Thunder, MoveNetComputeUnits.All),
                (MoveNetModel.Thunder, MoveNetComputeUnits.CpuAndNeuralEngine),
                (MoveNetModel.Thunder, MoveNetComputeUnits.CpuOnly),
                (MoveNetModel.Lightning, MoveNetComputeUnits.CpuOnly),
                (MoveNetModel.Lightning, MoveNetComputeUnits.CpuAndGpu),
                (MoveNetModel.Lightning, MoveNetComputeUnits.CpuAndNeuralEngine)
            };
            foreach (var (model, computeUnits) in settings)
            {
                var version = detector.OutputVersion;
                modelMenu.value = model.ToString();
                computeMenu.value = computeUnits;
                Assert.That(detector.Model, Is.EqualTo(model));
                Assert.That(detector.ComputeUnits, Is.EqualTo(computeUnits));
                var deadline = Time.realtimeSinceStartup + 30;
                // The last pose survives reconfiguration. Require two new
                // results to exercise continued playback under these settings.
                while ((pose.image == null || detector.OutputVersion < version + 2 ||
                        detector.Keypoints[(int)BodyJoint.Nose].Confidence <= 0.3f) &&
                       detector.LastError == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(detector.LastError, Is.Null);
                Assert.That(detector.OutputVersion, Is.GreaterThanOrEqualTo(version + 2));
                Assert.That(pose.image, Is.Not.Null, root.Q<Label>("sourceStatus").text);
                Assert.That(pose.image.width, Is.EqualTo(1920));
                Assert.That(status.text, Does.EndWith(" ms"));
                Assert.That(player.isPrepared, Is.True);
                Assert.That(detector.Keypoints[(int)BodyJoint.Nose].Confidence,
                            Is.GreaterThan(0.3f), $"{model}, {computeUnits}");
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
