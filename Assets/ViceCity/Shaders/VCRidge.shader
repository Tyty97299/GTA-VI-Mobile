// v0.4.1: coastal ridge shader. Blends rock / scrub / sand albedo by vertex colour
// (R = rock, G = scrub, B = sand), wraps the sun light for soft mountain shading and
// fades into an atmospheric haze colour with camera distance so the ridge sits in the distance.
Shader "ViceCity/RidgeHaze"
{
    Properties
    {
        _TexRock ("Rock", 2D) = "gray" {}
        _TexScrub ("Scrub", 2D) = "green" {}
        _TexSand ("Sand", 2D) = "white" {}
        _RockTint ("Rock Tint", Color) = (1,1,1,1)
        _ScrubTint ("Scrub Tint", Color) = (1,1,1,1)
        _SandTint ("Sand Tint", Color) = (1,1,1,1)
        _HazeColor ("Haze Color", Color) = (0.72,0.80,0.90,1)
        _HazeStart ("Haze Start (m)", Float) = 150
        _HazeEnd ("Haze End (m)", Float) = 620
        _HazeMax ("Haze Max", Range(0,1)) = 0.80
        _SunStrength ("Sun Strength", Range(0,2)) = 1.0
        _Ambient ("Ambient", Color) = (0.55,0.62,0.72,1)
        _AmbientStrength ("Ambient Strength", Range(0,2)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "RidgeForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_TexRock);  SAMPLER(sampler_TexRock);
            TEXTURE2D(_TexScrub); SAMPLER(sampler_TexScrub);
            TEXTURE2D(_TexSand);  SAMPLER(sampler_TexSand);

            CBUFFER_START(UnityPerMaterial)
                float4 _TexRock_ST;
                float _HazeStart, _HazeEnd, _HazeMax, _SunStrength, _AmbientStrength;
                half4 _RockTint, _ScrubTint, _SandTint, _HazeColor, _Ambient;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 wp = IN.positionWS;
                float2 uvFlat = wp.xz * 0.018;
                float2 uvSteep = float2(wp.x * 0.7 + wp.z * 0.7, wp.y) * 0.030;
                float steep = saturate((1.0 - saturate(abs(n.y))) * 1.6);

                half3 rock = lerp(SAMPLE_TEXTURE2D(_TexRock, sampler_TexRock, uvFlat).rgb,
                                  SAMPLE_TEXTURE2D(_TexRock, sampler_TexRock, uvSteep).rgb, steep) * _RockTint.rgb;
                half3 scrub = SAMPLE_TEXTURE2D(_TexScrub, sampler_TexScrub, uvFlat * 1.35).rgb * _ScrubTint.rgb;
                half3 sand = SAMPLE_TEXTURE2D(_TexSand, sampler_TexSand, uvFlat * 1.1).rgb * _SandTint.rgb;

                half3 w = IN.color.rgb;
                half wsum = max(w.r + w.g + w.b, 0.0001);
                w /= wsum;
                half3 albedo = rock * w.r + scrub * w.g + sand * w.b;

                Light sun = GetMainLight();
                half ndl = saturate(dot(n, sun.direction));
                half wrap = ndl * 0.72 + 0.28;
                half3 lit = albedo * (sun.color * (_SunStrength * wrap) + _Ambient.rgb * _AmbientStrength);
                // sky fill on upward faces so shadowed slopes do not go black
                lit += albedo * half3(0.10, 0.12, 0.14) * saturate(n.y);

                float dist = distance(_WorldSpaceCameraPos, wp);
                half hz = saturate((dist - _HazeStart) / max(_HazeEnd - _HazeStart, 1.0));
                hz = pow(hz, 0.85) * _HazeMax;
                half3 col = lerp(lit, _HazeColor.rgb, hz);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A2 { float4 positionOS : POSITION; };
            struct V2 { float4 positionCS : SV_POSITION; };
            V2 vertDepth(A2 IN) { V2 o; o.positionCS = TransformObjectToHClip(IN.positionOS.xyz); return o; }
            half4 fragDepth(V2 IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
