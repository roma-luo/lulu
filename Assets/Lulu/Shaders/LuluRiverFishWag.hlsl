// The goldfish's tail (LuluRiverFish.shader, every pass): past the body every vertex is pushed sideways by a wave that runs
// down the fish, growing towards the tail. _RiverFishA (declared by the including pass): x sway (share of the length), y beats
// a second, z waves along the fish, w where on the fish the sway starts (the nose is z +0.5, the tail -0.5);
// _WagK (the material's, per kind): x sway x, y beats x.
// (Sound Garden, fluid: GrooveFluid.cs) woken by the leaping fish (fish.slot), the tail locks to the music's beat and its wave
// runs down the spine with its own lag; before that, the same as ever, a little quieter:
//   _LuluGrooveFishA: x the tail's phase (cycles, CPU, on the beat), y lag nose -> tail (cycles), z sway woken (x the old sway), w slot
//   _LuluGrooveFishB: x the sway kept before it wakes (1 = as it was), y spread between fish (cycles per metre), z, w -
#ifndef LULU_RIVER_FISH_WAG_INCLUDED
#define LULU_RIVER_FISH_WAG_INCLUDED
#include "LuluGroove.hlsl"
float4 _LuluGrooveFishA, _LuluGrooveFishB;
float3 FishWag(float3 p)
{
    float3 origin = TransformObjectToWorld(float3(0, 0, 0));
    float tail = saturate((_RiverFishA.w - p.z) / max(_RiverFishA.w + 0.5, 0.05));
    tail *= tail;
    float ph = _Time.y * _RiverFishA.y * _WagK.y * 6.2831853 + dot(origin.xz, float2(3.1, 1.7)) - p.z * _RiverFishA.z * 6.2831853;
    float wag = sin(ph);
    if (_LuluGrooveFluid > 0.5)
    {
        float aw = LGAwake(LGSlot(_LuluGrooveFishA.w), origin);
        float locked = sin(6.2831853 * (_LuluGrooveFishA.x + dot(origin.xz, float2(0.7, 0.3)) * _LuluGrooveFishB.y - (0.5 - p.z) * _LuluGrooveFishA.y));
        wag = lerp(wag * _LuluGrooveFishB.x, locked * _LuluGrooveFishA.z, aw);
    }
    p.x += _RiverFishA.x * _WagK.x * tail * wag;
    return p;
}
#endif
