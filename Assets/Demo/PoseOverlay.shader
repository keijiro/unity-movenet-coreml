Shader "Hidden/MoveNet/DemoOverlay"
{
    Properties { _MainTex("Source", 2D) = "black" {} }

HLSLINCLUDE
#include "UnityCG.cginc"
sampler2D _MainTex;
float3 _UVScale;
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
    float2 uv = (input.uv - 0.5) * _UVScale.xy + 0.5;
    if (any(uv < 0) || any(uv > 1)) return float4(0.045, 0.05, 0.055, 1);
    float2 metric = float2(_UVScale.z, 1);
    float edge = 1, joint = 1;
    for (int i = 0; i < 16; i++)
    {
        float3 a = _Joints[Bones[i].x].xyz, b = _Joints[Bones[i].y].xyz;
        if (min(a.z, b.z) < 0.3) continue;
        float2 p = (uv - a.xy) * metric, d = (b.xy - a.xy) * metric;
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
    }
}
