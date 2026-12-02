Shader "Hidden/MoveNet/DemoOverlay"
{
    Properties { _MainTex("Source", 2D) = "black" {} }

HLSLINCLUDE
#include "UnityCG.cginc"
sampler2D _MainTex;
float _Aspect;
float3 _Orientation;
float4 _Joints[17];

static const int2 Bones[16] =
{
    int2(0, 1), int2(0, 2), int2(1, 3), int2(2, 4),
    int2(5, 6), int2(5, 7), int2(7, 9), int2(6, 8), int2(8, 10),
    int2(5, 11), int2(6, 12), int2(11, 12),
    int2(11, 13), int2(13, 15), int2(12, 14), int2(14, 16)
};

float4 FragPose(v2f_img input) : SV_Target
{
    float2 uv = input.uv;
    // Measure distances in image-height units so circles stay round and bone
    // thickness is independent of the direction of a segment.
    float2 metric = float2(_Aspect, 1);
    float edge = 1, joint = 1;
    for (int i = 0; i < 16; i++)
    {
        float3 a = _Joints[Bones[i].x].xyz, b = _Joints[Bones[i].y].xyz;
        if (min(a.z, b.z) < 0.3) continue;
        float2 p = (uv - a.xy) * metric, d = (b.xy - a.xy) * metric;
        // Clamp the projection to the segment. Coincident joints then draw
        // as a point, including when their separation is exactly zero.
        edge = min(edge, length(p - d * saturate(dot(p, d) / max(dot(d, d), 1e-8))));
    }
    for (int j = 0; j < 17; j++)
        if (_Joints[j].z >= 0.3)
            joint = min(joint, length((uv - _Joints[j].xy) * metric));

    float3 rgb = tex2D(_MainTex, uv).rgb;
    rgb = lerp(float3(0.15, 1, 0.72), rgb, smoothstep(0.002, 0.004, edge));
    rgb = lerp(1, rgb, smoothstep(0.005, 0.008, joint));
    return float4(rgb, 1);
}

float4 FragOrient(v2f_img input) : SV_Target
{
    float2 uv = input.uv - 0.5;
    float2x2 rotation = float2x2(_Orientation.x, -_Orientation.y,
                                 _Orientation.y,  _Orientation.x);
    uv = mul(rotation, uv) * float2(1, _Orientation.z) + 0.5;
    return tex2D(_MainTex, uv);
}
ENDHLSL

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "PoseOverlay"
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment FragPose
            ENDHLSL
        }

        Pass
        {
            Name "OrientCamera"
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragOrient
            ENDHLSL
        }
    }
}
