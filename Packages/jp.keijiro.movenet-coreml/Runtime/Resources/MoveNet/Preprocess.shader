Shader "Hidden/MoveNet/Preprocess"
{
    Properties { _MainTex("Source", 2D) = "black" {} }

HLSLINCLUDE
#include "UnityCG.cginc"
sampler2D _MainTex;
float2 _Scale;

float4 FragPreprocess(v2f_img input) : SV_Target
{
    // CVPixelBuffer row zero is the top of the image.
    float2 uv = (float2(input.uv.x, 1 - input.uv.y) - 0.5) / _Scale + 0.5;
    if (any(uv < 0) || any(uv > 1)) return float4(0, 0, 0, 1);
    float3 rgb = tex2D(_MainTex, uv).rgb;
#ifndef UNITY_COLORSPACE_GAMMA
    rgb = LinearToGammaSpace(rgb);
#endif
    return float4(rgb, 1);
}
ENDHLSL

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            Name "Preprocess"
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragPreprocess
            ENDHLSL
        }
    }
}
