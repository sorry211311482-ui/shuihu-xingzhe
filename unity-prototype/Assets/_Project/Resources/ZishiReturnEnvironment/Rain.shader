Shader "Xingzhe/Zishi Return/Rain"
{
    SubShader
    {
        Tags { "Queue" = "Transparent-25" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Clock;
            float4 _WindRain;

            struct Seed
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                float4 drop : TEXCOORD1;
            };

            struct Drop
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float alpha : TEXCOORD1;
            };

            Drop vert(Seed input)
            {
                float eave = input.drop.w;
                float age = frac(input.drop.x + _Clock * input.drop.y);
                float fall = lerp(age, age * age, eave);
                float width = lerp(.025, .022, eave);
                float length = lerp(.35 + .43 * frac(input.drop.x * 13.7), .075 + .31 * age, eave);
                float streak = (input.uv.y - .5) * length;
                float2 wind = _WindRain.xy * lerp(.21, .018, eave);
                float3 position = mul(unity_ObjectToWorld, input.position).xyz;
                float top = position.y;
                position.xz += wind * (fall * 1.22 - streak * .53);
                position.y = clamp(top - fall * input.drop.z + streak, top - input.drop.z + .018, top);
                position += UNITY_MATRIX_V[0].xyz * (input.uv.x - .5) * width;

                float distanceToView = distance(position, _WorldSpaceCameraPos);
                float fade = smoothstep(1.1, 3.3, distanceToView) * (1 - smoothstep(13, 29, distanceToView));
                Drop output;
                output.clip = UnityWorldToClipPos(position);
                output.uv = input.uv;
                output.alpha = _WindRain.z * fade * smoothstep(.012, .085, age) *
                    (1 - smoothstep(.91, 1, age)) * lerp(.29, .72, eave);
                return output;
            }

            float4 frag(Drop input) : SV_Target
            {
                float width = saturate(1 - abs(2 * input.uv.x - 1));
                float shape = width * smoothstep(0, .25, input.uv.y) * (1 - smoothstep(.79, 1, input.uv.y));
                return float4(.72, .83, .90, shape * input.alpha);
            }
            ENDCG
        }
    }
}
