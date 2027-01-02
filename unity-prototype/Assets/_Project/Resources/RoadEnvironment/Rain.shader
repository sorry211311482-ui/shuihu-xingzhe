Shader "Songfeng/Rain"
{
    SubShader
    {
        Tags { "Queue"="Transparent-35" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _RoadRain, _RoadClock, _RoadCombat;
            float2 _RoadWind;
            float3 _RoadHero;
            struct Seed { float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct Drop { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float alpha : TEXCOORD1; };

            Drop vert(Seed v)
            {
                Drop o;
                float age = frac(v.seed.y + _RoadClock * (.92 + .52 * v.seed.w));
                float gust = 1 + .25 * sin(_RoadClock * 1.9 + v.seed.x * 21);
                float2 travel = _RoadWind * 2.25 * age * gust;
                float2 anchor = mul(unity_ObjectToWorld,float4(0,0,0,1)).xz;
                float2 plane = frac((anchor - _RoadHero.xz + travel) / 29 + v.seed.xz + .5) * 29 - 14.5;
                float3 p = float3(_RoadHero.x + plane.x, 9.4 * (1 - age), _RoadHero.z + plane.y);
                float2 delta = p.xz - _RoadHero.xz;
                float distanceToHero = length(delta);
                float distanceToCamera = distance(p, _WorldSpaceCameraPos);
                float sheltered = smoothstep(1.65,lerp(2.6,5.3,_RoadCombat),distanceToHero);
                float fall = (v.uv.y - .5) * (.43 + v.seed.w * .36);
                float3 right = UNITY_MATRIX_V[0].xyz;
                p += right * (v.uv.x - .5) * (.025 + v.seed.w * .022);
                p += float3(-_RoadWind.x * .24, 1, -_RoadWind.y * .24) * fall;
                o.clip = UnityWorldToClipPos(p);
                o.uv = v.uv;
                o.alpha = _RoadRain * sheltered * smoothstep(1.8,4.6,distanceToCamera)
                    * (1 - smoothstep(11,19,distanceToCamera)) * smoothstep(.02,.09,age)
                    * (1 - smoothstep(.91,.99,age)) * lerp(.36,.24,_RoadCombat);
                return o;
            }

            float4 frag(Drop i) : SV_Target
            {
                float width = saturate(1 - abs(i.uv.x * 2 - 1));
                float length = smoothstep(0,.40,i.uv.y) * (1 - smoothstep(.76,1,i.uv.y));
                return float4(.69,.80,.91,width * length * i.alpha);
            }
            ENDCG
        }
    }
}
