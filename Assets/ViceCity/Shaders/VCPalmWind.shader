Shader "ViceCity/PalmWind"
{
    Properties
    {
        _BaseMap ("Albedo (alpha cut-out)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.35
        _SSSColor ("Translucency Tint", Color) = (0.62, 0.78, 0.28, 1)
        _Translucency ("Translucency", Range(0, 2)) = 0.85
        _WindStrength ("Wind Strength (m)", Range(0, 1.5)) = 0.22
        _WindSpeed ("Wind Speed", Range(0, 6)) = 1.4
        _WindHeightBase ("Wind Base Height (local Y)", Float) = 21.0
        _WindHeightRange ("Wind Height Range", Float) = 20.0
        _Flutter ("Leaf Flutter", Range(0, 0.3)) = 0.035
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
                half _WindStrength;
                half _WindSpeed;
                half _WindHeightBase;
                half _WindHeightRange;
                half _Flutter;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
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

            float3 WindOffset(float3 wp, float localY, half t)
            {
                half sway = saturate((localY - _WindHeightBase) / max(_WindHeightRange, 0.001));
                half phase = t * _WindSpeed;
                float a = phase + wp.x * 0.35 + wp.z * 0.27;
                float b = phase * 2.3 + wp.x * 0.9 + wp.z * 0.71;
                float f = sin(phase * 4.1 + wp.x * 2.3 + wp.z * 1.9);
                float3 off;
                off.x = (sin(a) * 0.8 + sin(b) * 0.2) * _WindStrength * sway + f * _Flutter * sway;
                off.z = (cos(a * 0.9 + 1.3) * 0.7 + sin(b * 1.1 + 0.4) * 0.25) * _WindStrength * sway + f * _Flutter * sway * 0.6;
                off.y = sin(a * 1.7) * 0.12 * _WindStrength * sway;
                return off;
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                wp += WindOffset(wp, v.positionOS.y, _Time.y);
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
                half _WindStrength;
                half _WindSpeed;
                half _WindHeightBase;
                half _WindHeightRange;
                half _Flutter;
            CBUFFER_END

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            float3 WindOffsetShadow(float3 wp, float localY, half t)
            {
                half sway = saturate((localY - _WindHeightBase) / max(_WindHeightRange, 0.001));
                half phase = t * _WindSpeed;
                float a = phase + wp.x * 0.35 + wp.z * 0.27;
                float b = phase * 2.3 + wp.x * 0.9 + wp.z * 0.71;
                float f = sin(phase * 4.1 + wp.x * 2.3 + wp.z * 1.9);
                float3 off;
                off.x = (sin(a) * 0.8 + sin(b) * 0.2) * _WindStrength * sway + f * _Flutter * sway;
                off.z = (cos(a * 0.9 + 1.3) * 0.7 + sin(b * 1.1 + 0.4) * 0.25) * _WindStrength * sway + f * _Flutter * sway * 0.6;
                off.y = sin(a * 1.7) * 0.12 * _WindStrength * sway;
                return off;
            }

            Varyings vertShadow(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                wp += WindOffsetShadow(wp, v.positionOS.y, _Time.y);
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
