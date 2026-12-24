#ifndef GAMORA_SKY_INCLUDED
#define GAMORA_SKY_INCLUDED
// One sky for everything: the skybox draws it and the sea reflects it, so they always match.
// All values are set by SeaSky.cs.
TEXTURE2D(_SkyNoise); SAMPLER(sampler_SkyNoise);
float3 _SkySunDir;
float3 _SkySunColor, _SkyZenith, _SkyHorizon, _SkyCloudLit, _SkyCloudDark;
float4 _SkyCloud;      // coverage, softness, scale, speed
float4 _SkyExtra;      // sun disc strength, lightning flash, cloud opacity, time
float3 _SkyFlashDir;

float SkyNoiseLod(float2 p, float lod)
{
    float n = SAMPLE_TEXTURE2D_LOD(_SkyNoise, sampler_SkyNoise, p, lod).r * 0.53;
    n += SAMPLE_TEXTURE2D_LOD(_SkyNoise, sampler_SkyNoise, p * 2.17 + 0.31, lod).g * 0.27;
    n += SAMPLE_TEXTURE2D_LOD(_SkyNoise, sampler_SkyNoise, p * 4.63 + 0.73, lod).b * 0.135;
    n += SAMPLE_TEXTURE2D_LOD(_SkyNoise, sampler_SkyNoise, p * 9.71 + 0.17, lod).r * 0.065;
    return n;
}

float3 GamoraSky(float3 dir, float disc, float lod)
{
    float up = saturate(dir.y);
    float mu = saturate(dot(dir, _SkySunDir));
    float3 col = lerp(_SkyHorizon, _SkyZenith, 1.0 - pow(1.0 - up, 3.2));
    col += _SkySunColor * (pow(mu, 6.0) * 0.10 + pow(mu, 64.0) * 0.22) * (1.0 - 0.5 * _SkyExtra.z);
    col += _SkySunColor * smoothstep(0.99965, 0.99988, mu) * 22.0 * disc * _SkyExtra.x;

    if (dir.y > 0.005)
    {
        float2 p = dir.xz / (dir.y + 0.16) * _SkyCloud.z + _SkyExtra.w * _SkyCloud.w * float2(1.0, 0.35);
        float n = SkyNoiseLod(p, lod);
        float cut = 1.0 - _SkyCloud.x;
        float d = smoothstep(cut, cut + _SkyCloud.y, n);
        float2 toSun = normalize(_SkySunDir.xz + 1e-4) * 0.018;
        float n2 = SkyNoiseLod(p + toSun, lod);
        float light = saturate(0.55 + (n - n2) * 7.0 - d * 0.28);
        float3 cloud = lerp(_SkyCloudDark, _SkyCloudLit, light);
        cloud += _SkySunColor * pow(mu, 10.0) * (1.0 - d) * 0.6;                       // silver lining
        float flash = _SkyExtra.y * (0.35 + 2.2 * pow(saturate(dot(dir, _SkyFlashDir)), 14.0)) * (0.4 + n);
        cloud += float3(0.62, 0.74, 1.0) * flash;
        float haze = 1.0 - exp(-dir.y * 7.0);
        col = lerp(col, cloud, d * _SkyExtra.z * haze);
    }
    col += float3(0.10, 0.13, 0.20) * _SkyExtra.y * 0.35;
    return col;
}
#endif
