Shader "ViceCity/Water"
{
    Properties
    {
        _NormalA ("Normal A", 2D) = "bump" {}
        _NormalB ("Normal B", 2D) = "bump" {}
        _ScrollA ("Scroll A", Vector) = (0.06, 0.02, 0, 0)
        _ScrollB ("Scroll B", Vector) = (-0.04, 0.05, 0, 0)
        _NormalScale ("Normal Scale", Range(0, 2)) = 1.0
        _ShallowColor ("Shallow Color", Color) = (0.024, 0.305, 0.305, 1)
        _DeepColor ("Deep Color", Color) = (0.002, 0.035, 0.093, 1)
        _SkyTint ("Sky Tint", Color) = (1.0, 0.51, 0.22, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.88
        _Specular ("Specular", Range(0, 1)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _ScrollA;
                float4 _ScrollB;
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _SkyTint;
                float _NormalScale;
                float _Smoothness;
                float _Specular;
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
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float2 uv1 : TEXCOORD4;
                float fogFactor : TEXCOORD5;
            };
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float3 tWS = TransformObjectToWorldDir(v.tangentOS.xyz);
                o.tangentWS = float4(tWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = v.uv;
                o.uv1 = v.uv1;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 ua = i.uv + _Time.y * _ScrollA.xy;
                float2 ub = i.uv * 1.7 + _Time.y * _ScrollB.xy;
                half3 nA = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalA, sampler_NormalA, ua), _NormalScale);
                half3 nB = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalB, sampler_NormalB, ub), _NormalScale);
                half3 nTS = normalize(half3(nA.xy + nB.xy, nA.z * nB.z));
                float3 nWS = normalize(i.normalWS);
                float3 tWS = normalize(i.tangentWS.xyz);
                float3 bWS = cross(nWS, tWS) * i.tangentWS.w;
                nWS = normalize(nTS.x * tWS + nTS.y * bWS + nTS.z * nWS);
                float depth = saturate(i.uv1.y);
                half3 base = lerp(_ShallowColor.rgb, _DeepColor.rgb, pow(depth, 0.7));
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half fres = pow(1.0 - saturate(dot(nWS, viewDir)), 4.0);
                base = lerp(base, _SkyTint.rgb, saturate(fres * 0.55));
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = viewDir;
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1.0), i.fogFactor);
                inputData.bakedGI = SampleSH(nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = base;
                s.metallic = 0.0;
                s.specular = _Specular;
                s.smoothness = _Smoothness;
                s.occlusion = 1.0;
                s.normalTS = half3(0, 0, 1);
                half4 col = UniversalFragmentPBR(inputData, s);
                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                return half4(col.rgb, 1.0);
            }
            ENDHLSL
        }
    }
}
