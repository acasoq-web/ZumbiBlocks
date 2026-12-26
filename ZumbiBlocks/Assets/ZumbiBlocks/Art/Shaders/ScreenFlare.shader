// Additive elements on the line from a light through the middle of the screen, drawn over everything.
// The elements belong to the light, so they grow when the camera zooms in.
Shader "ZumbiBlocks/Screen Flare"
{
    Properties
    {
        _BaseMap("Elements", 2D) = "black" {}
        _BaseColor("Color of the light", Color) = (1, 1, 1, 1)
        _Brightness("Size of the growing elements", Range(0, 2)) = 1
        _Strength("Strength", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+100" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _Brightness;
                half _Strength;
            CBUFFER_END
            struct Corner { float3 offset : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float4 place : TEXCOORD1; };
            struct Varying { float4 position : SV_POSITION; half3 color : COLOR; float2 uv : TEXCOORD0; };
            Varying Vert(Corner i)
            {
                Varying o;
                float4 light = TransformWorldToHClip(TransformObjectToWorld(float3(0, 0, 0)));
                float2 middle = light.xy / max(light.w, .001);
                float turn = i.place.z * (1.8 * (middle.x + middle.y) - PI / 4), s, c;
                sincos(turn, s, c);
                float2 offset = float2(i.offset.x * c - i.offset.y * s, i.offset.x * s + i.offset.y * c);
                offset *= i.place.y * lerp(1, _Brightness * _Strength, i.place.w);
                // The projection turns the size into a part of the screen.
                offset *= float2(UNITY_MATRIX_P._m00, UNITY_MATRIX_P._m11);
                o.position = light.w > 0 ? float4(middle * (1 - i.place.x) + offset, UNITY_NEAR_CLIP_VALUE, 1) : float4(0, 0, 0, 0);
                o.color = i.color.rgb * _BaseColor.rgb * _Strength;
                o.uv = i.uv;
                return o;
            }
            half4 Frag(Varying i) : SV_Target
            {
                return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.color, 0);
            }
            ENDHLSL
        }
    }
}
