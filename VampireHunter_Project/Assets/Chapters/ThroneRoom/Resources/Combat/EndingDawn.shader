Shader "ThroneRoom/Ending Dawn"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            float hash21(float2 p)
            {
                float3 v = frac(p.xyx * float3(.1031, .11369, .13787));
                v += dot(v, v.yzx + 19.19);
                return frac((v.x + v.y) * v.z);
            }
            float cloud(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3.-2.*f);
                return lerp(lerp(hash21(i), hash21(i+float2(1,0)), f.x),
                    lerp(hash21(i+float2(0,1)),hash21(i+1.), f.x), f.y);
            }
            float ridge(float x)
            {
                return .047 * cloud(float2(x,1.7)) + .031 * cloud(float2(x*2.6,3.2)) +
                    .012 * cloud(float2(x*6.7,1.2)) + .007 * cloud(float2(x*19.,.13)) +
                    .002 * cloud(float2(x*73.,1.4));
            }
            float4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float2 disc = (uv - float2(.592, .355)) * float2(1.846, 1);
                float d = length(disc);
                float amber = exp(-d*d*43.);
                float height = smoothstep(.29,.68,uv.y);
                float3 sky = lerp(float3(.94,.48,.235),float3(.085,.152,.268),height);
                float2 wind = uv * float2(8.4,41.) + float2(.023*_Time.y, 0.);
                float n = cloud(wind) * .54 + cloud(wind*2.37) * .26 + cloud(wind*5.1) * .14 +
                          cloud(wind*11.8) * .06;
                float band = smoothstep(.29,.39,uv.y) * (1.-smoothstep(.48,.74,uv.y));
                sky = lerp(sky, float3(.93,.46,.28), smoothstep(.39,.56,n)*band*.63);
                sky = lerp(sky, float3(.22,.155,.22), smoothstep(.48,.71,n)*band*.79);
                sky = lerp(sky, float3(1.08,.77,.37), amber * .79);
                sky += float3(.44,.25,.08) * exp(-d*27.);
                sky += float3(.76,.8,.91) * (1.-smoothstep(.027,.029,d));

                // Three receding ranges. Lower the saddle under the rising sun.
                float shoulders = smoothstep(.015,.38,abs(uv.x-.59));
                float farRidge = .232 + ridge(uv.x*19.) + shoulders*.083;
                float middle = .204 + ridge(uv.x*24.+48.) + shoulders*.072;
                float nearRidge = .18 + ridge(uv.x*28.+19.) + shoulders*.054;
                float3 haze = float3(.77,.44,.29);
                float3 mountain = lerp(float3(.41,.226,.235), haze, saturate((farRidge-uv.y)*12.));
                sky = lerp(mountain,sky,smoothstep(farRidge-.006,farRidge+.001,uv.y));
                mountain = lerp(float3(.17,.121,.164), haze, saturate((middle-uv.y)*8.6));
                sky = lerp(mountain,sky,smoothstep(middle-.004,middle+.001,uv.y));
                float pine = frac(uv.x*540.);
                nearRidge += (1.-abs(2.*pine-1.)) * (.003+.009*hash21(float2(floor(uv.x*540.),2.)));
                sky = lerp(float3(.069,.064,.103),sky,smoothstep(nearRidge-.002,nearRidge+.0004,uv.y));
                return float4(sky,1.);
            }
            ENDCG
        }
    }
}
