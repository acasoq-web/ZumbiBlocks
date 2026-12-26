// Calm water with soft currents and curved lines of foam. The pattern belongs to the world and not to the model, so it has
// the same size on a puddle and on a sea. Where something touches the water, foam surrounds it.
Shader "ZumbiBlocks/Water"
{
    Properties
    {
        [MainColor] _BaseColor("Deep", Color) = (.04, .34, .60, .95)
        _CurrentColor("Currents", Color) = (.09, .57, .78, .95)
        _ShallowColor("Shallow", Color) = (.42, .90, .93, .55)
        _FoamColor("Foam", Color) = (.96, 1, 1, .97)
        _SkyColor("Seen from the side", Color) = (.60, .85, .95, .98)
        _Cell("Distance between the lines, in metres", Range(.5, 20)) = 4
        _Speed("Speed", Range(0, 5)) = 1
        _Foam("Amount of foam", Range(0, 1)) = .45
        _Shore("Height of the foam on the shore, in metres", Range(0, 1)) = .1
        _Clarity("Depth that can still be seen, in metres", Range(.1, 20)) = 2
    }
    SubShader
    {
        // Drawn before smoke and other transparent effects, which can be in front of it.
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ClassicLighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _CurrentColor, _ShallowColor, _FoamColor, _SkyColor;
                float _Cell, _Speed;
                half _Foam, _Shore, _Clarity;
            CBUFFER_END

            struct Input { float4 position : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varying { float4 position : SV_POSITION; float3 world : TEXCOORD0; };

            Varying Vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varying o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.position = TransformWorldToHClip(o.world);
                return o;
            }

            float2 Hash(float2 cell)
            {
                float3 p = frac(cell.xyx * float3(.1031, .1030, .0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.xx + p.yz) * p.zy);
            }

            // Rounded lines between points that move slowly: 0 around a point, 1 where three of them are equally near.
            float Lines(float2 place, float time)
            {
                const float Sharpness = 11;
                float2 cell = floor(place), part = place - cell;
                float nearest = 8, sum = 0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 offset = float2(x, y), random = Hash(cell + offset);
                        float range = length(offset + .5 + .4 * sin(time * (.6 + .6 * random.yx) + 6.2832 * random) - part);
                        nearest = min(nearest, range);
                        sum += exp(-Sharpness * range);
                    }
                return (nearest * Sharpness + log(sum)) / 1.0986;
            }

            half4 Frag(Varying i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float time = _Time.y * _Speed;
                bool above = IS_FRONT_VFACE(face, true, false);
                half3 view = GetWorldSpaceNormalizeViewDir(i.world);

                // Height of the water over what lies behind it. Without a picture of the depth the water counts as deep.
                float2 screen = GetNormalizedScreenSpaceUV(i.position);
                float3 ground = ComputeWorldSpacePosition(screen, SampleSceneDepth(screen), UNITY_MATRIX_I_VP);
                float depth = above ? i.world.y - ground.y : 1000;
                half shallow = depth < 0 ? 0 : exp(-(depth + distance(ground, i.world) * .3) / _Clarity);

                // Three waves, each one pushed by the one before, bend the lines and mix the colours.
                float2 place = i.world.xz * 3 / _Cell;
                float2 wide = sin(place.yx * float2(.21, .17) + time * float2(.23, -.19) + float2(0, 1.7));
                float2 middle = sin((place.yx + place * float2(.6, -.5)) * float2(.47, .53) + time * float2(-.41, .37) + wide * 1.3);
                float2 small = sin((place.yx + place * float2(-.7, .8)) * float2(1.52, 1.63) + time * float2(.63, .71) + middle * 1.1);
                half current = .5 + .25 * wide.x * middle.y + .25 * sin(dot(place, float2(.11, -.08)) + wide.y * 1.4 + time * .07);
                half4 color = lerp(_BaseColor, _CurrentColor, smoothstep(.12, .85, current));
                color = lerp(color, _ShallowColor, shallow);

                // Lines thinner than a pixel would flicker, so the surface becomes even in the distance.
                float pixel = max(length(ddx(place)), length(ddy(place)));
                half detail = saturate(1.35 - pixel * 1.5);
                half lines = Lines((place + wide * .95 + middle * .62 + small * .46) * .34, time * .65);
                half limit = lerp(.94, .1, _Foam) + .5 * smoothstep(.22, .66, current);
                half foam = smoothstep(limit, limit + .05 + pixel * .6, lines) * detail;
                half3 glow = lerp(_ShallowColor.rgb, _FoamColor.rgb, shallow * .7);
                color.rgb = lerp(color.rgb, glow, smoothstep(.02, .95, lines) * .42 * detail);

                // Foam on everything that comes out of the water, and a thin wave that leaves it. A level floor just below the
                // surface would be all white, so it has none.
                half3 slope = normalize(cross(ddy(ground), ddx(ground)));
                half swell = .5 + .5 * sin(time * 1.1 + middle.x * 2);
                half edge = _Shore * (1 + swell + .5 * small.y);
                half shore = 1 - smoothstep(edge, edge * 1.3 + .001, depth);
                half wave = 1 - smoothstep(.3, .6, abs(depth / max(_Shore, .001) - 3.2 - 2.2 * swell));
                foam = max(foam, max(shore, wave * (1 - swell) * .7) * step(0, depth) * step(abs(slope.y), .9985));

                half side = pow(1 - saturate(abs(view.y)), 4);
                color = lerp(color, _SkyColor, side * .75);
                color = lerp(color, _FoamColor, foam);

                half3 normal = normalize(half3(middle.x * .06, above ? 1 : -1, middle.y * .06));
                return half4(ClassicLighting(i.world, normal, i.position, color.rgb, half4(.2, .23, .23, .35)), color.a);
            }
            ENDHLSL
        }
    }
}
