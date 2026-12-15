Shader "Vampire Hunter/Vista Trail"
{
    Properties
    {
        _BaseMap("Village ground", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _RoadTile("Village tile metres", Float) = 7
        _Smoothness("Smoothness", Range(0, 1)) = 0
        _Metallic("Metallic", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "VistaAir.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/GlobalIllumination.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float4 _BaseColor;
            float _RoadTile;
            float _Smoothness;
            float _Metallic;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv2 : TEXCOORD1;
            };
            struct Interpolators
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float2 roadMask : TEXCOORD2;
            };

            Interpolators Vert(Attributes input)
            {
                Interpolators output;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = normalInputs.normalWS;
                output.color = input.color;
                output.roadMask = input.uv2;
                return output;
            }

            half4 Frag(Interpolators input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float depth = length(_WorldSpaceCameraPos - input.positionWS);
                half3 ground = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.positionWS.xz * .32).rgb;
                float grain = smoothstep(.024, .34, dot(ground, half3(.27, .58, .15)));
                float noise = .93 + .07 * sin(input.positionWS.x * 2.6 + cos(input.positionWS.z * 3.2))
                            * sin(input.positionWS.z * 1.84 - input.positionWS.y * 1.2);
                noise *= lerp(1.0, .52 + 1.23 * grain, smoothstep(.33, .85, n.y) * (1.0 - smoothstep(21.0, 72.0, depth)));
                float lambert = saturate(dot(n, normalize(float3(-.54, .66, .51))));
                half3 fake = input.color.rgb * (0.69 + .55 * lambert) * noise;

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap,
                    input.positionWS.xz / max(.01, _RoadTile)).rgb * _BaseColor.rgb;
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = SafeNormalize(GetCameraPositionWS() - input.positionWS);
                // Choose the shadow cascade per fragment. Interpolating coordinates from
                // vertices in different cascades makes a bright stripe move with the camera.
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.vertexLighting = half3(0, 0, 0);
                inputData.bakedGI = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.metallic = _Metallic;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                half3 lit = UniversalFragmentPBR(inputData, surface).rgb;

                half3 color = lerp(fake, lit, saturate(input.roadMask.x));
                half broad = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap, input.positionWS.xz*.031).g;
                half land = smoothstep(35.,88.,depth);
                color *= lerp(1.,.65 + 1.3*saturate(broad*2.5),land);
                return half4(VistaAir(color,input.positionWS,depth,broad),1);
            }
            ENDHLSL
        }
    }
}
