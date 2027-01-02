Shader "Songfeng/Vegetation"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Lambert vertex:Bend addshadow dithercrossfade

        float _RoadClock, _RoadWetness;
        float2 _RoadWind;
        float3 _RoadHero;

        struct Input
        {
            fixed4 color : COLOR;
        };

        void Bend(inout appdata_full vertex)
        {
            float3 world = mul(unity_ObjectToWorld, vertex.vertex).xyz;
            float longWave = sin(_RoadClock * 1.7 + dot(world.xz, float2(.44, .26)));
            float shortWave = sin(_RoadClock * 3.8 + dot(world.xz, float2(.70, -.48)));
            float2 acrossWind = float2(-_RoadWind.y, _RoadWind.x);
            float2 flex = _RoadWind * (.115 + .058 * longWave + .027 * shortWave)
                + acrossWind * (.018 * shortWave);
            float2 away = world.xz - _RoadHero.xz;
            float distanceToFoot = length(away);
            float contact = vertex.texcoord.x * (1 - smoothstep(.13, 1.1, distanceToFoot));
            flex += away / max(.10, distanceToFoot) * contact * .105;
            world.xz += flex * vertex.color.a;
            vertex.vertex = mul(unity_WorldToObject, float4(world, 1));
        }

        void surf(Input input, inout SurfaceOutput output)
        {
            output.Albedo = input.color.rgb * lerp(1.0, .78, saturate(_RoadWetness));
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack Off
}
