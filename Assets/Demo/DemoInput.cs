using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Video;

namespace MoveNet.Demo {

public sealed class DemoInput : MonoBehaviour
{
    enum Kind { Video, Photo, Camera }

    // Keep the API-only player on a separate object: its Inspector checks
    // the local PanelRenderer for a material texture even in API-only mode.
    [SerializeField] VideoPlayer _video;
    [SerializeField] Texture2D _photo;
    readonly List<(Kind kind, string location)> _sources = new();
    internal List<string> Choices { get; } = new();
    internal string Status { get; private set; }
    internal bool IsContinuous(int index) => index >= 0 && _sources[index].kind != Kind.Photo;
    WebCamTexture _camera;
    Texture _still;
    long _lastFrame;
    double _nextVideoFrame;

    internal void Initialize()
    {
        _video.playOnAwake = false;
        _video.renderMode = VideoRenderMode.APIOnly;
        _video.audioOutputMode = VideoAudioOutputMode.None;
        _video.source = VideoSource.Url;
        _video.isLooping = true;
        _video.prepareCompleted += OnVideoPrepared;
        _video.errorReceived += OnVideoError;

        Choices.Clear();
        _sources.Clear();
        var root = Application.streamingAssetsPath;
        if (Directory.Exists(root))
        {
            var paths = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Where(path => Path.GetExtension(path).Equals(".mp4", StringComparison.OrdinalIgnoreCase))
                .OrderBy(path => path, StringComparer.Ordinal);
            foreach (var path in paths)
                Add(Kind.Video, path, $"Video · {Path.GetRelativePath(root, path)}");
        }
        if (_photo != null) Add(Kind.Photo, "", $"Photo · {_photo.name}");
        foreach (var device in WebCamTexture.devices)
            Add(Kind.Camera, device.name, $"Camera · {device.name}");
    }

    void Add(Kind kind, string location, string label)
    {
        // The saved preference is the displayed label. Keep duplicate device
        // names selectable even when several cameras report the same name.
        var unique = label;
        for (var i = 2; Choices.Contains(unique); i++) unique = $"{label} ({i})";
        Choices.Add(unique);
        _sources.Add((kind, location));
    }

    internal void Select(int index)
    {
        StopSource();
        if (index < 0 || index >= _sources.Count)
        {
            Status = "No sources found. Add an MP4 to StreamingAssets or connect a camera.";
            return;
        }
        var (kind, location) = _sources[index];
        switch (kind)
        {
            case Kind.Video:
                Status = "Opening video…";
                _video.url = new Uri(location).AbsoluteUri;
                _video.Prepare();
                break;
            case Kind.Photo:
                _still = _photo;
                break;
            case Kind.Camera:
                Status = "Starting camera…";
                StartCoroutine(StartCamera(location));
                break;
        }
    }

    internal void RefreshPhoto(int index)
    {
        if (index >= 0 && _sources[index].kind == Kind.Photo) _still = _photo;
    }

    IEnumerator StartCamera(string device)
    {
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
            yield return Application.RequestUserAuthorization(UserAuthorization.WebCam);
        if (!Application.HasUserAuthorization(UserAuthorization.WebCam))
        {
            Status = "Camera access was denied. Allow camera access in Settings or select a video.";
            yield break;
        }

        try
        {
            _camera = new WebCamTexture(device, 1280, 720, 30);
            _camera.Play();
        }
        catch (Exception error)
        {
            StopCamera();
            Status = $"Could not start {device}. {error.Message}";
            yield break;
        }

        var deadline = Time.realtimeSinceStartup + 15;
        // A newly started camera can report a 16-pixel placeholder before
        // capture begins. Use wall time so pausing game time cannot stall startup.
        // An iPhone 15 Pro Max back camera has taken 8.3 s to deliver its first
        // frame at launch while a Core ML model was loading.
        while (_camera.width <= 16 && Time.realtimeSinceStartup < deadline)
            yield return null;
        if (_camera.width <= 16)
        {
            StopCamera();
            Status = $"No frames received from {device}.";
        }
    }

    internal Texture TakeFrame(out bool looped)
    {
        looped = false;
        Texture frame;
        if (_still != null)
        {
            // A photo needs one prediction per selection or settings change.
            // Consuming it here leaves the finished overlay on screen.
            frame = _still;
            _still = null;
        }
        else if (_camera != null && _camera.didUpdateThisFrame && _camera.width > 16)
            frame = _camera;
        else if (_video.isPrepared && _video.texture != null &&
                 _video.frame >= 0 && _video.frame != _lastFrame)
        {
            // The player reuses its texture across the loop boundary. The frame
            // number reveals the cut even though the texture and size match.
            looped = _video.frame < _lastFrame;
            _lastFrame = _video.frame;
            frame = _video.texture;
        }
        else return null;

        Status = null;
        return frame;
    }

    void OnVideoPrepared(VideoPlayer player)
    {
        if (string.IsNullOrEmpty(player.url)) return;
        player.Play();
        _nextVideoFrame = Time.unscaledTimeAsDouble + 0.25;
    }

    void Update()
    {
        // Some macOS decoders prepare successfully but remain paused after Play().
        // In that state advance the decoder at the clip's own frame rate.
        if (_video == null || !_video.isPrepared || !_video.isPaused ||
            !_video.canStep || _video.frameRate <= 0) return;
        var now = Time.unscaledTimeAsDouble;
        if (now < _nextVideoFrame) return;
        var interval = 1.0 / _video.frameRate;
        _nextVideoFrame = Math.Max(_nextVideoFrame + interval, now);
        if (_video.frameCount > 0 && _video.frame + 1 >= (long)_video.frameCount)
            _video.frame = 0;
        else
            _video.StepForward();
    }

    void OnVideoError(VideoPlayer player, string message)
    {
        if (!string.IsNullOrEmpty(player.url))
            Status = $"Could not play {Path.GetFileName(player.url)}. {message}";
    }

    void StopCamera()
    {
        if (_camera == null) return;
        if (_camera.isPlaying) _camera.Stop();
        Destroy(_camera);
        _camera = null;
    }

    void StopSource()
    {
        // A permission request may still be pending when another source is
        // selected. Its coroutine must not start the old camera on resumption.
        StopAllCoroutines();
        StopCamera();
        _video.Stop();
        _video.url = "";
        _lastFrame = -1;
        _still = null;
        Status = null;
    }

    internal void Release()
    {
        _video.prepareCompleted -= OnVideoPrepared;
        _video.errorReceived -= OnVideoError;
        StopSource();
    }
}

} // namespace MoveNet.Demo
