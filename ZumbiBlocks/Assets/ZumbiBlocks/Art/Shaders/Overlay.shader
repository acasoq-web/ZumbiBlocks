// Flat colour drawn over the scene: handles, marks and guides of the map editor.
Shader "ZumbiBlocks/Overlay"
{
    Properties
    {
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest("Depth test", Float) = 4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Hidden faces", Float) = 2
        _Shade("Shading", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Name "Overlay"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest [_ZTest]
            ZWrite Off
            Cull [_Cull]
            // Marks lie on the surfaces of the objects they belong to.
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _ZTest, _Cull, _Shade;
            CBUFFER_END

            struct Input { float4 position : POSITION; float3 normal : NORMAL; };
            struct Varying { float4 position : SV_POSITION; half light : TEXCOORD0; };

            Varying Vert(Input v)
            {
                Varying o;
                o.position = TransformObjectToHClip(v.position.xyz);
                // Faces turned away from the viewer are darker, which shows the shape without any lamp.
                half3 normal = TransformWorldToViewDir(TransformObjectToWorldNormal(v.normal), true);
                o.light = 1 - _Shade * (1 - saturate(normal.z * .7 + normal.y * .3));
                return o;
            }

            half4 Frag(Varying i) : SV_Target
            {
                return half4(_BaseColor.rgb * i.light, _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
