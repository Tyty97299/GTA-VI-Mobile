Shader "ViceCity/HeadlightCone"
{
    Properties
    {
        _MainTex ("Fade Map (UV: U around, V along beam)", 2D) = "white" {}
        _Color ("Beam Color", Color) = (1, 0.93, 0.82, 0.14)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+5" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            Name "Cone"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
            CBUFFER_END

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half fade = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                // Soft beam profile: fades in at the lamp and out along the length.
                half v = saturate(i.uv.y);
                fade *= smoothstep(0.0h, 0.08h, v) * pow(saturate(1.0h - v), 1.6h);
                half4 c = _Color;
                c.a *= fade;
                return c;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
