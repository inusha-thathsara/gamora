// Sand that gets wet where the waves reach it, rock on the steep parts, forest floor inland. Everything is mapped from
// world position, so the terrain mesh needs no UVs.
Shader "Gamora/Beach Ground"
{
    Properties
    {
        _SandMap ("Sand", 2D) = "white" {}
        [Normal] _SandNormal ("Sand normal", 2D) = "bump" {}
        _RockMap ("Rock", 2D) = "gray" {}
        [Normal] _RockNormal ("Rock normal", 2D) = "bump" {}
        _ForestMap ("Forest floor", 2D) = "gray" {}
        [Normal] _ForestNormal ("Forest normal", 2D) = "bump" {}
        _FoamMap ("Foam (for light patterns under water)", 2D) = "black" {}
        _SandTint ("Sand tint", Color) = (1, 1, 1, 1)
        _ForestHeight ("Forest starts at height", Float) = 2.6
        _Mountain ("Mountain mode (far island)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "GamoraSurface.hlsl"
        #include "GamoraSeaWaves.hlsl"
        TEXTURE2D(_SandMap); SAMPLER(sampler_SandMap); TEXTURE2D(_SandNormal); SAMPLER(sampler_SandNormal);
        TEXTURE2D(_RockMap); TEXTURE2D(_RockNormal); TEXTURE2D(_ForestMap); TEXTURE2D(_ForestNormal); TEXTURE2D(_FoamMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _SandTint; float _ForestHeight; float _Mountain;
        CBUFFER_END
        struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog

            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half fog : TEXCOORD2; };
            V Vert(A v)
            {
                V o; o.positionWS = TransformObjectToWorld(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS); o.fog = ComputeFogFactor(o.positionCS.z); return o;
            }

            float3 Tri(TEXTURE2D_PARAM(tex, smp), float3 p, float3 w)
            {
                return SAMPLE_TEXTURE2D(tex, smp, p.zy).rgb * w.x + SAMPLE_TEXTURE2D(tex, smp, p.xz).rgb * w.y + SAMPLE_TEXTURE2D(tex, smp, p.xy).rgb * w.z;
            }
            float3 TriNormal(TEXTURE2D_PARAM(tex, smp), float3 p, float3 w, float3 N, float k)
            {
                float2 x = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, smp, p.zy), k).xy, y = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, smp, p.xz), k).xy, z = UnpackNormalScale(SAMPLE_TEXTURE2D(tex, smp, p.xy), k).xy;
                return normalize(N + float3(0, x.y, x.x) * w.x + float3(y.x, 0, y.y) * w.y + float3(z.x, z.y, 0) * w.z);
            }

            half4 Frag(V i) : SV_Target
            {
                float3 p = i.positionWS; float3 N = normalize(i.normalWS);
                float3 w = pow(abs(N), 5.0); w /= (w.x + w.y + w.z);
                float dist = distance(p, GetCameraPositionWS());
                float n1 = SAMPLE_TEXTURE2D(_SeaNoise, sampler_SeaNoise, p.xz * 0.017).r, n2 = SAMPLE_TEXTURE2D(_SeaNoise, sampler_SeaNoise, p.xz * 0.093).g;
                float vary = (n1 - 0.5) + (n2 - 0.5) * 0.6;

                // sand: two scales mixed so the tiling never shows
                float2 uvA = p.xz * 0.34, uvB = float2(p.x * 0.8 - p.z * 0.6, p.x * 0.6 + p.z * 0.8) * 0.083;
                float mixAB = saturate(0.35 + dist * 0.018 + vary * 0.4);
                float3 sand = lerp(SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uvA).rgb, SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uvB).rgb, mixAB) * _SandTint.rgb;
                sand *= 1.0 + vary * 0.34;
                float2 sn = UnpackNormalScale(SAMPLE_TEXTURE2D(_SandNormal, sampler_SandNormal, uvA), 0.85).xy * (1.0 - mixAB * 0.75)
                          + UnpackNormalScale(SAMPLE_TEXTURE2D(_SandNormal, sampler_SandNormal, uvB), 0.9).xy * 0.7;
                float3 sandN = normalize(N + float3(sn.x, 0, sn.y));

                // how high the water reaches here, right now and a moment ago
                float over = p.y - _SeaState.x;
                float2 shore = SeaShore(p.xz);
                float along = (SeaAlong(p.xz) - 0.5) * 9.0;
                float wash = 0.075 * sin(6.2831853 * _SeaState.z / 5.2 + along);
                float soaked = smoothstep(0.34, 0.12, over + vary * 0.12);
                float film = smoothstep(0.075, 0.0, over - max(wash, -0.02) + vary * 0.03);
                float wet = saturate(soaked * 0.8 + film) * (1.0 - _Mountain);
                sand *= lerp(1.0, float3(0.47, 0.44, 0.42), wet);
                sandN = normalize(lerp(sandN, N, film * 0.85 + soaked * 0.25));

                float farK = saturate(dist / 70.0);
                float3 q = p * float3(1.0, 1.7, 1.0) + vary * 6.0;                                    // layers lie flat, slightly warped
                float3 rock = lerp(Tri(TEXTURE2D_ARGS(_RockMap, sampler_SandMap), p * 0.16, w), Tri(TEXTURE2D_ARGS(_RockMap, sampler_SandMap), q * 0.040, w), 0.35 + 0.45 * farK);
                rock = lerp(rock, Tri(TEXTURE2D_ARGS(_RockMap, sampler_SandMap), q * 0.0125, w), 0.40);
                float layer = SAMPLE_TEXTURE2D(_SeaNoise, sampler_SeaNoise, float2((p.x + p.z) * 0.004, p.y * 0.075 + n1 * 0.35)).b;
                rock *= lerp(0.62, 1.30, smoothstep(0.36, 0.64, layer)) * (0.80 + 0.55 * n1);
                rock = lerp(rock, rock * float3(1.12, 0.98, 0.82), smoothstep(0.45, 0.7, n2));
                float3 rockN = TriNormal(TEXTURE2D_ARGS(_RockNormal, sampler_SandNormal), p * 0.16, w, N, 1.1 * (1.0 - 0.7 * farK));
                rockN = TriNormal(TEXTURE2D_ARGS(_RockNormal, sampler_SandNormal), q * 0.032, w, rockN, 1.5);
                float3 forest = SAMPLE_TEXTURE2D(_ForestMap, sampler_SandMap, p.xz * 0.27).rgb * 1.25;
                float3 forestN = TriNormal(TEXTURE2D_ARGS(_ForestNormal, sampler_SandNormal), p * 0.27, float3(0, 1, 0), N, 0.8);

                float kRock = smoothstep(0.80, 0.62, N.y + vary * 0.16);
                kRock *= 1.0 - 0.85 * smoothstep(0.50, 0.66, n1 * 0.65 + n2 * 0.35 + saturate((p.y - 22.0) * 0.012)) * smoothstep(5.0, 11.0, p.y);     // green ledges on the cliffs
                float kForest = smoothstep(0.0, 1.5, p.y - _ForestHeight + vary * 3.2) * (1.0 - kRock);
                // far island and cliff tops: jungle canopy seen from far away
                float3 canopy = lerp(float3(0.045, 0.085, 0.022), float3(0.125, 0.18, 0.05), saturate(n2 * 1.5 - 0.25 + vary * 0.4));
                forest = lerp(forest, canopy, max(_Mountain, smoothstep(9.0, 14.0, p.y)));
                kRock *= lerp(1.0, 0.75, _Mountain); kForest = lerp(kForest, 1.0 - kRock, _Mountain);

                float3 alb = lerp(lerp(sand, forest, kForest), rock, kRock);
                float3 nn = normalize(lerp(lerp(sandN, forestN, kForest), rockN, kRock));
                float smooth = lerp(lerp(0.10, lerp(0.42, 0.86, film), wet), 0.12, max(kForest, kRock));
                smooth = lerp(smooth, 0.45, kRock * soaked * (1.0 - _Mountain));

                // sunlight patterns on the sea floor
                if (over < -0.02)
                {
                    float t = _SeaState.z;
                    float ca = min(SAMPLE_TEXTURE2D(_FoamMap, sampler_SandMap, p.xz * 0.17 + t * 0.021).r, SAMPLE_TEXTURE2D(_FoamMap, sampler_SandMap, p.xz * 0.14 - t * float2(0.017, 0.024) + 0.4).r);
                    alb *= 1.0 + ca * 2.6 * saturate(-over * 2.0) * saturate(1.0 + over * 0.2);
                }

                SurfaceData s = (SurfaceData)0;
                s.albedo = alb; s.smoothness = smooth; s.occlusion = 1; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = GamoraInput(p, nn, i.positionCS, i.fog);
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode" = "ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(A v) : SV_POSITION { return GamoraShadowClip(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS)); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(A v) : SV_POSITION { return TransformObjectToHClip(v.positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V Vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 Frag(V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
