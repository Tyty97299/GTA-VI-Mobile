Shader "ViceCity/Foam"
{
    Properties
    {
        _MainTex ("Foam", 2D) = "white" {}
        _Tint ("Tint", Color) = (1.0, 0.97, 0.93, 1)
        _Opacity ("Opacity", Range(0, 2)) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                float _Opacity;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv + float2(0.03, -0.05) * _Time.y;
                half4 foam = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p);
                float env = pow(saturate(sin(i.uv.y * 3.14159265)), 1.2);
                float phase = _Time.y * 1.7 + i.uv.x * 5.0 - i.uv.y * 9.0;
                float pulse = 0.70 + 0.28 * sin(phase);
                float op = saturate(foam.a * env * pulse * 0.92 * _Opacity);
                return half4(foam.rgb * _Tint.rgb, op);
            }
            ENDHLSL
        }
    }
}
