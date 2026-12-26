// Diffuse lighting with highlights and a soft point light falloff, shared by every lit surface of the game.
#ifndef ZUMBIBLOCKS_CLASSIC_LIGHTING_INCLUDED
#define ZUMBIBLOCKS_CLASSIC_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct ClassicSurface
{
    float3 position;
    half3 normal, view, albedo;
    // Colour of the highlights, and their sharpness from 0 to 1. Black turns them off.
    half4 shine;
};

half3 ClassicReflection(ClassicSurface surface, half3 direction)
{
    half highlight = pow(saturate(dot(surface.normal, normalize(direction + surface.view))), surface.shine.a * 128);
    return surface.albedo * saturate(dot(surface.normal, direction)) + surface.shine.rgb * highlight;
}

// Light reflected from a lamp. It keeps its strength near the source and reaches zero at the range and at the edge of a cone.
half3 ClassicLamp(uint index, ClassicSurface surface)
{
    float4 source = _AdditionalLightsPosition[index];
    float3 offset = source.xyz - surface.position * source.w;
    float squared = max(dot(offset, offset), .0001);
    float relative = squared * _AdditionalLightsAttenuation[index].x;
    float falloff = saturate((1 - relative) * 5) / (1 + 25 * relative);
    half3 direction = offset * rsqrt(squared);
    falloff *= AngleAttenuation(_AdditionalLightsSpotDir[index].xyz, direction, _AdditionalLightsAttenuation[index].zw);
    return _AdditionalLightsColor[index].rgb * falloff * ClassicReflection(surface, direction);
}

// Colour of a surface lit by the ambient light, the sun and the lamps.
half3 ClassicLighting(float3 position, half3 normal, float4 clipPosition, half3 albedo, half4 shine)
{
    ClassicSurface surface = { position, normal, GetWorldSpaceNormalizeViewDir(position), albedo, shine };
    Light sun = GetMainLight();
    half3 color = albedo * SampleSH(normal) + sun.color * ClassicReflection(surface, sun.direction);

    #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = position;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(clipPosition);
    #if USE_CLUSTER_LIGHT_LOOP
    for (uint index = 0; index < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); index++)
        color += _AdditionalLightsColor[index].rgb * ClassicReflection(surface, _AdditionalLightsPosition[index].xyz);
    #endif
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        color += ClassicLamp(lightIndex, surface);
    LIGHT_LOOP_END
    #endif
    return color;
}

#endif
