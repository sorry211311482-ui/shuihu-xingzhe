Shader "Songfeng/GroundMarks"
{
    SubShader
    {
        Tags { "Queue"="Transparent-55" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off Offset -1,-1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _RoadClock;
            struct Stamp { float4 position : POSITION; float2 uv : TEXCOORD0; float2 timeWet : TEXCOORD1; };
            struct Mark { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float2 timeWet : TEXCOORD1; };
            Mark vert(Stamp vertex)
            {
                Mark o;
                o.clip = UnityObjectToClipPos(vertex.position);
                o.uv = vertex.uv;
                o.timeWet = vertex.timeWet;
                return o;
            }

            float4 frag(Mark input) : SV_Target
            {
                float time = max(0, _RoadClock - input.timeWet.x);
                float wet = input.timeWet.y;
                float2 p = input.uv - .5;
                float sole = 1 - smoothstep(.82,1,length((p - float2(0,.10)) * float2(6.9,5.2)));
                float heel = 1 - smoothstep(.79,1,length((p + float2(0,.14)) * float2(8.7,9.0)));
                float mark = saturate(sole + heel) * (1 - smoothstep(1.2,lerp(5.2,3.8,wet),time));
                float alpha = saturate(mark * lerp(.27,.54,wet));
                float3 color = lerp(float3(.33,.24,.16),float3(.18,.16,.14),wet);
                return float4(color, alpha);
            }
            ENDCG
        }
    }
}
