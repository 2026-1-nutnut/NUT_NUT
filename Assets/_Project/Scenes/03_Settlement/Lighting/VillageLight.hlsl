#ifndef NUTNUT_VILLAGE_LIGHT
#define NUTNUT_VILLAGE_LIGHT

// Night, painted sky, live shadow range, exterior. All zero outside settlement.
float4 _TownLightState;
float4 _TownMovement; // seconds since crossing (-1 before), lamp response, coat rim, trace river reflections
float4 _TownFishingFloat; // position XZ, highlight suppression
float4x4 _TownLightProjection;
TEXTURE2D(_TownLightAtlas);
SAMPLER(sampler_TownLightAtlas);

TEXTURE3D(_TownBounce);
SAMPLER(sampler_TownBounce);
half3 VillageBounce(float3 world)
{
    float3 uvw = (world + float3(20, 2, 15)) / float3(40, 25, 50);
    half4 lamp = SAMPLE_TEXTURE3D_LOD(_TownBounce, sampler_TownBounce, uvw, 0) * 4;
    half3 night = lamp.r * half3(1, .35, .059) + lamp.g * half3(1, .184, .018) +
                  lamp.b * half3(.13, .52, 1);
    half3 day = lamp.a * half3(1, .48, .11);
    return lerp(day, night, _TownLightState.x) * _TownLightState.w;
}

float3 VillageLightUV(float3 world)
{
    return mul(_TownLightProjection, float4(world, 1)).xyz;
}

// RG are morning/evening depths, BA are the corresponding canopy openings.
// The baked light field never follows the player, unlike cascaded shadows.
half2 VillageVisibility(float3 projected)
{
    half4 lookup = SAMPLE_TEXTURE2D_LOD(_TownLightAtlas, sampler_TownLightAtlas, projected.xy, 0);
    half2 mask = lerp(lookup.rb, lookup.ga, _TownLightState.x);
    float delta = (projected.z - mask.x) * 192.0;
    return half2(smoothstep(-1.24, -.26, delta), mask.y);
}

half VillageDistantShade(float3 world)
{
    float3 toEye = world - GetCameraPositionWS();
    float d2 = dot(toEye, toEye);
    float range = _TownLightState.z;
    float start = range * .78;
    // The near cascades already resolve moving grass, doors and the bridge.
    half visibility = 1;
    [branch] if (d2 >= start * start && _TownLightState.w >= .5)
    {
        float blend = smoothstep(start, max(.1, range), sqrt(d2));
        half open = VillageVisibility(VillageLightUV(world)).x;
        visibility = 1 - blend * (1 - open) * lerp(.77h, .51h, _TownLightState.x);
    }
    return visibility;
}
#endif
