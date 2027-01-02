Shader "Songfeng/Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (.65,.78,.83,1)
        _Zenith ("Zenith", Color) = (.24,.50,.67,1)
        _SunTint ("Sun", Color) = (1,.85,.6,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "RoadNoise.cginc"
            float4 _Horizon, _Zenith, _SunTint, _SkyWeather;
            float3 _SunDir;
            float2 _RoadWind;
            float _RoadClock;

            struct SkyVertex
            {
                float4 clip : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            SkyVertex vert(appdata_base vertex)
            {
                SkyVertex output;
                output.clip = UnityObjectToClipPos(vertex.vertex);
                output.direction = vertex.vertex.xyz;
                return output;
            }

            float4 frag(SkyVertex input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float height = max(0, ray.y);
                float mu = dot(ray, _SunDir);
                float day = _SkyWeather.x;
                float amber = _SkyWeather.y;
                float rain = _SkyWeather.z;

                // Analytic air mass and Rayleigh/Mie phase curves, shaped by the day/night palette.
                float airMass = 1 / (height + .17);
                float optical = 1 - exp(-.20 * airMass);
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, saturate(pow(height, .49)));
                float rayleigh = .75 * (1 + mu * mu);
                float mie = roadForwardScatter(max(0, mu), .71);
                sky += optical * (.056 * rayleigh * float3(.40,.69,1) +
                    .027 * mie * _SunTint.rgb) * (day + amber * .72) * (1 - rain * .85);
                float solarDisc = smoothstep(.99948, .99987, mu) * smoothstep(-.021,.038,_SunDir.y);
                sky += _SunTint.rgb * (solarDisc * 2.4 + pow(saturate(mu), 90) * .21)
                    * (1 - rain * .96) * max(day, amber);

                if (ray.y > .012)
                {
                    float near = 27 / max(.065, ray.y);
                    float far = min(300, 56 / max(.065, ray.y));
                    if (far > near)
                    {
                        int count = _SkyWeather.w < .5 ? 3 : (_SkyWeather.w < 1.5 ? 5 : 8);
                        float stepLength = (far - near) / count;
                        float opacity = 0;
                        float3 clouds = 0;
                        float3 cloudColor = lerp(float3(.27,.34,.45), float3(.87,.90,.88), day);
                        cloudColor = lerp(cloudColor, float3(.62,.43,.37), amber * .67);
                        cloudColor *= 1 - rain * .32;
                        [loop] for (int sample = 0; sample < count; sample++)
                        {
                            float3 p = ray * (near + (sample + .5) * stepLength);
                            float band = sin(saturate((p.y - 26) / 31) * 3.14159);
                            float3 q = p * float3(.034,.060,.034);
                            q.xz += _RoadWind * _RoadClock * .011 + float2(4.1,7.3);
                            float density = .72 * roadNoise(q) + .28 * roadNoise(q * 2.13 + 9.4);
                            density = smoothstep(lerp(.50,.31,rain), lerp(.74,.57,rain), density) * band;
                            float a = 1 - exp(-density * stepLength * .088);
                            float lighting = .77 + .23 * band + max(0, mu) * amber * .26;
                            clouds += (1 - opacity) * a * cloudColor * lighting;
                            opacity += (1 - opacity) * a;
                            if (opacity > .985) break;
                        }
                        float fade = smoothstep(.035,.16,ray.y) * (1 - .32 * optical);
                        sky = lerp(sky, sky * (1 - opacity) + clouds, fade);
                    }
                }
                return float4(sky, 1);
            }
            ENDCG
        }
    }
}
