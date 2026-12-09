Shader "Gamora/Offshore Mist"
{
    Properties
    {
        _SeaMist ("Sea Mist", Color) = (0.42, 0.54, 0.57, 1)
        _SkyMist ("Sky Mist", Color) = (0.53, 0.64, 0.67, 1)
        _FadeEnds ("Fade Ends", Float) = 1
        _FadeBelowWater ("Fade Below Water", Float) = 1
        _NearFade ("Clear Radius", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "RenderType" = "Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SeaMist;
                half4 _SkyMist;
                half _FadeEnds;
                half _FadeBelowWater;
                float _NearFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half density : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.density = input.color.a;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 drift = input.positionWS.xz - _Time.y * float2(0.9, 0.35);
                float swell = sin(dot(drift, float2(0.044, 0.07))) * 0.048
                            + sin(dot(drift, float2(0.109, -0.028))) * 0.022;
                float alongEdge = min(input.uv.x, 1.0 - input.uv.x);
                float edge = lerp(1.0, smoothstep(0.0, 0.15, alongEdge), _FadeEnds);
                float height = input.uv.y + swell;
                float veil = 1.0 - smoothstep(0.57, 0.97, height);
                float waterBlend = lerp(1.0, smoothstep(-17.0, -2.0, input.positionWS.y), _FadeBelowWater);
                float nearBlend = _NearFade > 0.0
                    ? smoothstep(_NearFade, _NearFade + 14.0, distance(GetCameraPositionWS(), input.positionWS))
                    : 1.0;
                float colorMix = smoothstep(0.32, 0.97, height);
                return half4(lerp(_SeaMist.rgb, _SkyMist.rgb, colorMix), veil * waterBlend * nearBlend * edge * input.density);
            }
            ENDHLSL
        }
    }
}
