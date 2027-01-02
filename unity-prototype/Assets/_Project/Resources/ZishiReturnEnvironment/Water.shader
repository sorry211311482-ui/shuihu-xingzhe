Shader "Xingzhe/Zishi Return/Water"
{
    Properties { _Sky ("Cloud Reflection", Color) = (.40, .50, .58, 1) }

    SubShader
    {
        Tags { "Queue" = "Transparent-45" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            float _Clock;
            float4 _Sky;

            struct Patch
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                float4 seed : TEXCOORD1;
            };

            struct Surface
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                float2 seed : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            Surface vert(Patch input)
            {
                Surface output;
                output.clip = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.world = mul(unity_ObjectToWorld, input.position).xyz;
                output.seed = input.seed.xy;
                UNITY_TRANSFER_FOG(output, output.clip);
                return output;
            }

            float4 frag(Surface input) : SV_Target
            {
                float2 p = input.uv * 2 - 1;
                float edgeWarp = sin(p.x * 8 + input.seed.x * 4) * sin(p.y * 7 - 1) * .10;
                float mask = 1 - smoothstep(.52, .97, length(p) + edgeWarp);
                float phase = frac(_Clock * .93 + input.seed.x);
                float rippleDistance = length((input.uv - float2(.56, .41)) * float2(1,.98));
                float ripple = (1 - smoothstep(.02, .058, abs(rippleDistance - phase * .52))) *
                    (1 - phase) * input.seed.y;
                float3 toView = normalize(_WorldSpaceCameraPos - input.world);
                float fresnel = pow(1 - saturate(toView.y), 2);
                float4 color = float4(lerp(_Sky.rgb * .32, _Sky.rgb * .93, fresnel) + ripple * .12,
                    mask * (.14 + fresnel * .34 + ripple * .13));
                UNITY_APPLY_FOG(input.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
}
