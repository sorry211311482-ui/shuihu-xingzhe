Shader "Xingzhe/StateWash" {
 Properties { _Tone("Tint", Color)=(1,1,1,1) _Clock("Clock", Float)=0 _Fire("Fire",Float)=0 }
 SubShader {
 Tags {"Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True"}
 Pass {
 Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 float4 _Tone; float _Clock,_Fire;
 struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float h:TEXCOORD1; };
 Out vert(appdata_base v){
   Out o;
   float h=v.vertex.y;
   float wave=saturate(h-.15)*_Fire;
   v.vertex.xz+=wave*.06*sin(_Clock*6+h*7+v.vertex.zx*4);
   v.vertex.y+=wave*.11*cos(_Clock*5+v.vertex.x*7);
   o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;o.h=h;return o;
 }
 float4 frag(Out i):SV_Target{
   float u=i.uv.x,w=abs(2*i.uv.y-1);
   float streak=sin(i.uv.y*31+u*4+sin(_Clock*3-u*9));
   float alpha=(1-smoothstep(.42,1,w))*smoothstep(0,.14,min(u,1-u));
   float heat=.5+.5*sin(i.h*13-_Clock*8+i.uv.y*3);
   float fire=_Fire*step(.08,i.h);
   alpha*=lerp(1,.50+.23*heat+.14*streak,fire);
   float3 rgb=lerp(_Tone.rgb,float3(1,.22,.02),fire*heat*heat*(1-w));
   return float4(rgb*(1+.14*streak),alpha*_Tone.a);
 }
 ENDCG
 }
 }
}
