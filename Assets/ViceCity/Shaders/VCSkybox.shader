Shader "ViceCity/Skybox"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.30, 0.16, 0.07, 1)
        _MidColor ("Mid Color", Color) = (0.78, 0.40, 0.15, 1)
        _HorizonColor ("Horizon Color", Color) = (1.0, 0.62, 0.28, 1)
        _GroundColor ("Ground Color", Color) = (0.18, 0.12, 0.08, 1)
        _SunColor ("Sun Color", Color) = (1.0, 0.87, 0.66, 1)
        _SunDir ("Sun Direction (to sun)", Vector) = (0.817, 0.182, 0.551, 0)
        _SunSize ("Sun Size", Range(0.01, 0.5)) = 0.042
        _Exposure ("Exposure", Range(0.1, 4)) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            half4 _TopColor, _MidColor, _HorizonColor, _GroundColor, _SunColor;
            float4 _SunDir;
            float _SunSize, _Exposure;
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                half3 col;
                if (y >= 0.0)
                {
                    float t = saturate(y);
                    half3 lo = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.26, t));
                    col = lerp(lo, _TopColor.rgb, smoothstep(0.20, 0.85, t));
                }
                else
                {
                    col = lerp(_HorizonColor.rgb * 0.65, _GroundColor.rgb, saturate(-y * 6.0));
                }
                float3 sd = normalize(_SunDir.xyz);
                float c = dot(d, sd);
                float ang = acos(clamp(c, -1.0, 1.0));
                float disc = smoothstep(_SunSize, _SunSize * 0.62, ang);
                float glow = pow(saturate(c), 18.0) * 0.55 + pow(saturate(c), 5.0) * 0.22 + pow(saturate(c), 1.6) * 0.10;
                col += _SunColor.rgb * (disc * 1.8 + glow) * saturate(0.35 + y * 3.0 + 0.4);
                return half4(col * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
}
