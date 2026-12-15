Shader "Unshriven/Castle candle windows"
{
    Properties { _Color ("Warm glass", Color) = (1,.57,.22,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            CBUFFER_END
            struct Varyings { float4 clipPosition:SV_POSITION; float2 uv:TEXCOORD0; half3 seed:COLOR; };
            Varyings Vert(float3 position:POSITION,float2 uv:TEXCOORD1,half4 seed:COLOR)
            {
                Varyings o;
                o.clipPosition = TransformObjectToHClip(position);
                o.uv = uv;
                o.seed = seed.rgb;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p = i.uv;
                float x = abs(2*p.x-1);
                clip(1.0 - .23*x*x - p.y);
                float crossbar = min(abs(p.y-.54),abs(p.y-.77));
                float antialias = saturate(max(fwidth(p.x), fwidth(p.y)) * 3.);
                float lead = smoothstep(.027,.054,x) * smoothstep(.012,.026,crossbar);
                float surround = smoothstep(0.,.16,1.-x) * smoothstep(0.,.14,p.y);
                half flicker = .95 + .05 * sin(_Time.y * 1.75 + 29.*i.seed.y);
                float illumination = lerp(.25,.9,i.seed.x) * (.95-.47*p.y) * flicker;
                return half4(_Color.rgb * illumination * surround * lerp(.095+.905*lead,.8,antialias),1);
            }
            ENDHLSL
        }
    }
}
