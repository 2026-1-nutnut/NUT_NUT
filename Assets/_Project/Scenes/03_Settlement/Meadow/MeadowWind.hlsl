#ifndef NUTNUT_MEADOW_WIND
#define NUTNUT_MEADOW_WIND
// Metres and seconds in both shading passes. Long crests cross the field at a
// slight angle; the slower crosswind curves their leading edges.
float MeadowGust(float2 p, float seconds)
{
    float phase = dot(p, float2(.44, .21)) - seconds * 1.72;
    return smoothstep(-.46, .9, sin(phase + 1.45 * sin(dot(p, float2(-.12, .20)) - seconds * .32)));
}
#endif
