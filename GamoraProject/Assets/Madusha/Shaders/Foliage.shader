// Palms, trees, ferns: leaves that move in the wind and let the sun shine through.
// Vertex colour: r = how far it sways, g = its own rhythm, b = shade inside the crown.
Shader "Gamora/Foliage"
{
    Properties
    {
        _BaseMap ("Leaves", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Cut-out", Range(0, 1)) = 0.4
        _Translucency ("Sun through leaves", Range(0, 2)) = 0.9
        _Smoothness ("Shine", Range(0, 1)) = 0.28
        _Wind ("Wind", Range(0, 2)) = 1
        _Normal ("Normal strength", Range(0, 2)) = 0
        _ThroughTint ("Colour of the sun through it", Color) = (1.05, 1.15, 0.45, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "GamoraSurface.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Cutoff, _Translucency, _Smoothness, _Wind, _Normal; half4 _ThroughTint;
        CBUFFER_END
        float4 _GamoraWind;      // direction x, z, strength, gust speed
        struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };

        float3 Sway(float3 w, half4 c)
        {
            float t = _Time.y, s = c.r * c.r * _Wind * _GamoraWind.z, ph = c.g * 6.2831853;
            float gust = sin(t * 0.55 * _GamoraWind.w + dot(w.xz, float2(0.045, 0.06))) * 0.5 + 0.5;
            float slow = sin(t * 1.15 * _GamoraWind.w + dot(w.xz, _GamoraWind.xy) * 0.12 + ph * 0.25);
            float quick = sin(t * 3.4 * _GamoraWind.w + ph + w.y * 0.6);
            float bend = (0.10 + 0.16 * gust + 0.09 * slow) * s;
            w.xz += _GamoraWind.xy * bend * 2.2;
            w += float3(quick * 0.030, quick * 0.050 - bend * 0.35, cos(t * 2.9 + ph) * 0.030) * s * (0.6 + gust);
            return w;
        }
        half Leaf(float2 uv, float fade) { half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a; return a - lerp(_Cutoff, _Cutoff * 0.45, fade); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; half4 extra : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V Vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = Sway(TransformObjectToWorld(v.positionOS.xyz), v.color); o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS); o.uv = v.uv; o.extra = half4(v.color.b, ComputeFogFactor(o.positionCS.z), v.color.g, 0); return o;
            }
            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float dist = distance(i.positionWS, GetCameraPositionWS());
                clip(tex.a - lerp(_Cutoff, _Cutoff * 0.45, saturate(dist / 45.0)));
                float3 N = normalize(i.normalWS);
                if (_Normal > 0.01)
                {
                    float3 dpx = ddx(i.positionWS), dpy = ddy(i.positionWS); float2 dux = ddx(i.uv), duy = ddy(i.uv);
                    float3 T = normalize(dpx * duy.y - dpy * dux.y + 1e-6), Bt = normalize(cross(N, T));
                    float3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _Normal);
                    N = normalize(T * nt.x + Bt * nt.y * (dot(cross(N, T), dpy * dux.x - dpx * duy.x) < 0 ? -1 : 1) + N * nt.z);
                }
                SurfaceData s = (SurfaceData)0;
                s.albedo = tex.rgb * _BaseColor.rgb * lerp(0.86, 1.16, i.extra.z);
                s.smoothness = _Smoothness; s.occlusion = i.extra.x; s.alpha = 1; s.normalTS = half3(0, 0, 1);
                InputData d = GamoraInput(i.positionWS, N, i.positionCS, i.extra.y);
                half4 c = UniversalFragmentPBR(d, s);
                Light sun = GetMainLight(d.shadowCoord);
                half thru = pow(saturate(dot(-d.viewDirectionWS, normalize(sun.direction + N * 0.25))), 3.0) * 0.75 + saturate(dot(-N, sun.direction)) * 0.22 + 0.06;
                c.rgb += s.albedo * _ThroughTint.rgb * sun.color * sun.shadowAttenuation * thru * _Translucency * i.extra.x;
                c.rgb = MixFog(c.rgb, i.extra.y);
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
            #pragma multi_compile_instancing
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); o.uv = v.uv; o.positionCS = GamoraShadowClip(Sway(TransformObjectToWorld(v.positionOS.xyz), v.color), TransformObjectToWorldNormal(v.normalOS)); return o; }
            half4 Frag(V i) : SV_Target { clip(Leaf(i.uv, 0)); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode" = "DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            V Vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); o.uv = v.uv; o.positionWS = Sway(TransformObjectToWorld(v.positionOS.xyz), v.color); o.positionCS = TransformWorldToHClip(o.positionWS); return o; }
            half4 Frag(V i) : SV_Target { clip(Leaf(i.uv, saturate(distance(i.positionWS, GetCameraPositionWS()) / 45.0))); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; };
            V Vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); o.uv = v.uv; o.positionWS = Sway(TransformObjectToWorld(v.positionOS.xyz), v.color); o.positionCS = TransformWorldToHClip(o.positionWS); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 Frag(V i) : SV_Target { clip(Leaf(i.uv, saturate(distance(i.positionWS, GetCameraPositionWS()) / 45.0))); return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
