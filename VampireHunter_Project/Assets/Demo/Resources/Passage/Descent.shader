Shader "Night/Descending stair"
{
 Properties { _HalfWidth("Half width", Float)=3.95 _Open("Opening",Range(0,1))=0 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-5" "RenderType"="Opaque" }
  Pass
  {
   Cull Off ZWrite On ZTest LEqual
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input {float4 positionOS:POSITION;};
   struct Vary {float4 pos:SV_POSITION;float3 local:TEXCOORD0;};
   CBUFFER_START(UnityPerMaterial)
    float _HalfWidth,_Open;
   CBUFFER_END
   Vary vert(Input v){Vary o;o.pos=TransformObjectToHClip(v.positionOS.xyz);o.local=v.positionOS.xyz;return o;}
   float hash(float2 p) {float3 q=frac(p.xyx*float3(.1031,.1030,.0973));q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
   float ashlar(float2 p)
   {
    float2 seam=fwidth(p);
    p.x+=floor(p.y)*.5;
    float rnd=hash(floor(p));
    float2 f=frac(p);
    float2 e=min(f,1-f);
    float joint=min(e.x*1.5,e.y);
    float detail=saturate(1-max(seam.x,seam.y)*4);
    float bevel=smoothstep(.003,.043,joint);
    float grain=hash(floor(p*76))-.5;
    float veins=sin(17*p.y+sin(p.x*22+f.y*4)+rnd*24);
    float face=(.5+.52*rnd+.16*grain+.055*veins)*(.2+.8*bevel);
    face+=.16*smoothstep(.92,.974,f.y)*bevel;
    return lerp(.64,face,detail);
   }
   half4 frag(Vary i):SV_Target
   {
    float3 ro=i.local;
    clip(_HalfWidth*_Open-abs(ro.x)-.002);
    float3 eye=TransformWorldToObject(GetCameraPositionWS());
    float3 rd=normalize(ro-eye);
    clip(rd.z-.01);
    float dz=max(.01,rd.z);
    // A sloping vaulted nave. Intersect tread tops and risers separately.
    float t=25/dz;
    float side=rd.x<0?-1:1;
    float wall=(_HalfWidth*side-ro.x)/(rd.x+side*.00001);
    t=min(t,wall);
    float slope=.34;
    float roof=(5.35-ro.y)/max(.001,rd.y+slope*dz);
    t=min(t,roof);
    float down=max(.0001,-rd.y);
    // First tread whose back edge is below the eye ray. A plane-only
    // intersection flattens the stair edges as the camera moves forward.
    float stepZ=.59;
    float row=max(0,floor((ro.y*dz-stepZ*down)/(stepZ*max(.0001,down-slope*dz)))+1);
    float stairs=down>slope*dz?(ro.y+row*stepZ*slope)/down:1e5;
    t=min(t,stairs);
    float3 p=ro+t*rd;
    float h=p.y+slope*p.z;
    float2 uv=float2(p.z*.79,h*1.56);
    float stone=ashlar(uv);
    if(t==stairs)
    {
     float edge=frac(p.z/stepZ);
     stone=ashlar(float2(p.x*.53,p.z/stepZ))*(.58+.42*edge);
     stone+=1.16*smoothstep(.78,.965,edge);
     stone*=1-.46*smoothstep(1.95,3.64,abs(p.x));
    }
    if(t==roof)stone=.34*ashlar(float2(p.x,p.z));
    float3 c=stone*float3(.020,.032,.084)*(.4+.49*saturate(h*.6+.45));
    float3 fires=0;
    [unroll] for(int j=0;j<5;j++)
    {
     float depth=2.3+j*4.4;
     float3 v=ro+rd*(depth/dz);
     v.y+=depth*slope;
     float x=abs(v.x);
     float arch=max(x,length(float2(x+.65,max(0,v.y-2.1)))-.65);
     if(depth<t*dz && arch>3.29 && v.y>0)
     {
      float angular=atan2(max(0,v.y-2.1),x+.65);
      float course=v.y<2.1?v.y*1.7:3.57+angular*6;
      c=float3(.017,.025,.064)*ashlar(float2(arch*3,course))*(1-.09*j);
      float2 lamp=float2(x-3.21,v.y-1.95);
      c+=float3(.26,.063,.009)/(.15+dot(lamp,lamp)*2.3);
      c+=float3(.029,.046,.075)*(1-smoothstep(0,.06,arch-3.29));
      break;
     }
     float2 flame=float2(x-3.13,v.y-1.72);
     float flicker=.9+.1*sin(_Time.y*7+j*41);
     float3 ember=float3(.86,.28,.056)*flicker;
     if(t*dz>=depth-.26)
     {
      float2 tray=abs(flame+float2(.035,.21));
      if(tray.y<.07 && tray.x<.21 || tray.y<.43 && abs(flame.x)<.036 && flame.y<-.21)
          c=float3(.006,.004,.009);
      flame.x+=.018*sin(9*_Time.y+flame.y*8+j*9);
      flame.y+=.04*sin(4*_Time.y-j);
      fires+=ember*(.022/(.041+dot(flame,flame))+5*exp(-length(flame*float2(1.8,.65))*16));
     }
     float3 d=float3(abs(p.x)-3.13,h-1.72,p.z-depth);
     c+=ember*stone*.33/(.38+dot(d,d));
    }
    float2 seal=float2(ro.x,ro.y)+rd.xy*(25/dz)-float2(0,1.75-25*slope);
    float radius=length(seal);
    float a=atan2(seal.y,seal.x+.00001);
    float ring=min(abs(radius-1.22),abs(radius-.98));
    ring=min(ring,abs(radius-.49-.39*cos(6*a)));
    ring=min(ring,length(float2(max(0,radius-1.55),abs(sin(a*3))*radius+.01)));
    float mist=1-exp(-.042*t);
    c=lerp(c,float3(.005,.009,.034),mist)+fires;
    if(t*dz>24.9)c+=float3(.8,.018,.059)*(.19/(1+dot(seal,seal))+.91*exp(-ring*15))*(.84+.16*sin(2*_Time.y));
    c*=smoothstep(0,.29,_HalfWidth-abs(ro.x))*smoothstep(0,.28,5.35-ro.y);
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
