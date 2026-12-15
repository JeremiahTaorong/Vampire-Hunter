Shader "Unshriven/Chapel winter sky"
{
    Properties { _MainTex ("Ridge", 2D) = "black" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Varyings { float4 position:SV_POSITION; float3 ray:TEXCOORD0; };
            Varyings vert(float3 p:POSITION)
            {
                Varyings o;
                o.position = TransformObjectToHClip(p);
                o.ray = p;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float3 d = normalize(i.ray);
                float u = atan2(d.x,d.z) / TWO_PI + .5;
                // Front panorama and a cloud bank on the far side. Fade the zenith
                // and horizon to avoid stretching the painting at the poles.
                float elevation = clamp(asin(clamp(d.y,-1.,1.)), -.17, .44);
                float v = .50 + 1.85 * elevation - 2.0 * elevation * elevation;
                float x = .41 + (u-.5)*2.55;
                float3 ridge = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(clamp(x,.008,.992),v)).rgb;
                float3 cloud = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(.743+.21*d.x,v)).rgb;
                float3 sky = lerp(cloud,ridge,1-smoothstep(.37,.49,abs(x-.5)));
                sky = lerp(float3(.014,.021,.035),sky,smoothstep(-.18,.08,d.y));
                sky = lerp(sky,float3(.004,.008,.019),smoothstep(.27,.48,d.y));
                return half4(sky*.84,1);
            }
            ENDHLSL
        }
    }
}
