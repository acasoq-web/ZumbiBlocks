// Character surface. The alpha of the sheet selects the pixels that take the skin (1/3), shirt (2/3) and trousers (1)
// colours; zero keeps the painted colour. The alpha of each colour sets its strength.
Shader "ZumbiBlocks/Character"
{
    Properties
    {
        [MainTexture] _BaseMap("Sheet", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _SkinColor("Skin", Color) = (1, 1, 1, 0)
        _ShirtColor("Shirt", Color) = (1, 1, 1, 0)
        _TrousersColor("Trousers", Color) = (1, 1, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _SkinColor, _ShirtColor, _TrousersColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "ClassicLighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Input { float4 position : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varying
            {
                float4 position : SV_POSITION;
                // Read inside the triangle, so that the borders of a body part never show its neighbour on the sheet.
                centroid float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
            };

            Varying Vert(Input v)
            {
                Varying o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varying i) : SV_Target
            {
                half4 sheet = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half part = round(sheet.a * 3);
                half4 tint = part == 1 ? _SkinColor : part == 2 ? _ShirtColor : part == 3 ? _TrousersColor : 0;
                half3 color = lerp(sheet.rgb * _BaseColor.rgb, tint.rgb, tint.a);
                return half4(ClassicLighting(i.world, i.normal, i.position, color, half4(0, 0, 0, 1)), 1);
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
            float4 Vert(float4 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position.xyz); }
            half Frag(float4 position : SV_POSITION) : SV_Target { return position.z; }
            ENDHLSL
        }
    }
}
