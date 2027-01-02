Shader "Hidden/Xingzhe/GuandaoAtmosphere"
{
    SubShader
    {
        Cull Off
        ZTest Always
        ZWrite Off
        Blend One OneMinusSrcAlpha

        CGINCLUDE
        #include "UnityCG.cginc"

        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float3 _GuandaoCamera, _GuandaoForward, _GuandaoRight, _GuandaoUp;
        float3 _GuandaoOrigin, _GuandaoRouteRight, _GuandaoRouteForward, _GuandaoSunDirection;
        float4 _GuandaoFrustum, _GuandaoAir, _GuandaoConditions, _GuandaoWind;
        float4 _GuandaoSunTint, _GuandaoFogTint, _GuandaoZenith, _GuandaoHorizon;
        float _GuandaoTime;

        struct Varyings
        {
            float4 position : SV_POSITION;
            float2 uv : TEXCOORD0;
            float2 clipUv : TEXCOORD1;
        };

        Varyings Vertex(uint id : SV_VertexID)
        {
            Varyings output;
            float2 uv = float2((id << 1) & 2, id & 2);
            output.position = float4(2 * uv - 1, 0, 1);
            output.clipUv = output.position.xy;
            output.uv = uv;
            #if UNITY_UV_STARTS_AT_TOP
                output.uv.y = 1 - output.uv.y;
            #endif
            return output;
        }

        float Hash(float2 p)
        {
            float3 q = frac(p.xyx * .1031);
            q += dot(q, q.yzx + 33.33);
            return frac((q.x + q.y) * q.z);
        }

        float Noise(float2 p)
        {
            float2 cell = floor(p);
            float2 f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                        lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
        }

        float3 Ray(Varyings input)
        {
            float2 plane = float2(input.clipUv.x, input.clipUv.y * _ProjectionParams.x) + _GuandaoFrustum.xy;
            return _GuandaoForward + _GuandaoRight * plane.x + _GuandaoUp * plane.y;
        }

        float2 OnRoad(float3 world)
        {
            float3 local = world - _GuandaoOrigin;
            return float2(dot(local, _GuandaoRouteRight), dot(local, _GuandaoRouteForward));
        }

        float3 Sky(float3 ray, float sunFacing)
        {
            float rain = _GuandaoConditions.x;
            float night = _GuandaoConditions.y;
            float height = pow(saturate(ray.y * 1.55 + .08), .53);
            float3 color = lerp(_GuandaoHorizon.rgb, _GuandaoZenith.rgb, height);
            // Broad scattering halo and a compact moon/sun disc.
            float halo = pow(saturate(sunFacing), 7) * (.19 - night * .12);
            halo += pow(saturate(sunFacing), 55) * (.19 - night * .07);
            float disc = smoothstep(.9987, .9993, sunFacing);
            color += (halo + disc * (.72 - night * .3)) * _GuandaoSunTint.rgb * (1 - rain * .94);
            return saturate(color);
        }

        float CloudDensity(float2 plane, float rain)
        {
            float2 flow = float2(.032, .016) + _GuandaoWind.xy * .061;
            float2 moving = plane * .053 - _GuandaoTime * flow;
            float detail = .70 * Noise(moving) + .30 * Noise(moving * 2.27 + 17.5);
            return smoothstep(lerp(.51, .29, rain), .78, detail);
        }

        float3 Clouds(float3 ray, float3 sky, float sunFacing, int samples)
        {
            float rain = _GuandaoConditions.x;
            float night = _GuandaoConditions.y;
            float end = max(80, 160 - rain * 40);
            float fade = smoothstep(.025, .16, ray.y);
            if (fade < .001) return sky;
            float3 ro = _GuandaoCamera - _GuandaoOrigin;
            float bottom = lerp(25, 17, rain);
            float entry = max(0, (bottom - ro.y) / ray.y);
            float exit = min(end, (bottom + 10 - ro.y) / ray.y);
            if (exit <= entry) return sky;
            float coverage = 0;
            if (samples > 1)
            {
                float stepSize = (exit - entry) / samples;
                [loop] for (int i = 0; i < samples; ++i)
                {
                    float3 position = ro + ray * (entry + (i + .5) * stepSize);
                    float stratum = saturate((position.y - bottom) * .1);
                    float cloud = CloudDensity(position.xz + stratum * float2(11, -4), rain);
                    coverage += cloud * (4 * stratum * (1 - stratum)) * stepSize;
                }
                coverage = 1 - exp(-coverage * lerp(.12, .21, rain));
            }
            else
            {
                coverage = CloudDensity((ro + ray * ((entry + exit) * .5)).xz, rain) * .65;
            }
            float rim = pow(saturate(sunFacing), 4) * (1 - rain);
            float3 cloudColor = lerp(float3(.77, .79, .84), float3(.21, .26, .36), night);
            cloudColor = lerp(cloudColor, _GuandaoHorizon.rgb * .68, rain * .6);
            cloudColor += rim * _GuandaoSunTint.rgb * (.27 - night * .14);
            return lerp(sky, cloudColor, coverage * fade);
        }

        float CanopyOpening(float3 position)
        {
            float height = position.y - _GuandaoOrigin.y;
            float2 entry = OnRoad(position + _GuandaoSunDirection
                * ((8.3 - height) / max(.15, _GuandaoSunDirection.y)));
            float2 slit = entry - float2(-1.7, 39.3);
            float strand = 1 - smoothstep(.06, .58, abs(slit.x + .19 * slit.y));
            strand *= 1 - smoothstep(.8, 5, abs(slit.y));
            float2 yard = entry - float2(-1.5, 57.8);
            strand += (1 - smoothstep(.05, .48, abs(yard.x - .18 * yard.y))) *
                      (1 - smoothstep(.8, 6, abs(yard.y))) * .86;
            return strand * (1 - smoothstep(6.5, 8.3, height));
        }

        // Premultiplied layering. Transparencies from the game are drawn after this pass.
        float4 Over(float4 under, float3 tint, float alpha)
        {
            return float4(lerp(under.rgb, tint, alpha), lerp(under.a, 1, alpha));
        }

        float4 MoistRoad(float3 position, float3 ray)
        {
            float wetness = _GuandaoConditions.w;
            float2 road = OnRoad(position);
            float ground = 1 - smoothstep(.035, .10, abs(position.y - _GuandaoOrigin.y));
            float edges = (1 - smoothstep(3.25, 5.7, abs(road.x))) *
                          smoothstep(17, 22, road.y) * (1 - smoothstep(70, 78, road.y));
            if (edges * ground < .001 || wetness < .01) return 0;

            float patch = smoothstep(.38, .66, Noise(road * float2(1.17, .42)));
            float grazing = pow(saturate(1 + ray.y), 3);
            float ripple = sin(road.y * 22 + road.x * 12 + _GuandaoTime * 11);
            float shimmer = (.78 + .22 * ripple) * grazing * patch;
            float reflection = (1 - smoothstep(.6, 3.4, abs(road.x + 3.8))) *
                               (1 - smoothstep(1.3, 9.4, abs(road.y - 35.5)));
            reflection += (1 - smoothstep(.5, 3.7, abs(road.x - 3.35))) *
                          (1 - smoothstep(1.1, 9.6, abs(road.y - 57.5)));
            float3 tint = lerp(_GuandaoHorizon.rgb * .61, float3(.88, .61, .33),
                               saturate(reflection) * _GuandaoConditions.z * shimmer);
            float opacity = (.08 + .42 * shimmer) * edges * ground * wetness;
            return float4(tint * opacity, opacity);
        }

        float4 LowMist(float3 ray, float distance, float sunFacing, bool sky)
        {
            float near = _GuandaoAir.x;
            float path = min(distance, 64) - near;
            if (path <= 0) return 0;
            float height = max(0, (_GuandaoCamera + ray * (near + min(path, 10) * .55)).y - _GuandaoOrigin.y);
            float extinction = exp(-height * .41) * lerp(.013, .041, _GuandaoConditions.x);
            float a = min(1 - exp(-path * extinction), _GuandaoAir.y) * (sky ? .49 : 1);
            float3 tint = _GuandaoFogTint.rgb * (1 + pow(saturate(sunFacing), 5) * .2);
            return float4(tint * a, a);
        }

        float4 HighMist(float3 ray, float distance, float sunFacing, bool sky, int samples)
        {
            float near = _GuandaoAir.x;
            float path = min(distance, 65) - near;
            if (path <= 0) return 0;
            float length = path / samples;
            float opacity = 0;
            float shine = 0;
            float rain = _GuandaoConditions.x;
            float phase = pow(saturate(sunFacing), 5);
            [loop] for (int i = 0; i < samples; ++i)
            {
                float3 samplePosition = _GuandaoCamera + ray * (near + (i + .5) * length);
                float height = samplePosition.y - _GuandaoOrigin.y;
                float2 local = OnRoad(samplePosition);
                float noise = Noise(local * float2(.37, .16) + float2(_GuandaoTime * .11, -height * .40));
                float layer = exp(-max(0, height) * .47) * (.34 + 1.28 * noise);
                float a = 1 - exp(-layer * length * lerp(.019, .07, rain));
                float beam = CanopyOpening(samplePosition) * _GuandaoAir.z * (.68 + phase * .76);
                shine += (1 - opacity) * beam * (.69 + .31 * noise) * length * .047;
                opacity += (1 - opacity) * a;
            }
            opacity = min(opacity, _GuandaoAir.y) * (sky ? .39 : 1);
            shine = min(shine, .26);
            float3 tint = _GuandaoFogTint.rgb * (1 + phase * .21);
            float3 lit = lerp(_GuandaoSunTint.rgb, float3(1, .82, .55), .41);
            return float4(tint * opacity + lit * shine, saturate(opacity + shine));
        }

        float Streak(float2 uv, float scale, float time, float seed)
        {
            float lean = .08 + _GuandaoWind.z * .26;
            float2 p = float2(uv.x - uv.y * lean, uv.y) * scale * float2(99, 20);
            p.y += time * 20;
            float2 cell = floor(p);
            float2 f = frac(p);
            float random = Hash(cell + seed);
            float strip = 1 - smoothstep(.028, .075, abs(f.x - (.15 + .7 * random)));
            float fall = smoothstep(.04, .30, f.y) * (1 - smoothstep(.35, .91, f.y));
            return strip * fall * step(.60, random);
        }

        float4 Atmosphere(Varyings input, int tier)
        {
            float3 view = Ray(input);
            float3 ray = normalize(view);
            float deviceDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, input.uv);
            bool sky = Linear01Depth(deviceDepth) > .999;
            float eye = sky ? 80 : LinearEyeDepth(deviceDepth);
            float distance = eye * length(view);
            float sunFacing = dot(_GuandaoSunDirection, ray);
            float4 layer = 0;

            if (sky)
            {
                float3 skyColor = Clouds(ray, Sky(ray, sunFacing), sunFacing, tier == 2 ? 6 : tier == 1 ? 4 : 1);
                layer = float4(skyColor, 1);
            }
            else if (_GuandaoWind.w < .5)
            {
                layer = MoistRoad(_GuandaoCamera + view * eye, ray);
            }

            float4 mist = tier > 0 ? HighMist(ray, distance, sunFacing, sky, tier == 2 ? 10 : 6) : LowMist(ray, distance, sunFacing, sky);
            layer = mist + layer * (1 - mist.a);

            float rain = _GuandaoConditions.x;
            if (rain > .01 && _GuandaoWind.w < .5)
            {
                float2 uv = input.uv;
                float time = _GuandaoTime;
                float drops = Streak(uv, 1, time, 71);
                if (tier == 2) drops += Streak(uv + .193, 1.51, time * 1.32, 23) * .72;
                float edge = smoothstep(.15, .42, abs(uv.x - .5));
                float gain = lerp(_GuandaoAir.w, 1, edge * .42);
                float alpha = drops * rain * gain * smoothstep(1.8, 8, distance) * .29;
                layer = Over(layer, float3(.65, .74, .86), saturate(alpha));
            }

            return layer;
        }

        float4 High(Varyings input) : SV_Target { return Atmosphere(input, 2); }
        float4 Low(Varyings input) : SV_Target { return Atmosphere(input, 0); }
        float4 Balanced(Varyings input) : SV_Target { return Atmosphere(input, 1); }
        ENDCG

        Pass
        {
            Name "High"
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment High
            ENDCG
        }

        Pass
        {
            Name "Low"
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Low
            ENDCG
        }

        Pass
        {
            Name "Balanced"
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Balanced
            ENDCG
        }
    }
    FallBack Off
}
