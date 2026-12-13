Shader "SolarFlight/SolarHorizonSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.24, 0.33, 0.47, 1)
        _MidSkyColor ("Mid Sky Color", Color) = (0.48, 0.45, 0.56, 1)
        _HorizonColor ("Horizon Color", Color) = (0.93, 0.72, 0.49, 1)
        _GroundColor ("Below Horizon Color", Color) = (0.38, 0.31, 0.27, 1)
        _SunColor ("Sun Core Color", Color) = (1.0, 0.98, 0.88, 1)
        _SunGlowColor ("Sun Halo Color", Color) = (1.0, 0.74, 0.36, 1)
        _SunSize ("Sun Disc Radius", Range(0.01, 0.25)) = 0.075
        _SunGlowPower ("Sun Glow Tightness", Range(2, 64)) = 14.0
        _DuskFactor ("Dusk Factor", Range(0, 1)) = 0.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDirWS  : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _MidSkyColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                half4 _SunGlowColor;
                half _SunSize;
                half _SunGlowPower;
                half _DuskFactor;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.viewDirWS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 dir = normalize(IN.viewDirWS);
                float h = dir.y;

                // Darken & shift palette toward deep twilight as _DuskFactor rises
                half3 zenith  = lerp(_ZenithColor.rgb,  half3(0.08, 0.11, 0.20), _DuskFactor);
                half3 midSky  = lerp(_MidSkyColor.rgb,  half3(0.22, 0.16, 0.30), _DuskFactor);
                half3 horizon = lerp(_HorizonColor.rgb, half3(0.55, 0.32, 0.22), _DuskFactor);
                half3 ground  = lerp(_GroundColor.rgb,  half3(0.14, 0.11, 0.12), _DuskFactor);

                half3 sky;
                if (h >= 0.0)
                {
                    float tLow  = saturate(h * 4.5);
                    float tHigh = saturate((h - 0.12) * 1.6);
                    sky = lerp(horizon, midSky, pow(tLow, 0.65));
                    sky = lerp(sky, zenith, pow(tHigh, 0.85));
                }
                else
                {
                    sky = lerp(horizon, ground, saturate(-h * 8.0));
                }

                // Sun direction points FROM scene TO sun (+_MainLightPosition.xyz)
                float3 sunDir = normalize(_MainLightPosition.xyz);
                float sunDot = saturate(dot(dir, sunDir));
                float sunAngle = acos(clamp(dot(dir, sunDir), -1.0, 1.0));

                // Soft wide atmospheric horizon bloom + crisp bright sun disc
                float corona = pow(sunDot, _SunGlowPower) * lerp(1.15, 0.65, _DuskFactor);
                float wideHaze = pow(sunDot, 3.0) * 0.28 * (1.0 - saturate(abs(h) * 2.5));
                float disc = 1.0 - smoothstep(_SunSize * 0.82, _SunSize, sunAngle);

                // Subtle horizontal atmospheric streaks near the horizon
                float streakBand = exp(-abs(h - 0.04) * 16.0);
                float streakWave = 0.5 + 0.5 * sin(dir.y * 140.0 + dir.x * 8.0);
                sky += horizon * streakBand * streakWave * 0.07;

                sky += _SunGlowColor.rgb * (corona * 0.85 + wideHaze);
                sky = lerp(sky, _SunColor.rgb * 1.4, disc);

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
