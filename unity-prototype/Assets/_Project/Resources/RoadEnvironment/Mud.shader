Shader "Songfeng/Mud"
{
    Properties
    {
        _Color ("Original road tint", Color) = (1,1,1,1)
        _MainTex ("Existing highway ruts", 2D) = "white" {}
        _BumpMap ("Existing ground normal", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 260
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows
        sampler2D _MainTex, _BumpMap;
        float4 _Color;
        float _RoadWetness, _RoadQuality, _RoadClock, _RoadRain;
        float3 _RoadHero, _RoadOrigin;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float3 viewDir;
            float3 worldPos;
        };

        float RutHeight(float2 uv)
        {
            float3 detail = tex2D(_MainTex, uv).rgb;
            return dot(detail, float3(.35,.49,.16));
        }

        void surf(Input input, inout SurfaceOutputStandard output)
        {
            float2 uv = input.uv_MainTex;
            float height = RutHeight(uv);
            float3 view = normalize(input.viewDir);
            float close = 1 - smoothstep(10, 32, distance(_RoadHero.xz, input.worldPos.xz));
            float displacement = lerp(.022,.011,_RoadWetness) * close;
            float2 ray = view.xy / (max(.22, view.z) + .33) * displacement;
            if (_RoadQuality > .5 && close > .01)
            {
                float2 offset = ray * (height - .45);
                float revise = RutHeight(uv + offset);
                uv += ray * ((height + revise) * .5 - .45);
                height = revise;
            }
            else uv += ray * (height - .45);

            float3 albedo = tex2D(_MainTex, uv).rgb * _Color.rgb;
            float2 world = input.worldPos.xz - _RoadOrigin.xz;
            float rut = 1 - smoothstep(.15, .55, abs(abs(world.x) - 1.34));
            float patch = sin(world.x * 1.82 + sin(world.y * .57)) * cos(world.y * .92 - world.x * .4);
            float pooled = smoothstep(.34,.72,.22 + (patch * .5 + .5) * .41 + rut * .31);
            float wet = saturate(_RoadWetness * (.46 + pooled * .61 + (.5 - height) * .18));

            float2 tile = world * 2.75;
            float2 cell = floor(tile);
            float seed = frac(sin(dot(cell, float2(17.13,91.07))) * 9317.41);
            float age = frac(_RoadClock * (1.13 + seed * .29) + seed);
            float radial = length(frac(tile) - .5);
            float ripple = (1 - smoothstep(.019,.047,abs(radial - age * .39)))
                * (1 - age) * wet * _RoadRain * close;
            output.Normal = UnpackNormal(tex2D(_BumpMap, input.uv_BumpMap + (uv - input.uv_MainTex) * 2.3));
            output.Normal.xy *= 1 - wet * .73;
            output.Normal.xy += (frac(tile) - .5) * ripple * .58;
            output.Albedo = albedo * lerp(.87, .51, wet);
            output.Smoothness = lerp(.11, .83, wet);
            output.Metallic = 0;
            output.Occlusion = lerp(.95, .77, wet);
            output.Emission = float3(.15,.24,.34) * pow(1 - saturate(view.z), 3) * wet * (.25 + ripple * .24);
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
