Shader "Gamora/Realistic Sea"
{
    Properties
    {
        [Normal] _NormalA ("Ripples A", 2D) = "bump" {}
        [Normal] _NormalB ("Ripples B", 2D) = "bump" {}
        _Foam ("Foam (lace, bubbles, patches)", 2D) = "black" {}
        _Absorb ("Light absorbed per metre (rgb)", Vector) = (0.42, 0.105, 0.085, 0)
        _Scatter ("Water body colour", Color) = (0.012, 0.125, 0.135, 1)
        _Crest ("Light through wave crests", Color) = (0.06, 0.42, 0.34, 1)
        _FoamColor ("Foam colour", Color) = (0.93, 0.96, 0.97, 1)
        _Refraction ("Refraction", Range(0, 0.2)) = 0.055
        _Ripple ("Ripple strength", Range(0, 2)) = 0.75
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Sea"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite On ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "GamoraSky.hlsl"
            #include "GamoraSeaWaves.hlsl"

            TEXTURE2D(_NormalA); SAMPLER(sampler_NormalA);
            TEXTURE2D(_NormalB); SAMPLER(sampler_NormalB);
            TEXTURE2D(_Foam); SAMPLER(sampler_Foam);
            CBUFFER_START(UnityPerMaterial)
                float4 _Absorb; half4 _Scatter; half4 _Crest; half4 _FoamColor; float _Refraction; float _Ripple;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 flat : TEXCOORD1;          // xz before the waves move it, y = height of the wave
                half fog : TEXCOORD2;
            };

            V Vert(A v)
            {
                V o;
                float3 w = TransformObjectToWorld(v.positionOS.xyz);
                SeaPoint s = SeaEval(w.xz, v.uv.x);
                o.flat = float3(w.x, s.offset.y, w.z);
                o.positionWS = float3(w.x + s.offset.x, _SeaState.x + s.offset.y, w.z + s.offset.z);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float EyeDepth(float2 uv)
            {
                float d = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    d = lerp(UNITY_NEAR_CLIP_VALUE, 1, d);
                #endif
                return LinearEyeDepth(d, _ZBufferParams);
            }

            half3 SunSpec(half3 N, half3 Vd, half3 L, float rough)
            {
                float3 H = SafeNormalize(L + Vd);
                float nh = saturate(dot(N, H)), lh = saturate(dot(L, H));
                float a2 = rough * rough; a2 *= a2;
                float d = nh * nh * (a2 - 1.0) + 1.0;
                return min(a2 / (d * d * max(0.1, lh * lh) * (rough * 4.0 + 2.0)) * 0.25 * saturate(dot(N, L)), 30.0);
            }

            half4 Frag(V i) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                float3 toCam = GetCameraPositionWS() - i.positionWS;
                float dist = length(toCam);
                float3 Vd = toCam / max(dist, 1e-4);
                float2 xz = i.flat.xz;
                float t = _SeaState.z, storm = _SeaState.y;

                SeaPoint s = SeaEval(xz, dist * 0.004);
                float near = saturate(1.0 - dist / 170.0);
                float3 nA = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalA, sampler_NormalA, xz * 0.085 + t * float2(0.021, 0.016)), 1.0);
                float3 nB = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalB, sampler_NormalB, xz * 0.19 + t * float2(-0.024, 0.031)), 1.0);
                float3 nC = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalA, sampler_NormalA, xz * 0.021 + t * float2(-0.004, 0.007)), 1.0);
                float2 ripple = (nA.xy * 0.55 + nB.xy * 0.45 * near + nC.xy * 0.5) * _Ripple * lerp(0.22, 1.0, near) * (0.55 + 0.75 * storm);
                ripple *= saturate(0.35 - s.shore.x * 1.2);                       // calmer in ankle-deep water
                float3 N = normalize(float3(-s.slope.x - ripple.x, 1.0, -s.slope.y - ripple.y));
                if (dot(N, Vd) < 0.02) N = normalize(N + Vd * (0.04 - dot(N, Vd)));

                // what is under the surface
                float surf = i.positionCS.w;
                float raw = EyeDepth(uv);
                float thick = max(0.0, raw - surf);
                float2 uvR = uv + N.xz * _Refraction * saturate(thick * 0.6) * lerp(0.35, 1.0, near);
                float rawR = EyeDepth(uvR);
                if (rawR < surf) { uvR = uv; rawR = raw; }
                float toRay = dist / max(surf, 1e-3);
                float path = max(0.0, rawR - surf) * toRay;
                float under = max(0.0, raw - surf) * toRay * saturate(Vd.y * 1.0 + 0.05);          // depth straight down, roughly

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = lerp(1.0h, sun.shadowAttenuation, (half)saturate(1.5 - dist / 45.0));
                half3 ambient = SampleSH(half3(0, 1, 0));
                half3 sunCol = sun.color * shadow;

                float3 trans = exp(-(_Absorb.rgb + storm * float3(0.55, 0.62, 0.70)) * path);        // a storm stirs up the sand: murky water
                half3 body = _Scatter.rgb * (sunCol * (0.30 + 0.70 * saturate(sun.direction.y)) + ambient * 1.1);
                half3 water = SampleSceneColor(uvR) * trans + body * (1.0 - trans);
                float lift = saturate((i.flat.y + 0.12) * lerp(1.7, 0.33, storm));
                water += _Crest.rgb * sunCol * lift * (0.10 + 0.9 * pow(saturate(dot(Vd, -normalize(sun.direction + N * 0.45))), 3.0)) * (1.0 - trans.b) * lerp(1.0, 0.45, storm);

                float nv = saturate(dot(N, Vd));
                float F = 0.02 + 0.98 * pow(1.0 - nv, 5.0);
                F *= lerp(0.72, 1.0, near);
                float3 R = reflect(-Vd, N); R.y = abs(R.y) + 0.015; R = normalize(R);
                half3 sky = GamoraSky(R, 0, 2.5);
                half3 col = lerp(water, sky, F);
                float rough = lerp(0.24, 0.11, near) + storm * 0.05;
                col += SunSpec(N, Vd, sun.direction, rough) * sunCol * lerp(1.0, 0.55, storm);

                // lanterns, torch, lightning on the water
                #if defined(_ADDITIONAL_LIGHTS)
                {
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS; inputData.normalizedScreenSpaceUV = uv;
                    uint count = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(count)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS);
                        half3 lc = l.color * l.distanceAttenuation;
                        col += lc * (SunSpec(N, Vd, l.direction, 0.22) + _Scatter.rgb * 0.5 * saturate(dot(N, l.direction)));
                    LIGHT_LOOP_END
                }
                #endif

                // foam: breakers, wash at the edge, whitecaps in a storm
                float4 f1 = SAMPLE_TEXTURE2D(_Foam, sampler_Foam, xz * 0.21 + N.xz * 0.06 + t * float2(0.006, 0.011));
                float4 f2 = SAMPLE_TEXTURE2D(_Foam, sampler_Foam, xz * 0.067 - N.xz * 0.03 - t * float2(0.004, 0.006));
                float pattern = saturate(f1.r * 0.62 + f1.g * 0.30 + f2.r * 0.35) * (0.55 + 0.75 * f2.b);
                float edge = smoothstep(0.34, 0.03, under) * step(1e-4, under) * (0.45 + 0.75 * f2.b);
                float cap = smoothstep(0.42, 0.95, s.fold * 1.35 + storm * 0.10 * i.flat.y) * storm;
                float streak = smoothstep(0.1, 0.9, s.fold + 0.25) * storm * 0.35;
                float amount = saturate(edge * 0.80 + s.crest * 1.05 * smoothstep(0.30, 0.90, s.crest) + cap + streak);
                float foam = smoothstep(1.0 - amount, 1.0 - amount * 0.42 + 0.03, pattern + amount * 0.10) * saturate(amount * 2.2);
                foam *= 0.55 + 0.45 * saturate(pattern * 1.5);
                foam *= lerp(0.75, 1.0, near);
                half3 foamLit = _FoamColor.rgb * (sunCol * (0.28 + 0.55 * saturate(dot(N, sun.direction))) + ambient * 0.85);
                col = lerp(col, foamLit, foam * 0.94);

                half alpha = saturate(under * 11.0 + foam * saturate(under * 40.0));
                alpha = max(alpha, saturate((dist - 60.0) * 0.1));
                col = MixFog(col, i.fog);
                return half4(max(col, 0), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
