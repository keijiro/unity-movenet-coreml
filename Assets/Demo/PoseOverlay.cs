using System;
using System.Collections;
using System.Collections.Generic;
using MoveNet.CoreML;
using UnityEngine;
using UnityEngine.UIElements;

namespace MoveNet.Demo {

[RequireComponent(typeof(DemoInput), typeof(PoseDetector), typeof(PanelRenderer))]
public sealed class PoseOverlay : MonoBehaviour
{
    const string SourcePreference = "MoveNet.Demo.Source";
    const float MobileReferenceDpi = 160;
    [SerializeField, HideInInspector] Shader _shader;
    readonly Vector4[] _joints = new Vector4[17];
    readonly List<string> _modelChoices = new() { nameof(MoveNetModel.Lightning), nameof(MoveNetModel.Thunder) };
    Material _material;
    DemoInput _source;
    PoseDetector _detector;
    PanelRenderer _panel;
    DropdownField _sourceMenu, _modelMenu;
    EnumField _computeMenu;
    Label _time, _status;
    Image _pose;
    RenderTexture _pending, _presented, _overlay;
    ulong _submittedVersion;
    bool _waiting;
    int _selected;
    (MoveNetModel model, MoveNetComputeUnits computeUnits) _shownSettings;

    void OnEnable()
    {
        _material = new Material(_shader);
        _source = GetComponent<DemoInput>();
        _detector = GetComponent<PoseDetector>();
        _shownSettings = (_detector.Model, _detector.ComputeUnits);
        _panel = GetComponent<PanelRenderer>();
        // The panel's 96 DPI reference suits a desktop display, but an iPhone
        // 15 Pro Max reports 460 DPI and would scale the layout 4.8x. Treating
        // a UI pixel as an iOS point (about 1/160 inch) gives the layout room.
        // The check is false in the Editor, so the shared asset stays intact.
        if (Application.platform == RuntimePlatform.IPhonePlayer)
            _panel.panelSettings.referenceDpi = MobileReferenceDpi;
        _selected = -1;
        StartCoroutine(InitializeSources());
    }

    IEnumerator InitializeSources()
    {
        // iOS lists no cameras until the user grants access, so the prompt must
        // come before the source list is built. Other platforms defer it until
        // a camera is selected, and this coroutine then completes immediately.
        if (Application.platform == RuntimePlatform.IPhonePlayer &&
            !Application.HasUserAuthorization(UserAuthorization.WebCam))
            yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
        _source.Initialize();
        _selected = _source.Choices.IndexOf(PlayerPrefs.GetString(SourcePreference));
        if (_selected < 0 && _source.Choices.Count > 0) _selected = 0;
        SelectSource();
        _panel.RegisterUIReloadCallback(BindUI);
    }

    void BindUI(PanelRenderer panel, VisualElement root, int version)
    {
        _sourceMenu?.UnregisterValueChangedCallback(ChangeSource);
        _modelMenu?.UnregisterValueChangedCallback(ChangeModel);
        _computeMenu?.UnregisterValueChangedCallback(ChangeComputeUnits);
        if (root == null) return;
        _sourceMenu = root.Q<DropdownField>("sourceDropdown");
        _modelMenu = root.Q<DropdownField>("modelDropdown");
        _computeMenu = root.Q<EnumField>("computeDropdown");
        _time = root.Q<Label>("statusLabel");
        _status = root.Q<Label>("sourceStatus");
        _pose = root.Q<Image>("poseImage");
        _pose.scaleMode = ScaleMode.ScaleToFit;
        _sourceMenu.choices = _source.Choices;
        _sourceMenu.SetEnabled(_selected >= 0);
        if (_selected >= 0) _sourceMenu.SetValueWithoutNotify(_source.Choices[_selected]);
        _sourceMenu.RegisterValueChangedCallback(ChangeSource);
        _modelMenu.choices = _modelChoices;
        _modelMenu.SetValueWithoutNotify(_shownSettings.model.ToString());
        _modelMenu.RegisterValueChangedCallback(ChangeModel);
        _computeMenu.Init(_shownSettings.computeUnits);
        _computeMenu.RegisterValueChangedCallback(ChangeComputeUnits);
        RefreshView();
    }

    void ChangeSource(ChangeEvent<string> change)
    {
        _selected = _sourceMenu.index;
        // A result from the old source may still arrive. Its snapshot is being
        // discarded, so it must never be presented over the new source.
        _waiting = false;
        ClearFrames();
        SelectSource();
        PlayerPrefs.SetString(SourcePreference, change.newValue);
        RefreshView();
    }

