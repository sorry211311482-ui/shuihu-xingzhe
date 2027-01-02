Shader "Songfeng/Atmosphere"
{
    Properties { _MainTex ("Opaque image", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "RoadNoise.cginc"

        sampler2D _MainTex, _SongfengVolume, _SongfengGlow;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _MainTex_TexelSize, _SongfengGlow_TexelSize;
        float4 _AirColor, _SolarTint, _AirMix, _SolarUV;
        float3 _RayForward, _RayRight, _RayUp, _SolarDirection, _RoadLampA, _RoadLampB;
        float2 _RoadWind;
        float _RoadQuality, _RoadClock, _Calm;

        float2 DepthUV(float2 uv)
        {
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
            #endif
            return uv;
        }

        float RawDepth(float2 uv)
        {
            return SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, DepthUV(uv));
        }

        float Lamp(float3 world, float3 lamp)
        {
            float3 offset = world - lamp;
            return exp(-dot(offset,offset) * .084) * _AirMix.z;
        }

        float4 volume(v2f_img i) : SV_Target
        {
            float rain = _AirMix.x;
            float fighting = _AirMix.w;
            float2 ndc = DepthUV(i.uv) * 2 - 1;
            float3 ray = normalize(_RayForward + ndc.x * _RayRight + ndc.y * _RayUp);
            float end = min(104, LinearEyeDepth(RawDepth(i.uv)) / max(.4,dot(ray,_RayForward)));
            float start = lerp(5.8,11.4,fighting);
            if (end <= start) return 0;

            int count = _RoadQuality < .5 ? 3 : (_RoadQuality < 1.5 ? 5 : 8);
            float stepLength = (end - start) / count;
            float sunCosine = dot(ray,_SolarDirection);
            float phase = min(5.5, roadForwardScatter(sunCosine,.72));
            float directional = phase * _AirMix.y * (1 - rain * .79) * lerp(.32,.075,fighting);
            float3 warm = float3(1,.56,.24);
            float3 screen = 0;
            float alpha = 0;
            [loop] for (int n = 0; n < count; n++)
            {
                float t = start + (n + .5) * stepLength;
                float3 p = _WorldSpaceCameraPos + ray * t;
                float height = exp(-max(0,p.y) * lerp(.24,.40,rain));
                float3 q = p * float3(.15,.36,.088);
                q.xz -= _RoadWind * _RoadClock * .026;
                float cloud = roadNoise(q) * .76 + .24;
                float density = height * cloud * lerp(.012,.051,rain);
                density *= lerp(1,.45,fighting) * smoothstep(start,start + 9,t);
                float a = 1 - exp(-density * stepLength);

                // Broken illumination along the sun direction and warm scattering by the post lamps.
                float shaft = smoothstep(.24,.75,roadNoise(p * .17 + _SolarDirection * t * .085));
                float3 source = _AirColor.rgb * .91 + _SolarTint.rgb * directional * shaft;
                source += warm * (Lamp(p,_RoadLampA) + Lamp(p,_RoadLampB)) * .34;
                screen += source * (1 - alpha) * a;
                alpha += (1 - alpha) * a;
            }
            return float4(screen,alpha);
        }

        float4 compose(v2f_img i) : SV_Target
        {
            float4 color = tex2D(_MainTex,i.uv);
            float4 fog = tex2D(_SongfengVolume,i.uv);
            float depth = LinearEyeDepth(RawDepth(i.uv));
            float gate = smoothstep(lerp(4.7,9.4,_AirMix.w),lerp(9.4,15,_AirMix.w),depth);
            return float4(color.rgb * (1 - fog.a * gate) + fog.rgb * gate,color.a);
        }

        float3 Bright(float3 color)
        {
            float value = max(max(color.r,color.g),color.b);
            return color * smoothstep(.82,1.35,value);
        }

        float4 glow(v2f_img i) : SV_Target
        {
            float2 span = abs(_MainTex_TexelSize.xy) * 2.75;
            float3 light = Bright(tex2D(_MainTex,i.uv).rgb) * .36;
            light += Bright(tex2D(_MainTex,i.uv + float2(span.x,span.y)).rgb) * .16;
            light += Bright(tex2D(_MainTex,i.uv - float2(span.x,span.y)).rgb) * .16;
            light += Bright(tex2D(_MainTex,i.uv + float2(span.x,-span.y)).rgb) * .16;
            light += Bright(tex2D(_MainTex,i.uv - float2(span.x,-span.y)).rgb) * .16;
            return float4(light,1);
        }

        float3 BlurDistance(float2 uv, float depth, float3 pixel)
        {
            float strength = _Calm * smoothstep(19,52,depth);
            if (strength < .01 || _RoadQuality < .5 || depth > _ProjectionParams.z * .96) return pixel;
            float2 radius = abs(_MainTex_TexelSize.xy) * (2 + 6 * strength);
            float2 offsets[4] = { float2(-1,.38),float2(.38,1),float2(1,-.38),float2(-.38,-1) };
            float count = 1;
            float3 total = pixel;
            [unroll] for (int s = 0; s < 4; s++)
            {
                float2 tap = uv + offsets[s] * radius;
                float other = LinearEyeDepth(RawDepth(tap));
                float weight = smoothstep(depth * .68,depth * .96,other);
                total += tex2D(_MainTex,tap).rgb * weight;
                count += weight;
            }
            return lerp(pixel,total / count,strength * .86);
        }

        float3 Flare(float2 uv)
        {
            float2 sun = _SolarUV.xy;
            float2 dims = float2(_SolarUV.w,1);
            if (_SolarUV.z < .01 || _RoadQuality < .5 || any(sun < -.01) || any(sun > 1.01))
                return 0;
            float2 toCenter = .5 - sun;
            float outer = distance(uv * dims,sun * dims);
            float first = length((uv - sun - toCenter * 1.36) * dims);
            float second = length((uv - sun - toCenter * 1.86) * dims);
            float veil = (1 - smoothstep(.06,.20,outer)) * .114 +
                (1 - smoothstep(.014,.055,first)) * .078 + (1 - smoothstep(.012,.032,second)) * .057;
            if (veil < .002) return 0;
            float visible = smoothstep(.965,.998,Linear01Depth(RawDepth(sun)));
            return _SolarTint.rgb * veil * visible * _SolarUV.z;
        }

        float4 finish(v2f_img i) : SV_Target
        {
            float4 color = tex2D(_MainTex,i.uv);
            float3 scene = BlurDistance(i.uv,LinearEyeDepth(RawDepth(i.uv)),color.rgb);
            float2 blur = abs(_SongfengGlow_TexelSize.xy) * 1.65;
            float3 bloom = tex2D(_SongfengGlow,i.uv).rgb * .36;
            bloom += (tex2D(_SongfengGlow,i.uv + float2(blur.x,0)).rgb +
                tex2D(_SongfengGlow,i.uv - float2(blur.x,0)).rgb +
                tex2D(_SongfengGlow,i.uv + float2(0,blur.y)).rgb +
                tex2D(_SongfengGlow,i.uv - float2(0,blur.y)).rgb) * .16;
            scene += min(bloom,.75) * lerp(.080,.28,_Calm) + Flare(i.uv);
            return float4(scene,color.a);
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment volume
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment compose
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment glow
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment finish
            ENDCG
        }
    }
}
