Shader "ViceCity/Water"
{
    Properties
    {
        _NormalA ("Normal A", 2D) = "bump" {}
        _NormalB ("Normal B", 2D) = "bump" {}
        _ScrollA ("Scroll A", Vector) = (0.022, 0.008, 0, 0)
        _ScrollB ("Scroll B", Vector) = (-0.014, 0.017, 0, 0)
        _NormalScale ("Normal Scale", Range(0, 2)) = 0.55
        _ShallowColor ("Shallow Color", Color) = (0.024, 0.305, 0.305, 1)
        _DeepColor ("Deep Color", Color) = (0.002, 0.035, 0.093, 1)
        _SkyTint ("Sky Reflection Tint", Color) = (1.0, 1.0, 1.0, 1)
        _DepthDensity ("Depth Absorption", Range(0.02, 2)) = 0.28
        _ShoreFade ("Shore Fade Distance", Range(0.1, 8)) = 1.2
        _FoamDistance ("Foam Distance", Range(0.05, 6)) = 1.1
        _FoamColor ("Foam Color", Color) = (0.82, 0.86, 0.86, 1)
        _FresnelPower ("Fresnel Power", Range(1, 8)) = 4.2
        _FresnelStrength ("Fresnel Strength", Range(0, 1)) = 0.92
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _Specular ("Specular", Range(0, 1)) = 1.0
        _HazeColor ("Horizon Haze Color", Color) = (0.62, 0.72, 0.85, 1)
        _HazeDistance ("Horizon Haze Density", Range(0, 0.004)) = 0.0007
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _ScrollA;
                float4 _ScrollB;
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SkyTint;
                half4 _FoamColor;
                half _NormalScale;
                half _DepthDensity;
                half _ShoreFade;
                half _FoamDistance;
                half _FresnelPower;
                half _FresnelStrength;
                half _Smoothness;
                half _Specular;
                half4 _HazeColor;
                half _HazeDistance;
            CBUFFER_END

            TEXTURE2D(_NormalA); SAMPLER(sampler_NormalA);
            TEXTURE2D(_NormalB); SAMPLER(sampler_NormalB);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float4 screenPos : TEXCOORD4;
                half fogFactor : TEXCOORD5;
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                half3 tWS = TransformObjectToWorldDir(v.tangentOS.xyz);
                o.tangentWS = half4(tWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = v.uv;
                o.screenPos = ComputeScreenPos(pos.positionCS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // ---- dual-scrolling normal ripples (2 samples, half precision)
                float2 ua = i.uv + _Time.y * _ScrollA.xy;
                float2 ub = i.uv * 1.7 + _Time.y * _ScrollB.xy;
                half3 nA = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalA, sampler_NormalA, ua), _NormalScale);
                half3 nB = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalB, sampler_NormalB, ub), _NormalScale);
                half3 nTS = normalize(half3(nA.xy + nB.xy, nA.z * nB.z));

                half3 nWS = normalize(i.normalWS);
                half3 tWS = normalize(i.tangentWS.xyz);
                half3 bWS = cross(nWS, tWS) * i.tangentWS.w;
                nWS = normalize(nTS.x * tWS + nTS.y * bWS + nTS.z * nWS);

                // ---- scene depth behind the water surface (needs URP Depth Texture)
                float2 screenUV = i.screenPos.xy / max(i.screenPos.w, 1e-4);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfaceEye = i.screenPos.w;
                half waterDepth = max(sceneEye - surfaceEye, 0.0h);
                half depth01 = saturate(waterDepth * 0.15h);

                // ---- depth based absorption: shallow teal near shore, deep navy offshore
                half absorb = 1.0h - exp(-waterDepth * _DepthDensity);
                half3 body = lerp(_ShallowColor.rgb, _DeepColor.rgb, absorb);

                // ---- crisp Fresnel sky / skyline reflection from the reflection probe or skybox
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half NdotV = saturate(dot(nWS, viewDir));
                half fresnel = pow(1.0h - NdotV, _FresnelPower) * _FresnelStrength;
                half3 reflectVec = reflect(-viewDir, nWS);
                half roughness = 1.0h - _Smoothness;
                half3 skyRefl = GlossyEnvironmentReflection(reflectVec, roughness, 1.0h, true);
                half3 refl = skyRefl * _SkyTint.rgb;

                // ---- soft shoreline foam band
                half foam = saturate(1.0h - waterDepth / _FoamDistance);
                foam = foam * foam * 0.55h;
                half3 surface = lerp(body, refl, saturate(fresnel));
                surface = lerp(surface, _FoamColor.rgb, foam);

                // ---- direct sunlight / moon specular through the URP PBR path
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = viewDir;
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
                inputData.bakedGI = half3(0, 0, 0);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = half3(0.02h, 0.03h, 0.04h);
                s.metallic = 0.0h;
                s.specular = _Specular;
                s.smoothness = _Smoothness;
                s.occlusion = 1.0h;
                s.normalTS = half3(0, 0, 1);
                half4 pbr = UniversalFragmentPBR(inputData, s);

                half3 col = surface + pbr.rgb;
                half alpha = saturate(waterDepth / _ShoreFade) * saturate(0.35h + fresnel + foam + depth01);
                // v0.4.0: far water fades into the sky's own horizon haze so sea and sky meet without a seam.
                half hazeF = 1.0h - exp(-surfaceEye * _HazeDistance);
                col = lerp(col, _HazeColor.rgb, saturate(hazeF));
                col = MixFog(col, inputData.fogCoord);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Unlit"
}
