Shader "Night/Broken rose"
{
 Properties { _Strength("Light",Float)=0 _Age("Seconds",Float)=0 }
 SubShader
 {
  Tags {"Queue"="Transparent+2" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Blend One One
   Cull Off ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V {float4 p:POSITION;float2 uv:TEXCOORD0;};
   struct F {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   CBUFFER_START(UnityPerMaterial)
    float _Strength,_Age;
   CBUFFER_END
   F vert(V i){F o;o.p=TransformObjectToHClip(i.p.xyz);o.uv=i.uv*2-1;return o;}
   float stroke(float d,float w,float aa){return 1-smoothstep(w,w+aa,abs(d));}
   half4 frag(F i):SV_Target
   {
    float2 p=i.uv;
    float r=length(p),aa=max(fwidth(r)*1.3,.001);
    float a=atan2(p.y,p.x)+_Age*.09;
    // Eight interlocking lancets echo the rose window behind the throne.
    float k=abs(frac(a*1.27323954+.5)-.5)*.785398;
    float2 q=r*float2(cos(k),sin(k));
    float petal=length((q-float2(.513,0))*float2(.63,1.16))-.165;
    float clover=length(q-float2(.662,.136))-.084;
    float filigree=stroke(petal,.0045,aa)+stroke(clover,.003,aa);
    float rims=stroke(r-.806,.006,aa)+stroke(r-.772,.002,aa)+stroke(r-.278,.004,aa);
    float spines=stroke(q.y,.0025,aa)*smoothstep(.33,.62,r)*(1-smoothstep(.914,.964,r));
    float diamond=abs(r-.846)+q.y*.65;
    float inlay=stroke(diamond-.044,.004,aa);
    float sparks=pow(saturate(cos(a*48+_Age*9)),11)*stroke(r-.741,.014,aa);
    float rays=pow(saturate(cos(8*a)),28)*exp(-abs(r-.79)*9);
    float glow=exp(-abs(r-.79)*12)+.4*exp(-abs(petal)*21);
    float pulse=.75+.25*cos(3*a-.85*_Age);
    float3 color=(rims+filigree*.78)*float3(1.48,.055,.069)*pulse
        +(inlay+spines+sparks*.8)*float3(2.1,.73,.21)+float3(.44,.008,.026)*(glow+rays);
    return half4(color*_Strength*(1-smoothstep(.935,1,r)),0);
   }
   ENDHLSL
  }
 }
}