    void SelectSource()
    {
        _detector.ResetTracking();
        _detector.TrackPose = _source.IsContinuous(_selected);
        _source.Select(_selected);
    }

    void ChangeModel(ChangeEvent<string> change) => _detector.Model = (MoveNetModel)_modelMenu.index;

    void ChangeComputeUnits(ChangeEvent<Enum> change)
        => _detector.ComputeUnits = (MoveNetComputeUnits)change.newValue;

    void LateUpdate()
    {
        var settings = (_detector.Model, _detector.ComputeUnits);
        if (_shownSettings != settings)
        {
            _shownSettings = settings;
            _modelMenu?.SetValueWithoutNotify(_shownSettings.model.ToString());
            _computeMenu?.SetValueWithoutNotify(_shownSettings.computeUnits);
            _waiting = false;
            ClearFrames();
            _source.RefreshPhoto(_selected);
            RefreshView();
        }

        if (_waiting && _detector.OutputVersion != _submittedVersion)
        {
            // Keep the displayed pixels paired with the result from that exact frame.
            (_pending, _presented) = (_presented, _pending);
            var points = _detector.Keypoints;
            for (var i = 0; i < points.Length; i++)
                _joints[i] = new Vector4(points[i].Position.x, points[i].Position.y,
                                         points[i].Confidence, 0);
            _material.SetVectorArray("_Joints", _joints);
            _material.SetFloat("_Aspect", (float)_presented.width / _presented.height);
            EnsureTexture(ref _overlay, _presented.width, _presented.height);
            Graphics.Blit(_presented, _overlay, _material, 0);
            _waiting = false;
            RefreshView();
        }

        if (!_waiting && _detector.IsReady)
        {
            // TakeFrame consumes a photo or marks a video frame seen. Asking
            // only when ready leaves the source free to advance during inference.
            var frame = _source.TakeFrame(out var looped);
            if (looped) _detector.ResetTracking();
            if (frame != null) Submit(frame);
        }
        if (_status != null)
        {
            var message = _detector.LastError ?? _source.Status ?? "";
            if (_status.text != message) _status.text = message;
        }
    }

    void Submit(Texture frame)
    {
        var camera = frame as WebCamTexture;
        var angle = camera != null ? camera.videoRotationAngle : 0;
        var portrait = angle % 180 != 0;
        // Correct camera orientation in the snapshot used for inference and
        // display. Quarter turns exchange the output width and height.
        EnsureTexture(ref _pending, portrait ? frame.height : frame.width,
                      portrait ? frame.width : frame.height);
        if (camera != null)
        {
            var radians = angle * Mathf.Deg2Rad;
            _material.SetVector("_Orientation", new Vector4(Mathf.Cos(radians), Mathf.Sin(radians),
                                camera.videoVerticallyMirrored ? -1 : 1, 0));
            Graphics.Blit(camera, _pending, _material, 1);
        }
        else Graphics.Blit(frame, _pending);

        _submittedVersion = _detector.OutputVersion;
        _waiting = _detector.Process(_pending);
    }

    static void EnsureTexture(ref RenderTexture texture, int width, int height)
    {
        if (texture != null && texture.width == width && texture.height == height) return;
        if (texture != null) Destroy(texture);
        texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            { wrapMode = TextureWrapMode.Clamp };
        texture.Create();
    }

    void RefreshView()
    {
        if (_pose == null) return;
        _pose.image = _overlay;
        _pose.MarkDirtyRepaint();
        _time.text = _presented == null ? "—" : $"{_detector.InferenceTime:F1} ms";
    }

    void ClearFrames()
    {
        Destroy(_pending);
        Destroy(_presented);
        Destroy(_overlay);
        _pending = _presented = _overlay = null;
    }

    void OnDisable()
    {
        _panel.UnregisterUIReloadCallback(BindUI);
        _sourceMenu?.UnregisterValueChangedCallback(ChangeSource);
        _modelMenu?.UnregisterValueChangedCallback(ChangeModel);
        _computeMenu?.UnregisterValueChangedCallback(ChangeComputeUnits);
        _waiting = false;
        ClearFrames();
        RefreshView();
        _pose = null;
        _sourceMenu = _modelMenu = null;
        _computeMenu = null;
        _status = _time = null;
        _source.Release();
        Destroy(_material);
    }
}

} // namespace MoveNet.Demo
