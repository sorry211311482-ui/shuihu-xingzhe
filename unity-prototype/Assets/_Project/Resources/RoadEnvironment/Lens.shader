Shader "Songfeng/Lens"
{
    Properties
    {
        _MainTex ("Opaque image", 2D) = "black" {}
        _SongfengGlow ("Highlight blur", 2D) = "black" {}
        _RoadQuality ("Quality", Float) = 1
    }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _SongfengGlow;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _MainTex_TexelSize, _SongfengGlow_TexelSize;
        float4 _SolarTint, _SolarUV;
        float _RoadQuality, _Calm;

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
