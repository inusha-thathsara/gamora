Shader "Gamora/Beach Ocean"
{
    Properties
    {
        _Shallows ("Shallows", Color) = (0.12, 0.52, 0.47, 1)
        _DeepWater ("Deep Water", Color) = (0.025, 0.22, 0.29, 1)
        _SkyReflection ("Sky Reflection", Color) = (0.48, 0.68, 0.74, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallows;
                half4 _DeepWater;
                half4 _SkyReflection;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fog : TEXCOORD1;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output;
                float3 p = TransformObjectToWorld(positionOS.xyz);
                p.y += 0.13 * sin(dot(p.xz, float2(0.05, 0.10)) + _Time.y * 0.7);
                p.y += 0.08 * sin(dot(p.xz, float2(-0.10, 0.06)) - _Time.y * 0.9);
                output.positionWS = p;
                output.positionCS = TransformWorldToHClip(p);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float2 WaveSlope(float2 p, float2 direction, float frequency, float speed, float slope)
            {
                return direction * (slope * cos(dot(p, direction) * frequency + _Time.y * speed));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionWS;
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool hasBottom = depth > 0.00001;
                #else
                    bool hasBottom = depth < 0.99999;
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, depth);
                #endif
                float waterDepth = 10.0;
                if (hasBottom)
                {
                    float3 bottom = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                    waterDepth = max(0.0, p.y - bottom.y);
                }

                float3 toCamera = GetCameraPositionWS() - p;
                float distanceFade = 1.0 - smoothstep(28.0, 185.0, length(toCamera));
                float2 wavePosition = p.xz + float2(
                    sin(dot(p.xz, float2(0.28, 0.17)) + _Time.y * 0.42),
                    sin(dot(p.xz, float2(-0.16, 0.29)) - _Time.y * 0.31)) * 0.85;
                float2 slope = WaveSlope(wavePosition, float2(0.37, 0.93), 1.6, -1.9, 0.12)
                             + WaveSlope(wavePosition, float2(-0.81, 0.59), 2.9, -2.6, 0.075)
                             + WaveSlope(wavePosition, float2(0.95, 0.31), 5.3, -3.2, 0.045);
                slope *= lerp(0.10, 1.0, distanceFade);
                float3 normal = normalize(float3(-slope.x, 1.0, -slope.y));
                float3 view = normalize(toCamera);
                float fresnel = 0.025 + 0.86 * pow(1.0 - saturate(dot(view, normal)), 5.0);

                Light sun = GetMainLight();
                half daylight = clamp(dot(sun.color, half3(0.2126, 0.7152, 0.0722)) * 1.25, 0.12, 1.0);
                float3 halfVector = SafeNormalize(view + sun.direction);
                half glint = pow(saturate(dot(normal, halfVector)), 110.0) * 0.85;
                half depthTint = 1.0 - exp(-waterDepth * 0.55);
                half3 water = lerp(_Shallows.rgb, _DeepWater.rgb, depthTint);
                float reflectedElevation = saturate(reflect(-view, normal).y);
                half3 reflectedSky = _SkyReflection.rgb * lerp(1.35, 0.65, reflectedElevation);
                half3 color = lerp(water, reflectedSky, fresnel) * daylight + sun.color * glint;

                float wash = sin(p.z * 3.0 + p.x * 0.27 - _Time.y * 2.4)
                           + 0.38 * sin(p.x * 4.9 - p.z * 1.6 + _Time.y);
                half foam = smoothstep(0.04, 0.13, waterDepth) * (1.0 - smoothstep(0.14, 0.7, waterDepth));
                foam *= smoothstep(-0.3, 0.75, wash) * distanceFade;
                color = lerp(color, half3(0.74, 0.87, 0.86) * daylight, foam * 0.73);
                half alpha = max(foam * 0.82, saturate(0.24 + depthTint * 0.75 + fresnel * 0.65));
                return half4(MixFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
