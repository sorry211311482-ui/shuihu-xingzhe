Shader "Xingzhe/Zishi Return/Banner"
{
    SubShader
    {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" }
        Cull Off

        CGPROGRAM
        #pragma surface surf Lambert vertex:vert addshadow
        #pragma target 3.0

        float _Clock, _Wind;

        struct Input
        {
            float2 clothUV;
            float strand;
        };

        void vert(inout appdata_full vertex, out Input output)
        {
            UNITY_INITIALIZE_OUTPUT(Input, output);
            float2 uv = vertex.texcoord.xy;
            output.clothUV = uv;
            output.strand = vertex.texcoord1.y;
            float sway = sin(_Clock * 2.6 + uv.y * 5.0 + vertex.texcoord1.x * 6.28);
            float fold = sin(uv.x * 15.5 + uv.y * 3.8 + _Clock * 1.05);
            vertex.vertex.xyz += float3(.76, .12, -.50) * (_Wind * .057 * sway + fold * .033) *
                uv.y * output.strand;
        }

        void surf(Input input, inout SurfaceOutput surface)
        {
            float2 uv = input.clothUV;
            float hem = .90 + abs(uv.x - .5) * .25;
            float fray = .012 * sin(uv.x * 141) * sin(uv.x * 35.2);
            clip(lerp(1, hem + fray - uv.y, input.strand));

            float ribs = .92 + .065 * sin(uv.x * 16 + uv.y * 1.7);
            float edge = smoothstep(0, .048, min(uv.x, 1 - uv.x));
            float weave = 1 - .03 * abs(sin(uv.x * 410) * sin(uv.y * 640));
            float3 cloth = float3(.81, .79, .71) * ribs * weave * lerp(.83, 1, edge);
            surface.Albedo = lerp(float3(.17, .121, .073), cloth, input.strand);
            surface.Emission = cloth * (.22 + .055 * ribs) * input.strand;
            surface.Alpha = 1;
        }
        ENDCG
    }
    Fallback Off
}
