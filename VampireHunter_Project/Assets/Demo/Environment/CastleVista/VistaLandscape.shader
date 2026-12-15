Shader "Vampire Hunter/Vista Landscape"
{
    Properties
    {
        _GroundTexture("Ground detail", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VistaAir.hlsl"

            TEXTURE2D(_GroundTexture);
            SAMPLER(sampler_GroundTexture);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };
            struct Interpolators
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half4 color : COLOR;
            };
            Interpolators Vert(Attributes input)
            {
                Interpolators output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                return output;
            }
            half4 Frag(Interpolators input) : SV_Target
            {
                float3 n = normalize(input.normal);
                float lambert = saturate(dot(n, normalize(float3(-.54, .66, .51))));
                float noise = .93 + .07 * sin(input.world.x * 2.6 + cos(input.world.z * 3.2))
                            * sin(input.world.z * 1.84 - input.world.y * 1.2);
                float depth = length(_WorldSpaceCameraPos - input.world);
                half3 detail = SAMPLE_TEXTURE2D(_GroundTexture, sampler_GroundTexture, input.world.xz * .32).rgb;
                float grain = smoothstep(.024,.34,dot(detail, half3(.27,.58,.15)));
                float nearGround = smoothstep(.33,.85,n.y) * (1.0 - smoothstep(21.0,72.0,depth));
                noise *= lerp(1.0, .52 + 1.23 * grain, nearGround);
                half3 stone = input.color.rgb * (0.69 + .55 * lambert) * noise;
                half broad = SAMPLE_TEXTURE2D(_GroundTexture,sampler_GroundTexture, input.world.xz*.031).g;
                half land = smoothstep(35.,88.,depth);
                stone *= lerp(1.,.65 + 1.3*saturate(broad*2.5),land);
                return half4(VistaAir(stone,input.world,depth,broad),1);
            }
            ENDHLSL
        }
    }
}
