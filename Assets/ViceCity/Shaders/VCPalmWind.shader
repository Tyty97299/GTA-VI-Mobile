Shader "ViceCity/PalmWind"
{
    // v0.4.0 palm wind.
    //  * Height source for the sway weight:
    //      _WindMode = 1  -> vertex colour R (baked height 0 at the trunk base .. 1 at the frond tips,
    //                        V040_Palm_1_1.fbx and any mesh with the gradient baked in)
    //      _WindMode = 0  -> object-space height above the palm origin, normalised by _PalmHeight
    //                        (old PalmTreePack / V034 palms that have no vertex colours)
    //  * Displacement is in WORLD METRES, so the amplitude does not depend on the palm's scale.
    //  * _VCWind is one global vector set once per frame by WorldAtmosphere:
    //      xy = wind direction in XZ (normalised), z = strength multiplier, w = 1 when valid.
    //  * Works with GPU instancing (per-instance phase from the instance origin) and still degrades
    //    gracefully if a mesh is statically batched (object matrix identity -> world-space phase).
    //  * The ShadowCaster pass uses the same displacement so the frond shadows move with the leaves.
    Properties
    {
        _BaseMap ("Albedo (alpha cut-out)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.35
        _SSSColor ("Translucency Tint", Color) = (0.62, 0.78, 0.28, 1)
        _Translucency ("Translucency", Range(0, 2)) = 0.85
        [Header(Wind)]
        _WindMode ("Height Source (0 = mesh height Y, 1 = vertex colour R)", Range(0, 1)) = 1
        _PalmHeight ("Mesh Height for mode 0 (m)", Float) = 14.567
        _WindStrength ("Wind Strength (m at frond tips)", Range(0, 0.6)) = 0.2
        _WindSpeed ("Wind Speed", Range(0, 4)) = 1.0
        _SwayPower ("Sway Weight Curve", Range(0.5, 4)) = 2.0
        _Flutter ("Tip Flutter (m)", Range(0, 0.15)) = 0.04
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _SSSColor;
                half _Cutoff;
                half _Translucency;
                half _WindMode;
                half _PalmHeight;
                half _WindStrength;
                half _WindSpeed;
                half _SwayPower;
                half _Flutter;
            CBUFFER_END

            float4 _VCWind;   // global, set once per frame by WorldAtmosphere

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            float3 PalmWindOffsetWS(float3 wp, half h01, float3 originWS, half t)
            {
                half w = pow(saturate(h01), _SwayPower);
                half valid = step(0.5h, _VCWind.w);
                float2 dir = normalize(lerp(float2(0.86, 0.51), _VCWind.xy, valid));
                half strengthMul = lerp((half)1.0, (half)_VCWind.z, valid);

                // Per-palm phase from the instance origin (GPU instancing). A statically batched mesh
                // has an identity object matrix, so fall back to a low-frequency world-space phase.
                half batched = step(length(originWS.xz), 0.0001);
                float2 phasePos = lerp(originWS.xz, wp.xz * 0.05, batched);
                float phase = dot(phasePos, float2(0.173, 0.131)) + originWS.y * 0.07;

                float tt = t * _WindSpeed;
                // Slow bending sway (two octaves along the wind + a slight lateral swing) with a slow gust envelope.
                half gust = 0.82 + 0.20 * sin(tt * 0.21 + phase * 0.4) + 0.10 * sin(tt * 0.47 + 1.3);
                half sway = sin(tt * 0.95 + phase) * 0.62 + sin(tt * 1.63 + phase * 1.9 + 1.1) * 0.20;
                half lateral = cos(tt * 0.71 + phase * 1.3 + 0.5) * 0.26;
                float2 bend = (dir * sway + float2(-dir.y, dir.x) * lateral) * (gust * strengthMul * _WindStrength * w);

                // Faster small flutter concentrated on the frond tips, varying across the crown.
                half fl = sin(tt * 3.7 + wp.x * 2.3 + wp.z * 1.9 + phase)
                        + 0.55 * sin(tt * 6.1 - wp.x * 3.1 + wp.z * 2.7 + phase * 2.1);
                float2 fdir = dir + float2(-dir.y, dir.x) * cos(tt * 1.9 + phase * 1.7 + wp.z * 0.8);
                float2 flutter = fdir * (fl * _Flutter * w * w * strengthMul * gust);

                half lift = (sin(tt * 1.27 + phase * 1.4) * 0.5 + 0.5) * (_WindStrength * 0.18) * w * strengthMul;
                return float3(bend.x + flutter.x, lift, bend.y + flutter.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float3 originWS = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                half fromY = saturate(v.positionOS.y / max(_PalmHeight, 0.01h));
                half h01 = lerp(fromY, v.color.r, step(0.5h, _WindMode));
                wp += PalmWindOffsetWS(wp, h01, originWS, _Time.y);
                o.positionWS = wp;
                o.positionCS = TransformWorldToHClip(wp);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 albedo = tex * _BaseColor;
                clip(albedo.a - _Cutoff);

                half3 N = normalize(i.normalWS);
                N *= IS_FRONT_VFACE(facing, 1.0h, -1.0h);

                Light mainLight = GetMainLight();
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                    mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                #endif
                half atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half NdotL = saturate(dot(N, mainLight.direction));
                half3 ambient = SampleSH(N);

                half3 lit = albedo.rgb * (ambient + mainLight.color * NdotL * atten);
                // Back-lit translucency: sun shining through the frond.
                half back = saturate(dot(-N, mainLight.direction));
                lit += albedo.rgb * _SSSColor.rgb * _Translucency * back * mainLight.color * atten;
                // Small leaf sheen.
                half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 H = normalize(mainLight.direction + V);
                half spec = pow(saturate(dot(N, H)), 28.0h) * 0.18h * atten;
                lit += mainLight.color * spec;

                lit = MixFog(lit, i.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off
            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _SSSColor;
                half _Cutoff;
                half _Translucency;
                half _WindMode;
                half _PalmHeight;
                half _WindStrength;
                half _WindSpeed;
                half _SwayPower;
                half _Flutter;
            CBUFFER_END

            float4 _VCWind;

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float3 PalmWindOffsetShadowWS(float3 wp, half h01, float3 originWS, half t)
            {
                half w = pow(saturate(h01), _SwayPower);
                half valid = step(0.5h, _VCWind.w);
                float2 dir = normalize(lerp(float2(0.86, 0.51), _VCWind.xy, valid));
                half strengthMul = lerp((half)1.0, (half)_VCWind.z, valid);

                half batched = step(length(originWS.xz), 0.0001);
                float2 phasePos = lerp(originWS.xz, wp.xz * 0.05, batched);
                float phase = dot(phasePos, float2(0.173, 0.131)) + originWS.y * 0.07;

                float tt = t * _WindSpeed;
                half gust = 0.82 + 0.20 * sin(tt * 0.21 + phase * 0.4) + 0.10 * sin(tt * 0.47 + 1.3);
                half sway = sin(tt * 0.95 + phase) * 0.62 + sin(tt * 1.63 + phase * 1.9 + 1.1) * 0.20;
                half lateral = cos(tt * 0.71 + phase * 1.3 + 0.5) * 0.26;
                float2 bend = (dir * sway + float2(-dir.y, dir.x) * lateral) * (gust * strengthMul * _WindStrength * w);

                half fl = sin(tt * 3.7 + wp.x * 2.3 + wp.z * 1.9 + phase)
                        + 0.55 * sin(tt * 6.1 - wp.x * 3.1 + wp.z * 2.7 + phase * 2.1);
                float2 fdir = dir + float2(-dir.y, dir.x) * cos(tt * 1.9 + phase * 1.7 + wp.z * 0.8);
                float2 flutter = fdir * (fl * _Flutter * w * w * strengthMul * gust);

                half lift = (sin(tt * 1.27 + phase * 1.4) * 0.5 + 0.5) * (_WindStrength * 0.18) * w * strengthMul;
                return float3(bend.x + flutter.x, lift, bend.y + flutter.y);
            }

            Varyings vertShadow(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float3 originWS = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                half fromY = saturate(v.positionOS.y / max(_PalmHeight, 0.01h));
                half h01 = lerp(fromY, v.color.r, step(0.5h, _WindMode));
                wp += PalmWindOffsetShadowWS(wp, h01, originWS, _Time.y);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(wp, nWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 fragShadow(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a;
                clip(a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Unlit"
}
