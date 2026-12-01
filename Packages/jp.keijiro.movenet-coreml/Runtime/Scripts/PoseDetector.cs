using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace MoveNet.CoreML {

public enum MoveNetModel { Lightning = 0, Thunder = 1 }

public enum BodyJoint
{
    Nose, LeftEye, RightEye, LeftEar, RightEar, LeftShoulder, RightShoulder,
    LeftElbow, RightElbow, LeftWrist, RightWrist, LeftHip, RightHip,
    LeftKnee, RightKnee, LeftAnkle, RightAnkle
}

public readonly struct Keypoint
{
    public Vector2 Position { get; }
    public float Confidence { get; }

    internal Keypoint(Vector2 position, float confidence)
        => (Position, Confidence) = (position, confidence);
}

public sealed class PoseDetector : MonoBehaviour
{
    [field:SerializeField] public Texture Input { get; set; }
    [field:SerializeField] public MoveNetModel Model { get; set; }
    public ReadOnlySpan<Keypoint> Keypoints => _points;
    public ulong OutputVersion { get; private set; }
    public double InferenceTime { get; private set; }
    public string LastError { get; private set; }
    public bool IsReady => _activeModel == Model && _session != IntPtr.Zero &&
                           NativePlugin.MNState(_session) == NativePlugin.State.Idle;

    readonly float[] _raw = new float[17 * 3];
    readonly Keypoint[] _points = new Keypoint[17];
    MoveNetModel _activeModel;
    IntPtr _session, _renderEvent;
    RenderTexture _staging;
    Material _preprocess;
    CommandBuffer _commands;
    Vector2 _scale;

    // Submit from Unity's main thread. Only one frame owns the shared surface.
    public bool Process(Texture source)
    {
        if (!IsReady || source == null || source.dimension != TextureDimension.Tex2D ||
            source.width < 1 || source.height < 1) return false;

        var ticket = NativePlugin.MNBegin(_session);
        if (ticket == IntPtr.Zero) return false;

        var longest = Mathf.Max(source.width, source.height);
        _scale = new Vector2((float)source.width / longest, (float)source.height / longest);
        _preprocess.SetVector("_Scale", _scale);
        _commands.Clear();
        _commands.Blit(source, _staging, _preprocess);
        _commands.IssuePluginEventAndData(_renderEvent, 0, ticket);
        Graphics.ExecuteCommandBuffer(_commands);
        return true;
    }

    void OnEnable()
    {
        OutputVersion = 0;
        InferenceTime = 0;
        Array.Clear(_points, 0, _points.Length);
        StartSession();
    }

    void StartSession()
    {
        _activeModel = Model;
        LastError = null;
        if ((Application.platform != RuntimePlatform.OSXEditor &&
             Application.platform != RuntimePlatform.OSXPlayer) ||
            SystemInfo.graphicsDeviceType != GraphicsDeviceType.Metal)
        {
            LastError = "MoveNet requires macOS and Metal.";
            return;
        }

        var size = _activeModel switch
        {
            MoveNetModel.Lightning => 192,
            MoveNetModel.Thunder => 256,
            _ => 0
        };
        if (size == 0)
        {
            LastError = $"Unsupported MoveNet model: {_activeModel}.";
            return;
        }

        var shader = Resources.Load<Shader>("MoveNet/Preprocess");
        if (shader == null || !shader.isSupported)
        {
            LastError = "The MoveNet preprocessing shader is unavailable.";
            return;
        }

        _preprocess = new Material(shader);
        _commands = new CommandBuffer { name = "MoveNet input" };
        _staging = new RenderTexture(size, size, 0, GraphicsFormat.B8G8R8A8_UNorm)
            { name = "MoveNet input" };
        if (!_staging.Create())
        {
            LastError = "Could not create the MoveNet input texture.";
            return;
        }

        _renderEvent = NativePlugin.MNGetRenderEvent();
        _session = NativePlugin.MNCreateForModel(_staging.GetNativeTexturePtr(), _activeModel);
    }

    void Update()
    {
        if (_activeModel != Model)
        {
            StopSession();
            StartSession();
        }
        if (_session == IntPtr.Zero || LastError != null) return;
        switch (NativePlugin.MNState(_session))
        {
            case NativePlugin.State.Complete:
                NativePlugin.MNRead(_session, _raw, out var milliseconds);
                for (var i = 0; i < _points.Length; i++)
                {
                    var x = (_raw[3 * i + 1] - 0.5f) / _scale.x + 0.5f;
                    var y = (0.5f - _raw[3 * i]) / _scale.y + 0.5f;
                    _points[i] = new Keypoint(new Vector2(x, y), _raw[3 * i + 2]);
                }
                InferenceTime = milliseconds;
                OutputVersion++;
                break;
            case NativePlugin.State.Failed:
                LastError = Marshal.PtrToStringAnsi(NativePlugin.MNError(_session));
                return;
        }
        if (Input != null) Process(Input);
    }

    void OnDisable() => StopSession();

    void StopSession()
    {
        if (_session != IntPtr.Zero) NativePlugin.MNRelease(_session);
        _session = IntPtr.Zero;
        _commands?.Release();
        _commands = null;
        Destroy(_preprocess);
        Destroy(_staging);
        _preprocess = null;
        _staging = null;
    }
}

} // namespace MoveNet.CoreML
