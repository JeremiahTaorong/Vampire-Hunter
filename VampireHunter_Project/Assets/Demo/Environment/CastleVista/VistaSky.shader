Shader "Vampire Hunter/Vista Sky"
{
    Properties
    {
        _MoonDirection("Moon direction", Vector) = (1,.092,-.082,0)
        _NightClouds("Silver cloud bank", 2D) = "grey" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_NightClouds);
            SAMPLER(sampler_NightClouds);
            float4 _MoonDirection;
            struct Attributes { float4 positionOS : POSITION; };
            struct Interpolators { float4 positionCS : SV_POSITION; float3 directionOS : TEXCOORD0; };
            Interpolators Vert(Attributes input)
            {
                Interpolators output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.directionOS = input.positionOS.xyz;
                return output;
            }
            // Keep a single moon fixed to the landscape as the view sweeps the real castle.
            // Only the upper clouds and the distant mountain band are used from the painting.
            half4 Frag(Interpolators input) : SV_Target
            {
                float3 d = normalize(input.directionOS);
                float3 moon = normalize(_MoonDirection.xyz);
                float yaw = atan2(d.x * moon.z - d.z * moon.x, d.x * moon.x + d.z * moon.z);
                float elevation = asin(clamp(d.y,-1.,1.));
                float angle = elevation - asin(moon.y);
                float x = .291 + yaw * .376;
                float y = .802 + .668 * angle;
                float edge = smoothstep(.007,.089,x) * (1.-smoothstep(.904,.992,x));
                float2 upper = float2(clamp(x,.005,.995),clamp(y,.733,.992));
                float2 side = float2(.779+.184*d.z,clamp(y,.633,.992));
                half3 cloud = SAMPLE_TEXTURE2D(_NightClouds,sampler_NightClouds,upper).rgb;
                half3 flank = SAMPLE_TEXTURE2D(_NightClouds,sampler_NightClouds,side).rgb;
                half3 silver = lerp(flank,cloud,edge);
                float3 night = lerp(silver * 1.08, half3(.004,.008,.022),smoothstep(.247,.41,elevation));
                // A second layer fills the horizon below the playable mountain.
                float2 ridges = float2(.69+d.z*.146,clamp(.544 + elevation*.72,.493,.72));
                half3 mountain = SAMPLE_TEXTURE2D(_NightClouds,sampler_NightClouds,ridges).rgb;
                float3 horizon = lerp(mountain,half3(.036,.061,.094),(1.-smoothstep(-.11,-.022,elevation))*.82);
                night = lerp(horizon,night,smoothstep(-.012,.046,elevation));
                float falloff = distance(d,moon);
                night += half3(.066,.082,.101) * exp(-falloff*10.5);
                return half4(night,1);
            }
            ENDHLSL
        }
    }
}
