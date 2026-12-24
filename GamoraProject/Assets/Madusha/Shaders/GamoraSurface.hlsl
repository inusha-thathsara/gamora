#ifndef GAMORA_SURFACE_INCLUDED
#define GAMORA_SURFACE_INCLUDED
// shared helpers for the beach ground and the plants
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float3 _LightDirection;

float4 GamoraShadowClip(float3 positionWS, float3 normalWS)
{
    float4 c = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
    #if UNITY_REVERSED_Z
        c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
    #else
        c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
    #endif
    return c;
}

InputData GamoraInput(float3 positionWS, float3 normalWS, float4 positionCS, half fog)
{
    InputData d = (InputData)0;
    d.positionWS = positionWS;
    d.positionCS = positionCS;
    d.normalWS = normalWS;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    d.shadowCoord = TransformWorldToShadowCoord(positionWS);
    d.fogCoord = fog;
    d.bakedGI = SampleSH(normalWS);
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    d.shadowMask = half4(1, 1, 1, 1);
    return d;
}
#endif
