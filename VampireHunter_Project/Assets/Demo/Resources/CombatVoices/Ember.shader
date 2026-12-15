Shader "Night/Ember"
{
 Properties { _Shape("Core",Float)=0 }
 SubShader
 {
  Tags {"Queue"="Transparent+4" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
  Pass
  {
   Blend One OneMinusSrcAlpha
   Cull Off ZWrite Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct V {float4 p:POSITION;float4 c:COLOR;float2 uv:TEXCOORD0;};
   struct F {float4 p:SV_POSITION;half4 c:COLOR;float2 uv:TEXCOORD0;};
   CBUFFER_START(UnityPerMaterial)
    float _Shape;
   CBUFFER_END
   F vert(V i){F o;o.p=TransformObjectToHClip(i.p.xyz);o.c=i.c;o.uv=i.uv*2-1;return o;}
   half4 frag(F i):SV_Target
   {
    float r=dot(i.uv,i.uv);
    float fall=saturate(1-r);
    if(_Shape>2.5)
    {
      float2 p=i.uv;
      float slash=saturate(1-abs(p.y+.16*p.x*p.x)*23);
      float ray=saturate(1-abs(p.x+.1*p.y)*35);
      float core=exp(-r*49);
      float ring=exp(-abs(sqrt(r)-.42)*44)*saturate(.5+1.6*p.x);
      float shine=(slash*slash*3.1+ray*ray*1.8+core*3.3+ring*.62)*fall;
      return half4((i.c.rgb+core*.6)*shine*i.c.a,0);
    }
    if(_Shape>1.5) return half4(i.c.rgb*fall*fall*i.c.a,0);
    if(_Shape>.5)
    {
      float a=smoothstep(.02,.41,fall)*i.c.a;
      return half4(i.c.rgb*a,a);
    }
    float hot=pow(fall,9);
    return half4((i.c.rgb*(.68*fall*fall+hot*3.1)+i.c.rgb*i.c.rgb*hot*1.4)*i.c.a,0);
   }
   ENDHLSL
  }
 }
}
