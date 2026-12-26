// Static surface: texture times colour, highlights, optional cutout or transparency, optional glow.
Shader "ZumbiBlocks/Surface"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _ShineMap("Highlight colour (RGB), sharpness (A)", 2D) = "white" {}
        _ShineColor("Highlight colour, sharpness", Color) = (0, 0, 0, 1)
        _Glow("Glow", Range(0, 1)) = 0
        _Cutoff("Cutout", Range(0, 1)) = .5
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Use cutout", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Hidden faces", Float) = 2
        [HideInInspector] _SrcBlend("Source blend", Float) = 1
        [HideInInspector] _DstBlend("Destination blend", Float) = 0
        [HideInInspector] _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ShineMap); SAMPLER(sampler_ShineMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _ShineColor;
            half _Glow, _Cutoff;
        CBUFFER_END

        struct Input { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varying
        {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 world : TEXCOORD1;
            half3 normal : TEXCOORD2;
        };

        Varying Vert(Input v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Varying o;
            o.world = TransformObjectToWorld(v.position.xyz);
            o.position = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(v.normal);
            o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
            return o;
        }

        half4 Albedo(float2 uv)
        {
            half4 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
            #if defined(_ALPHATEST_ON)
            clip(color.a - _Cutoff);
            #endif
            return color;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include "ClassicLighting.hlsl"

            half4 Frag(Varying i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 color = Albedo(i.uv);
                // The blended normal keeps its shorter length between the vertices, which gives soft, straight gradients.
                half3 normal = i.normal * IS_FRONT_VFACE(face, 1, -1);
                half4 shine = SAMPLE_TEXTURE2D(_ShineMap, sampler_ShineMap, i.uv) * _ShineColor;
                color.rgb = max(ClassicLighting(i.world, normal, i.position, color.rgb, shine), color.rgb * _Glow);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            half Frag(Varying i) : SV_Target
            {
                Albedo(i.uv);
                return i.position.z;
            }
            ENDHLSL
        }
    }
}
