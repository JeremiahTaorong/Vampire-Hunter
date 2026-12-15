Shader "ThroneRoom/Dawn Causeway"
{
    Properties
    {
        _MainTex ("Monastery stone", 2D) = "white" {}
        _Hunter ("Walker", Vector) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _Hunter;
            CBUFFER_END
            struct Out { float4 pos : SV_POSITION; float2 ground : TEXCOORD0; };
            Out vert(float4 pos : POSITION)
            {
                Out o;
                float3 ws = TransformObjectToWorld(pos.xyz);
                o.pos = TransformWorldToHClip(ws);
                o.ground = ws.xz;
                return o;
            }
            half4 frag(Out i) : SV_Target
            {
                float2 p = i.ground;
                float2 stone = p * float2(.93, 1.48);
                stone.x += .5 * frac(floor(stone.y) * .5) * 2.;
                float2 id = floor(stone);
                float age = frac(dot(frac(id * float2(.37,.23)),float2(4.88,5.76)));
                float2 edge = .5 - abs(frac(stone) - .5);
                float2 pixel = max(fwidth(p) * float2(.93,1.48),.001);
                float2 cut = smoothstep(.007 - pixel*.55,.007 + pixel*.55,edge);
                float block = lerp(1.,cut.x * cut.y,1.-smoothstep(.012,.1,max(pixel.x,pixel.y)));
                half3 tile = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,p*float2(.29,.31)).rgb;
                float lum = dot(tile,half3(.28,.57,.15));
                float walkingLight = exp(-.16*abs(p.y+23.));
                float sun = exp(-.9 * abs(p.x + 1.16)) * (.18 + lum);
                float edgeShade = 1.-.53*smoothstep(1.68,2.55,abs(p.x));
                half3 ground = lerp(half3(.038,.032,.043), half3(.167,.111,.081), walkingLight);
                ground += sun * half3(.26,.137,.065);
                ground *= (.31 + lum*1.25) * (.87 + .22 * age) * (.52 + .48*block) * edgeShade;
                // Anchor the silhouette without another real-time shadow map.
                float2 delta = p - _Hunter.xz;
                float along = saturate(dot(delta,float2(.19,.4)));
                float2 cast = delta - along * float2(.96,2.02);
                float contact = exp(-dot(delta,delta)*9.);
                float penumbra = exp(-dot(cast,cast)*lerp(13.,3.,along)) * (1.-along*.9);
                ground *= 1.-saturate(contact*.46+penumbra*.56);
                return half4(lerp(ground,half3(.205,.146,.16),smoothstep(26.,44.,-p.y)),1);
            }
            ENDHLSL
        }
    }
}
