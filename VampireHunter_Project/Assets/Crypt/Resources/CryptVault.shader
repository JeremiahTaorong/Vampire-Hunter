Shader "Unshriven/Vault masonry"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 uv:TEXCOORD1; };
            Varyings vert(float3 p:POSITION, float3 uv:TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(o.world);
                o.uv = uv;
                return o;
            }
            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            half4 frag(Varyings i):SV_Target
            {
                float2 grid = i.uv.xy * float2(1.12,2.45);
                grid.x += .5 * fmod(floor(grid.y),2);
                float2 edge = .5 - abs(frac(grid) - .5);
                float d = min(edge.x*2,edge.y);
                float aa = max(.01,fwidth(d));
                float stone = .48+.52*smoothstep(.02-aa,.085+aa,d);
                stone *= .72+.36*hash(floor(grid));
                stone *= .91+.09*hash(floor(i.uv.xy*46));
                float3 p = i.world;
                float hall = smoothstep(31,36,p.z)*(1-smoothstep(53,57,p.z));
                float3 tint = float3(.012,.018,.041);
                tint += hall*float3(.028,.002,.004)*saturate(1-abs(p.z-45)*.1);
                float glow = pow(saturate(1-abs(frac(p.z*.2)-.5)*2),3);
                tint += float3(.039,.012,.002)*glow*saturate((5.9-p.y)*.5);
                return half4(tint * stone * i.uv.z,1);
            }
            ENDHLSL
        }
    }
}
