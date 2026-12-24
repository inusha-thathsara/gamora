#ifndef GAMORA_SEA_WAVES_INCLUDED
#define GAMORA_SEA_WAVES_INCLUDED
// The same waves as SeaWaves.cs (which the ship, barrels and crates float on). Change both together.
#define SEA_WAVES 10
float4 _SeaWaveA[SEA_WAVES];   // direction x, direction z, k, amplitude
float4 _SeaWaveB[SEA_WAVES];   // omega, sideways amplitude, phase, depth where the wave has full height
float4 _SeaState;              // sea level, storm 0..1, time, shore wave height
float4 _SeaShoreRect;          // min x, min z, 1 / size x, 1 / size z
TEXTURE2D(_SeaShoreTex); SAMPLER(sampler_SeaShoreTex);   // r = ground height above the sea, g = metres to the shoreline (+ = out at sea)
TEXTURE2D(_SeaNoise); SAMPLER(sampler_SeaNoise);

struct SeaPoint { float3 offset; float2 slope; float fold; float crest; float2 shore; };

float2 SeaShore(float2 xz)
{
    float2 uv = (xz - _SeaShoreRect.xy) * _SeaShoreRect.zw;
    float2 e = abs(uv - 0.5) * 2.0;
    float outside = smoothstep(0.96, 1.0, max(e.x, e.y));
    float2 s = SAMPLE_TEXTURE2D_LOD(_SeaShoreTex, sampler_SeaShoreTex, saturate(uv), 0).rg;
    return lerp(s, float2(-12.0, 80.0), outside);
}

float SeaAlong(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_SeaNoise, sampler_SeaNoise, xz * 0.011, 0).r; }

SeaPoint SeaEval(float2 xz, float spacing)
{
    SeaPoint o; o.offset = 0; o.slope = 0; o.fold = 0; o.crest = 0;
    o.shore = SeaShore(xz);
    float depth = max(0.0, -o.shore.x);
    float t = _SeaState.z;
    [unroll] for (int i = 0; i < SEA_WAVES; i++)
    {
        float4 a = _SeaWaveA[i], b = _SeaWaveB[i];
        float len = 6.2831853 / a.z;
        float amp = a.w * smoothstep(0.0, 1.0, saturate(depth / b.w)) * saturate(len / max(0.01, spacing * 3.0) - 0.5);
        float side = b.y * amp;
        float ph = a.z * dot(a.xy, xz) - b.x * t + b.z;
        float s, c; sincos(ph, s, c);
        o.offset.y += amp * s;
        o.offset.xz += a.xy * (side * c);
        o.slope += a.xy * (amp * a.z * c);
        o.fold += side * a.z * s;
    }
    // small breakers that run up the beach
    float d = o.shore.y;
    float n = (SeaAlong(xz) - 0.5) * 9.0;
    float run = 0.5 + 0.5 * sin(6.2831853 * (d / 7.0 + t / 5.2) + n);
    float env = smoothstep(0.2, 3.0, d) * smoothstep(17.0, 6.0, d);
    float shape = run * run * run;
    o.offset.y += shape * env * _SeaState.w;
    o.offset.y += 0.075 * sin(6.2831853 * t / 5.2 + n) * smoothstep(5.0, 0.0, d);
    o.crest = shape * env;
    return o;
}
#endif
