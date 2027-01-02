Shader "Xingzhe/JingyangForestParticles"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Softness ("Softness", Range(0.2, 4.0)) = 1.6
        _LeafMode ("Leaf Mode", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+15"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                UNITY_FOG_COORDS(1)
            };

            float4 _Tint;
            float _Softness;
            float _LeafMode;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Tint;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float alpha;
                float3 rgb = i.color.rgb;
                if (_LeafMode > 0.5)
                {
                    // Slender pine needle / autumn leaf silhouette with central vein shading.
                    float taper = 1.0 - abs(p.x) * 0.72;
                    float body = 1.0 - smoothstep(0.32 * taper, 0.95 * taper, abs(p.y));
                    float tips = 1.0 - smoothstep(0.72, 1.0, abs(p.x));
                    float vein = 1.0 - smoothstep(0.0, 0.14, abs(p.y));
                    alpha = saturate(body * tips);
                    rgb *= (0.86 + 0.24 * vein);
                }
                else
                {
                    // Soft radial mountain mist / dust mote.
                    float d = saturate(1.0 - length(p));
                    alpha = pow(d, _Softness);
                }

                fixed4 col = fixed4(rgb, saturate(alpha * i.color.a));
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
