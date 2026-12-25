// A soft shaft of light (searchlights in rain). Additive, fades along its length, at its edges and where it meets the ground.
Shader "Gamora/Light Beam"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.55, 0.6, 0.7, 1)
        _Strength ("Strength", Range(0, 2)) = 0.35
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Strength;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float2 uv : TEXCOORD2; float fog : TEXCOORD3; };
            V Vert(A i)
            {
                V o; o.w = TransformObjectToWorld(i.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; o.fog = ComputeFogFactor(o.p.z); return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 v = normalize(GetWorldSpaceViewDir(i.w));
                half edge = pow(saturate(abs(dot(normalize(i.n), v))), 2.2);
                half along = pow(saturate(1.0 - i.uv.y), 1.7) * smoothstep(0.0, 0.05, i.uv.y);
                float2 s = GetNormalizedScreenSpaceUV(i.p);
                float scene = LinearEyeDepth(SampleSceneDepth(s), _ZBufferParams);
                half soft = saturate((scene - i.p.w) * 0.8) * saturate((i.p.w - 1.5) * 0.12);
                half3 c = _Color.rgb * (_Strength * edge * along * soft);
                return half4(c * saturate(ComputeFogIntensity(i.fog) + 0.15), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
