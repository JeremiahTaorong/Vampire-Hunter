#ifndef VH_VISTA_AIR_INCLUDED
#define VH_VISTA_AIR_INCLUDED
// Consistent extinction on both sides of the trail seam. World coordinates anchor
// the mist in the valleys, so the castle reveal can pan without a screen-space veil.
half3 VistaAir(half3 surface, float3 world, float depth, half grain)
{
    float farWeight = smoothstep(32., 116., depth);
    float height = world.y + 5.8 * sin(world.z*.047 + world.x*.016)
        + 2.9 * sin(world.x*.082 - world.z*.052) + grain * 3.;
    float lake = 1. - smoothstep(-16., 18., height);
    float flood = (1. - exp(-max(0., depth-38.)*.0058));
    half3 haze = lerp(half3(.028,.045,.076),half3(.065,.100,.146),lake);
    half distanceFade = smoothstep(135., 400., depth);
    haze = lerp(haze,half3(.036,.061,.094),distanceFade);
    surface *= lerp(half3(1.,1.,1.),half3(.26,.38,.56),farWeight);
    return lerp(surface,haze,saturate(flood*.85 + farWeight*lake*.52 + distanceFade*.17));
}
#endif
