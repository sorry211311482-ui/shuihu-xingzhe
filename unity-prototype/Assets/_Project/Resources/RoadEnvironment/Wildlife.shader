Shader "Songfeng/Wildlife"
{
    SubShader
    {
        Tags { "Queue"="Transparent-42" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            float4 _RoadEcology;
            struct Seed { float2 uv : TEXCOORD0; float4 seed : TEXCOORD1; };
            struct Animal
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 kindAlphaWing : TEXCOORD1;
            };
            Animal vert(Seed v)
            {
                Animal o;
                float insect = step(2.5,v.seed.w);
                float side = 1 - 2 * fmod(v.seed.w,2);
                float pulse = _RoadClock * lerp(.38,1.13,insect);
                float orbit = pulse + v.seed.z * 6.28;
                float3 cluster = float3(side * lerp(12,6.8,insect),lerp(11.5,1.2,insect),16 + v.seed.w * 9.4);
                float3 p = cluster + float3(sin(pulse + v.seed.w) * lerp(9,1.4,insect),
                    sin(orbit * 1.7) * lerp(2.7,.57,insect), cos(pulse + v.seed.w) * lerp(7,1.6,insect));
                p += (v.seed.xyz - .5) * lerp(float3(9,3,5),float3(2,.8,1.7),insect);
                p.xz += _RoadWind * sin(orbit) * lerp(.39,.14,insect);
                p = mul(unity_ObjectToWorld,float4(p,1)).xyz;
                float2 uv = v.uv * 2 - 1;
                float width = lerp(.55,.042,insect) * (.75 + v.seed.x * .49);
                float flap = sin(_RoadClock * 12 + orbit) * .54;
                p += (UNITY_MATRIX_V[0].xyz * uv.x + UNITY_MATRIX_V[1].xyz * uv.y * .78) * width;
                float light = lerp(smoothstep(.10,.40,_RoadEcology.x),saturate(.9 - _RoadEcology.x + _RoadEcology.y),insect);
                o.kindAlphaWing = float3(insect,light * (1 - smoothstep(.38,.87,_RoadRain)) * (1 - .8 * _RoadCombat),flap);
                o.clip = UnityWorldToClipPos(p);
                o.uv = uv;
                return o;
            }
            float4 frag(Animal o) : SV_Target
            {
                float x = abs(o.uv.x);
                float span = (1 - x) * (.30 + x * .35);
                float wing = (1 - smoothstep(.03,.12,abs(o.uv.y - (sin(x * 2.5) * .20 + o.kindAlphaWing.z * x)))) *
                    smoothstep(.02,.19,span);
                float glow = 1 - smoothstep(.01,.98,length(o.uv));
                float insect = o.kindAlphaWing.x;
                return float4(lerp(float3(.12,.16,.20),float3(1,.79,.41),insect),
                    lerp(wing,glow * glow,insect) * o.kindAlphaWing.y);
            }
            ENDCG
        }
    }
}
