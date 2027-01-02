Shader "Songfeng/Wind"
{
    Properties
    {
        _Color ("Original forest tint", Color) = (.55,.66,.46,1)
        _MainTex ("Original forest texture", 2D) = "white" {}
        _IsGrass ("Use painted grass roots", Float) = 0
        _IsReed ("Use low reed root", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Lambert vertex:bend addshadow
        sampler2D _MainTex;
        float4 _Color;
        float _IsGrass, _IsReed, _RoadClock;
        float2 _RoadWind;
        float3 _RoadHero;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
        };

        void bend(inout appdata_full vertex)
        {
            float3 world = mul(unity_ObjectToWorld, vertex.vertex).xyz;
            float canopy = lerp(smoothstep(.6,5.9,world.y), smoothstep(.035,.57,world.y) * .71, _IsReed);
            float anchor = lerp(canopy, vertex.color.r, _IsGrass);
            float gust = .54 * sin(_RoadClock * 1.7 + dot(world.xz, float2(.44,.26))) +
                .22 * sin(_RoadClock * 3.8 + dot(world.xz, float2(.7,-.48)));
            float2 away = world.xz - _RoadHero.xz;
            float response = (1 - smoothstep(.13,1.1,length(away))) * _IsGrass;
            world.xz += anchor * (_RoadWind * (.16 + .15 * gust) +
                away / max(.10,length(away)) * response * .28);
            vertex.vertex = mul(unity_WorldToObject,float4(world,1));
        }

        void surf(Input i, inout SurfaceOutput o)
        {
            float3 turf = _Color.rgb * lerp(.46,1.08,i.color.r) * lerp(.76,1.12,i.color.g);
            o.Albedo = lerp(tex2D(_MainTex, i.uv_MainTex).rgb * _Color.rgb, turf, _IsGrass);
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
