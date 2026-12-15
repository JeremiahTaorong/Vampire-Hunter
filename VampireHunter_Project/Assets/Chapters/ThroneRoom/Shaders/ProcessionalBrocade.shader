Shader "Vampire Hunter/Processional Brocade"
{
    Properties
    {
        [MainTexture] _BaseMap("Worn cloth", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Cutoff("Cutout", Range(0,1)) = .43
        [HideInInspector] _Cull("Cull", Float) = 2
        [HideInInspector] _AlphaClip("Alpha clip", Float) = 1
        [HideInInspector] _ZWrite("Depth write", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Name "Brocade"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex WeaveVert
            #pragma fragment WeaveFrag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

            struct Attr { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fog : TEXCOORD3;
            };
            Varyings WeaveVert(Attr v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.vertex.xyz);
                o.pos = p.positionCS;
                o.world = p.positionWS;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Filter both edges of a thread together so it disappears into the pile
            // at grazing angles instead of sparkling on distant steps.
            float yarn(float d, float radius, float footprint)
            {
                float aa = max(footprint, .0006);
                return saturate((d + radius) / aa + .5) - saturate((d - radius) / aa + .5);
            }
            half4 WeaveFrag(Varyings i) : SV_Target
            {
                half4 cloth = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(cloth.a - _Cutoff);
                float2 p = i.world.xz;
                float2 fw = fwidth(p);
                float x = abs(p.x);
                float edge = abs(x - 1.48);
                float roll = abs(frac((p.y + .14) / .48) - .5) * .48;
                float border = 1 - smoothstep(.155 - fw.x, .155 + fw.x + .0001, edge);
                float bands = yarn(edge - .18, .014, fw.x) + .8 * yarn(edge - .135, .0075, fw.x);
                float leaf = edge + .5 * roll;
                float diadem = yarn(leaf - .097, .010, fw.x + fw.y * .5) + .86 * yarn(leaf, .044, fw.x + fw.y * .5);
                float thread = saturate(bands + border * diadem * (1 - smoothstep(.05,.23,fw.y)));

                // Low-contrast damask, symmetric about the aisle. The centre never
                // uses the bright red of the boss's ground warning.
                float2 cell = abs(frac(p / float2(.84, 1.16) + .5) - .5);
                float facet = cell.x + cell.y;
                float pixel = fw.x / .84 + fw.y / 1.16;
                float pattern = yarn(facet - .48, .018, pixel) + .60 * yarn(facet - .25, .027, pixel);
                pattern *= (1 - smoothstep(1.18, 1.27, x)) * (1 - smoothstep(.08, .29, pixel));
                float weave = sin(p.y * 440) * sin(p.x * 406) * (1 - smoothstep(.002,.009,max(fw.x,fw.y)));
                float wear = saturate(.44 + cloth.r * 1.65) * (.95 + .05 * weave);
                half3 pile = cloth.rgb * half3(.78,.84,.78) * (1 - .33 * border - .28 * pattern + .06 * weave);
                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(pile, half3(.51,.255,.067) * wear, thread);
                s.metallic = thread * .26;
                s.smoothness = .10 + thread * .24;
                s.occlusion = 1;
                s.alpha = 1;
                s.emission = half3(.042,.017,.003) * thread * wear;
                InputData l = (InputData)0;
                l.positionWS = i.world;
                l.normalWS = NormalizeNormalPerPixel(i.normal);
                l.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                l.shadowCoord = TransformWorldToShadowCoord(i.world);
                l.bakedGI = SampleSH(l.normalWS);
                l.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                l.shadowMask = 1;
                l.fogCoord = i.fog;
                half4 result = UniversalFragmentPBR(l, s);
                result.rgb = MixFog(result.rgb, i.fog);
                return result;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    Fallback "Universal Render Pipeline/Lit"
}
