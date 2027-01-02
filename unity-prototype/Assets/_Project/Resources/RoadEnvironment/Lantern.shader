Shader "Songfeng/Lantern"
{
    Properties
    {
        _MainTex ("Silk texture", 2D) = "white" {}
        _Color ("Silk tint", Color) = (1,1,1,1)
        [HDR] _Glow ("Lantern emission", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard
        sampler2D _MainTex;
        float4 _Color, _Glow;
        struct Input { float2 uv_MainTex; };
        void surf(Input input, inout SurfaceOutputStandard output)
        {
            float3 textureColor = tex2D(_MainTex, input.uv_MainTex).rgb;
            output.Albedo = textureColor * _Color.rgb;
            output.Smoothness = .20;
            output.Emission = lerp(.6, 1, textureColor) * _Glow.rgb;
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Standard"
}
