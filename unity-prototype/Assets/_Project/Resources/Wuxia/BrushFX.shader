Shader "Xingzhe/BrushFX" {
 Properties { _Tone ("Tone",Color)=(1,1,1,1) _Mode ("Shape",Float)=0 _Life ("Age",Float)=0 }
 SubShader {
  Tags {"Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Pass {
   Cull Off ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct data {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;};
   data vert(appdata_base v){data o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;return o;}
   float4 _Tone;
   float _Mode,_Life;
   float hash(float2 q){float3 p=frac(q.xyx*float3(.1031,.1030,.0973));p+=dot(p,p.yzx+33.33);return frac((p.x+p.y)*p.z);}
   float noise(float2 q){
    float2 p=floor(q),u=frac(q);u=u*u*(3-2*u);
    return lerp(lerp(hash(p),hash(p+float2(1,0)),u.x),lerp(hash(p+float2(0,1)),hash(p+1),u.x),u.y);
   }
   float4 frag(data i):SV_Target{
    float2 p=i.uv*2-1;
    float w=abs(p.y),u=i.uv.x,a=1,light=1,core=0;
    if(_Mode<.5){
     float brush=noise(float2(u*13,i.uv.y*83));
     float endPos=min(1,.17+1.7*_Life);
     float tip=1-smoothstep(endPos-.08,endPos,u);
     float tail=smoothstep(_Life*.98-.32,_Life*.98+.11,u);
     core=1-smoothstep(.02,.165,abs(p.y-.39));
     a=tip*tail*(1-smoothstep(.46,1,w))*(.34+brush*.59+.73*core);
    }else if(_Mode<1.5){
     a=(1-w*w)*(.45+.55*sin(u*3.14159));core=1-smoothstep(.0,.35,w);
    }else if(_Mode<2.5){
     a=pow(saturate(1-length(p)),3.4);core=a;
    }else{
     float2 q=4*p+_Life;
     float v=noise(q)*.7+noise(q*2.4)*.3;
     a=saturate((1-length(p)+v*.56-.33)*1.3)*(.31+.69*v);
     light=0;
    }
    a=saturate(a*_Tone.a);
    return float4(lerp(_Tone.rgb,float3(1,.96,.82),core*.48)*a*(1+light*.48),a*(1-light*.45));
   }
   ENDCG
  }
 }
}
