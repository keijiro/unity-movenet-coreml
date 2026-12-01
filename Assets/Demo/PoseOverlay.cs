using MoveNet.CoreML;
using UnityEngine;

namespace MoveNet.Demo {

[RequireComponent(typeof(Camera), typeof(PoseDetector))]
public sealed class PoseOverlay : MonoBehaviour
{
    [SerializeField] Shader _shader;
    readonly Vector4[] _joints = new Vector4[17];
    Material _material;
    PoseDetector _detector;

    void OnEnable()
    {
        _material = new Material(_shader);
        _detector = GetComponent<PoseDetector>();
    }

    void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        var image = _detector.Input;
        if (image == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        var points = _detector.Keypoints;
        for (var i = 0; i < points.Length; i++)
            _joints[i] = new Vector4(points[i].Position.x, points[i].Position.y,
                                     points[i].Confidence, 0);
        var aspect = (float)image.width / image.height;
        var ratio = ((float)source.width / source.height) / aspect;
        _material.SetVector("_UVScale", new Vector4(Mathf.Max(1, ratio),
                                                    Mathf.Max(1, 1 / ratio), aspect, 0));
        _material.SetVectorArray("_Joints", _joints);
        Graphics.Blit(image, destination, _material);
    }

    void OnDisable() => Destroy(_material);
}

} // namespace MoveNet.Demo
