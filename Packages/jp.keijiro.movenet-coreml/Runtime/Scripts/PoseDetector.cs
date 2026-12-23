using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace MoveNet.CoreML {

public enum MoveNetModel { Lightning = 0, Thunder = 1 }

public enum MoveNetComputeUnits
{
    [InspectorName("All (Automatic)")] All = 0,
    [InspectorName("CPU Only")] CpuOnly = 1,
    [InspectorName("CPU + GPU")] CpuAndGpu = 2,
    [InspectorName("CPU + Neural Engine")] CpuAndNeuralEngine = 3
}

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
    [field:SerializeField, Tooltip("Crop around the previous pose when processing consecutive frames of one subject.")]
    public bool TrackPose { get; set; }
    [field:SerializeField] public MoveNetModel Model { get; set; }
    [field:SerializeField, Tooltip("Compute units Core ML may use for prediction.")]
    public MoveNetComputeUnits ComputeUnits { get; set; } = MoveNetComputeUnits.All;
    public ReadOnlySpan<Keypoint> Keypoints => _points;
    public ulong OutputVersion { get; private set; }
    public double InferenceTime { get; private set; }
    public string LastError { get; private set; }
    public bool IsReady => _activeSettings == (Model, ComputeUnits) && _session != IntPtr.Zero &&
                           NativePlugin.MNState(_session) == NativePlugin.State.Idle;

    readonly float[] _raw = new float[17 * 3];
    readonly Keypoint[] _points = new Keypoint[17];
    (MoveNetModel model, MoveNetComputeUnits computeUnits) _activeSettings;
    IntPtr _session, _renderEvent;
    RenderTexture _staging;
    Material _preprocess;
    CommandBuffer _commands;
    Texture _lastInput;
    Rect? _nextCrop;
    Rect _submittedCrop;
    Vector2Int _submittedSize;
    bool _trackSubmittedFrame;

    // The pending result still needs _submittedCrop to recover its source UVs.
    // Discard only the history that could steer the first frame of the new stream.
    public void ResetTracking()
    {
        _nextCrop = null;
        _trackSubmittedFrame = false;
    }

    // Submit from Unity's main thread. Only one frame owns the shared surface.
    public bool Process(Texture source)
    {
        if (!IsReady || source == null || source.dimension != TextureDimension.Tex2D ||
            source.width < 1 || source.height < 1) return false;

        var ticket = NativePlugin.MNBegin(_session);
        if (ticket == IntPtr.Zero) return false;

        var size = new Vector2Int(source.width, source.height);
        // A caller can alternate render targets within one stream. The crop is
        // square in source pixels, so a change of dimensions invalidates it.
        if (!TrackPose || size != _submittedSize) ResetTracking();
        _submittedCrop = _nextCrop ?? PoseCrop.FullFrame(size);
        _submittedSize = size;
        _trackSubmittedFrame = TrackPose;
        _preprocess.SetVector("_Crop", new Vector4(_submittedCrop.x, _submittedCrop.y,
                                                    _submittedCrop.width, _submittedCrop.height));
        _commands.Clear();
        // Keep both commands together so the native copy sees this blit's pixels.
        _commands.Blit(source, _staging, _preprocess);
        _commands.IssuePluginEventAndData(_renderEvent, 0, ticket);
        Graphics.ExecuteCommandBuffer(_commands);
        return true;
    }

    void OnEnable()
    {
        // A new component lifetime starts at version zero. Reconfiguring a live
        // session uses StartSession directly so readers keep their last result.
        OutputVersion = 0;
        InferenceTime = 0;
        Array.Clear(_points, 0, _points.Length);
        StartSession();
    }

    void StartSession()
    {
        ResetTracking();
        _activeSettings = (Model, ComputeUnits);
        LastError = null;
        if ((Application.platform != RuntimePlatform.OSXEditor &&
             Application.platform != RuntimePlatform.OSXPlayer &&
             Application.platform != RuntimePlatform.IPhonePlayer) ||
            SystemInfo.graphicsDeviceType != GraphicsDeviceType.Metal)
        {
            LastError = "MoveNet requires macOS or iOS with Metal.";
            return;
        }

        var size = _activeSettings.model switch
        {
            MoveNetModel.Lightning => 192,
            MoveNetModel.Thunder => 256,
            _ => 0
        };
        if (size == 0)
        {
            LastError = $"Unsupported MoveNet model: {_activeSettings.model}.";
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
        _session = NativePlugin.MNCreateWithOptions(_staging.GetNativeTexturePtr(),
                                                   _activeSettings.model, _activeSettings.computeUnits);
    }

    void Update()
    {
        if (Input != _lastInput || !TrackPose) ResetTracking();
        _lastInput = Input;
        if (_activeSettings != (Model, ComputeUnits))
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
                    // Undo the model's top-down row ordering inside the crop
                    // before scaling to source UVs. A joint may lie in the padding.
                    var uv = new Vector2(_raw[3 * i + 1], 1 - _raw[3 * i]);
                    var position = _submittedCrop.position + uv * _submittedCrop.size;
                    _points[i] = new Keypoint(position, _raw[3 * i + 2]);
                }
                if (_trackSubmittedFrame) _nextCrop = PoseCrop.FromPose(_points, _submittedSize);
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
