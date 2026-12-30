Shader "ViceCity/ContactShadow"
{
    // v0.4.0 grounded contact shadow: a soft dark blob that multiplies the surface underneath the
    // car / the player's feet. Multiplicative blend (DstColor * SrcColor) so it darkens asphalt,
    // sand, curbs and shade consistently without a colour cast. URP-safe, no lighting, no shadows.
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 0.72
        _Softness ("Edge Softness", Range(0.4, 4)) = 1.5
        _Inner ("Solid Core", Range(0, 0.8)) = 0.18
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-120" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend Zero SrcColor
        ZWrite Off
        ZTest LEqual
        Cull Off
        Offset -1, -1

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Strength;
                half _Softness;
                half _Inner;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv * 2.0 - 1.0;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half r = length(i.uv);
                half fall = 1.0 - smoothstep(_Inner, 1.0, r);
                half a = pow(saturate(fall), _Softness) * _Strength;
                half k = 1.0 - a;                       // multiply target: 1 = no change, 0 = black
                return half4(k, k * 0.96, k * 0.92, 1.0); // slightly warm-dark, never pure dead black
            }
            ENDHLSL
        }
    }
    Fallback Off
}
