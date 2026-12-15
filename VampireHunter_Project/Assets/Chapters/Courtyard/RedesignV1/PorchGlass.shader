Shader "Unshriven/Leaded castle glass"
{
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque"}
        Pass
        {
            Name "Window"
            Tags {"LightMode"="UniversalForward"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Interpolators { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float fog:TEXCOORD1; };
            Interpolators Vert(float4 vertex:POSITION, float2 uv:TEXCOORD0)
            {
                Interpolators o;
                o.pos=TransformObjectToHClip(vertex.xyz);
                o.uv=uv;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Interpolators i):SV_Target
            {
                // UVs belong to the same two trapezoids even when Unity static batches the gate.
                float2 p=i.uv/float2(.7272,1.50096);
                p.y*=lerp(1.843,3.127,p.x);
                float2 grid=float2(p.x*4.0+p.y*1.78,p.x*4.0-p.y*1.78);
                float2 edge=abs(frac(grid)-.5);
                float lead=max(edge.x,edge.y);
                float aa=max(fwidth(lead),.003);
                float metal=smoothstep(.446-aa*.52,.446+aa*.52,lead);
                float2 cell=floor(grid);
                float shade=frac(52.982*frac(dot(cell,float2(.06711,.00584))));
                float lit=saturate(1.08-abs(p.y-1.07)*.81)*(1-.62*abs(p.x-.5));
                half3 glass=lerp(half3(.016,.023,.055),half3(.482,.183,.058),lit*lit);
                glass*=.62+.54*shade;
                glass=lerp(glass,half3(.008,.006,.010),metal);
                return half4(MixFog(glass,i.fog),1);
            }
            ENDHLSL
        }
    }
}
