// Skybox that fades between a night and a day cubemap.
Shader "ZumbiBlocks/Sky Blend"
{
    Properties
    {
        _Night("Night", Cube) = "black" {}
        _Day("Day", Cube) = "white" {}
        _Tint("Tint", Color) = (1, 1, 1, 1)
        _Blend("Daylight", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURECUBE(_Night); SAMPLER(sampler_Night);
            TEXTURECUBE(_Day); SAMPLER(sampler_Day);
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Blend;
            CBUFFER_END
            struct Varying { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };
            Varying Vert(float4 position : POSITION)
            {
                Varying o;
                o.position = TransformObjectToHClip(position.xyz);
                o.direction = position.xyz;
                return o;
            }
            half4 Frag(Varying i) : SV_Target
            {
                half3 night = SAMPLE_TEXTURECUBE(_Night, sampler_Night, i.direction).rgb;
                half3 day = SAMPLE_TEXTURECUBE(_Day, sampler_Day, i.direction).rgb;
                return half4(lerp(night, day, _Blend) * _Tint.rgb, 1);
            }
            ENDHLSL
        }
    }
}
