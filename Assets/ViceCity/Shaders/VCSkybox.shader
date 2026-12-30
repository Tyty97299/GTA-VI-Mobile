Shader "ViceCity/Skybox"
{
    // v0.4.0 skybox: blends two panoramic (equirectangular) 2K HDR skies (_TexA -> _TexB by _Blend)
    // across the 24 h cycle, with _Rotation, _Exposure, _Gamma (cloud contrast), _TexTint, _Overcast
    // desaturation, a horizon haze band tinted from the panorama's own horizon, and a crisp HDR sun
    // disc with a tight glow. When no panorama is assigned (_UseTex = 0) the original three-colour
    // gradient is used, so the material still works in an empty scene.
    Properties
    {
        [Header(Panorama)]
        _TexA ("Sky Panorama A (equirect, linear HDR)", 2D) = "black" {}
        _TexB ("Sky Panorama B (equirect, linear HDR)", 2D) = "black" {}
        _Blend ("A -> B Blend", Range(0, 1)) = 0
        _Rotation ("Rotation (degrees)", Range(0, 360)) = 0
        _UseTex ("Use Panorama (0/1)", Range(0, 1)) = 0
        _TexTint ("Panorama Tint", Color) = (1, 1, 1, 1)
        _Gamma ("Cloud Contrast Gamma (1 = neutral, >1 deeper)", Range(0.5, 2.5)) = 1
        _Overcast ("Overcast Desaturation", Range(0, 1)) = 0
        [Header(Gradient fallback and haze)]
        _TopColor ("Top Color", Color) = (0.30, 0.16, 0.07, 1)
        _MidColor ("Mid Color", Color) = (0.78, 0.40, 0.15, 1)
        _HorizonColor ("Horizon Color", Color) = (1.0, 0.62, 0.28, 1)
        _GroundColor ("Ground Color", Color) = (0.18, 0.12, 0.08, 1)
        _Haze ("Horizon Haze", Range(0, 1)) = 0.35
        [Header(Sun)]
        _SunColor ("Sun Color", Color) = (1.0, 0.87, 0.66, 1)
        _SunDir ("Sun Direction (to sun)", Vector) = (0.817, 0.182, 0.551, 0)
        _SunSize ("Sun Angular Radius", Range(0.01, 0.3)) = 0.042
        _SunDisc ("Sun Disc Boost", Range(0, 8)) = 2.4
        _SunGlow ("Sun Glow Strength", Range(0, 2)) = 1.0
        _Exposure ("Exposure", Range(0.05, 4)) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            TEXTURE2D(_TexA); SAMPLER(sampler_TexA);
            TEXTURE2D(_TexB); SAMPLER(sampler_TexB);

            half4 _TopColor, _MidColor, _HorizonColor, _GroundColor, _SunColor, _TexTint;
            float4 _SunDir;
            float _Blend, _Rotation, _Exposure, _Gamma;
            half _UseTex, _Overcast, _Haze, _SunSize, _SunDisc, _SunGlow;

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float2 DirToEquirect(float3 d)
            {
                // Rotate the view ray around Y by -_Rotation (degrees) so artists can line the
                // panorama's baked sun up with the directional light.
                float a = radians(_Rotation);
                float s = sin(a), c = cos(a);
                float3 r = float3(d.x * c - d.z * s, d.y, d.x * s + d.z * c);
                float u = atan2(r.x, -r.z) * 0.1591549431 + 0.5;
                float v = asin(clamp(r.y, -1.0, 1.0)) * 0.3183098862 + 0.5;
                return float2(frac(u), saturate(v));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;

                // ---- gradient fallback (also the floor / fog blend target below the horizon)
                half3 grad;
                if (y >= 0.0)
                {
                    half3 lo = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.26, y));
                    grad = lerp(lo, _TopColor.rgb, smoothstep(0.20, 0.85, y));
                }
                else
                {
                    grad = lerp(_HorizonColor.rgb * 0.65, _GroundColor.rgb, saturate(-y * 6.0));
                }

                // ---- two-panorama blend (no mip maps on the sky textures: LOD 0 only)
                float2 uv = DirToEquirect(d);
                half3 skyA = SAMPLE_TEXTURE2D_LOD(_TexA, sampler_TexA, uv, 0).rgb;
                half3 skyB = SAMPLE_TEXTURE2D_LOD(_TexB, sampler_TexB, uv, 0).rgb;
                half3 sky = lerp(skyA, skyB, smoothstep(0.0, 1.0, _Blend));
                sky = min(sky, (half3)24.0);   // clamp the baked sun texel so bloom stays a controlled glint
                // gamma on the panorama: >1 deepens the mid-tones (dusk / night keep their colour instead
                // of washing out), 1 is the natural HDR curve.
                sky = pow(max(sky, (half3)0.0001), (half)_Gamma) * _TexTint.rgb;

                // Sky only above the horizon; below it the ground colour hides the lower half of the HDR.
                half useTex = saturate(_UseTex) * smoothstep(-0.015, 0.03, y);
                half3 col = lerp(grad, sky, useTex);

                // ---- overcast: pull the panorama toward a flat grey, rain/cloudy weather
                half lum = dot(col, half3(0.2126h, 0.7152h, 0.0722h));
                half3 grey = lum * half3(0.92h, 0.95h, 1.0h) * 1.15;
                col = lerp(col, grey, _Overcast * 0.88);

                // ---- horizon haze band: tint from the panorama's own horizon (same azimuth) so the
                // sea meets the sky in the sky's colour; _HorizonColor drives it when overcast / no texture.
                float2 uvH = DirToEquirect(float3(d.x, 0.045, d.z));
                half3 hzA = SAMPLE_TEXTURE2D_LOD(_TexA, sampler_TexA, uvH, 0).rgb;
                half3 hzB = SAMPLE_TEXTURE2D_LOD(_TexB, sampler_TexB, uvH, 0).rgb;
                half3 hzP = lerp(hzA, hzB, smoothstep(0.0, 1.0, _Blend));
                hzP = pow(max(hzP, (half3)0.0001), (half)_Gamma) * _TexTint.rgb;
                hzP = hzP / (1.0h + 0.35h * max(hzP.r, max(hzP.g, hzP.b)));   // soft clip bright sunset horizons
                half3 hazeCol = lerp(_HorizonColor.rgb, hzP, saturate(_UseTex) * (1.0h - _Overcast * 0.8h));
                half band = exp(-abs(y) * 15.0) * smoothstep(-0.08, 0.015, y);
                col = lerp(col, hazeCol, saturate(band * _Haze));

                // hide the bottom half cleanly (ground plane / distant water colour)
                col = lerp(col, _GroundColor.rgb, smoothstep(0.0, 0.045, -y));

                // ---- crisp HDR sun disc + tight atmospheric glow (the wide glow stays within ~15 degrees)
                float3 sd = normalize(_SunDir.xyz);
                float c = dot(d, sd);
                float ang = acos(clamp(c, -1.0, 1.0));
                half disc = smoothstep(_SunSize, _SunSize * 0.72, ang);
                half glow = (pow(saturate(c), 240.0h) * 0.40 + pow(saturate(c), 28.0h) * 0.22 + pow(saturate(c), 6.0h) * 0.05) * _SunGlow;
                half sunMask = saturate(0.35 + y * 3.0 + 0.4) * (1.0 - _Overcast * 0.85) * smoothstep(-0.04, 0.02, y);
                col += _SunColor.rgb * (disc * _SunDisc + glow) * sunMask;

                return half4(col * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
