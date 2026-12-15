Shader "Unshriven/Fountain flow"
{
    Properties { [Toggle] _Jet ("Water stream", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Moving water"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Jet;
            CBUFFER_END
            struct V {float4 pos:SV_POSITION; float3 world:TEXCOORD0; float2 uv:TEXCOORD1; half fog:TEXCOORD2;};
            V vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.fog=ComputeFogFactor(o.pos.z);
                o.uv=uv;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float t = _Time.y;
                float3 color;
                if (_Jet > .5)
                {
                    float streak = sin(23*i.uv.x+sin(16*i.uv.y-t*13)+i.uv.y*3);
                    float pulse = .5+.5*sin(57*i.uv.y-25*t+3*streak);
                    float glint = pow(saturate(.63*streak+.45*pulse),5);
                    color = lerp(float3(.034,.076,.098),float3(.104,.172,.2),pulse);
                    color += float3(.29,.41,.56)*glint;
                }
                else
                {
                    // Fold around the six spouts. Only the nearest splash produces ripples.
                    float2 p=i.world.xz;
                    float angle=round(atan2(p.x,p.y)*(.95492966))*1.04719755;
                    float d=length(p-2.04*float2(sin(angle),cos(angle)));
                    float ripple=sin(35*d-7*t)*saturate(1-d)*saturate(1-d);
                    float wave=sin(p.x*6+p.y*13+t*1.9)+.6*sin(p.y*8-p.x*11+t*.95);
                    float3 normal=normalize(float3(.063*wave+.13*ripple,1,.052*cos(7*p.y-4*p.x+1.8*t)+.18*ripple));
                    float facing=saturate(dot(normal,GetWorldSpaceNormalizeViewDir(i.world)));
                    color=lerp(float3(.009,.038,.037),float3(.082,.128,.17),pow(1-facing,2.4));
                    color+=float3(.20,.38,.45)*(saturate(1-7*d)+saturate(ripple)*.48);
                    color+=float3(.05,.078,.097)*pow(saturate(.64*wave),5);
                    color*=.55+.45*smoothstep(.0,.44,3.315-length(p));
                }
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
    }
}
