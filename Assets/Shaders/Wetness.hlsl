// What rain does to everything it falls on, for every shader that shows it. It needs a Hash(float2) before it. Weather Look
// says whether it rains.
#ifndef BUMPOLINO_WETNESS
#define BUMPOLINO_WETNESS

// 0 when it is dry, 1 in the rain. The same for all materials.
half _Wetness;

static const half3 RainySky = half3(0.6, 0.68, 0.76);
static const half3 RainyClouds = half3(0.93, 0.96, 1);

// How steep the rings are that falling drops make on water. Each square has one drop at a time, at ever new places.
float2 SlopeOfDrops(float2 place, float size)
{
    // Too fine to be seen from high above, where they would only flicker.
    float seen = saturate(1.6 - 5 * max(fwidth(place.x), fwidth(place.y)) / size);
    if (seen <= 0) return 0;
    float2 cell = floor(place / size);
    float time = _Time.y * 1.6 + Hash(cell) * 9;
    float turn = floor(time);
    float age = time - turn;
    float2 middle = cell + 0.3 + 0.4 * float2(Hash(cell + turn * 1.37), Hash(cell.yx + turn * 2.11 + 5.3));
    float2 away = place / size - middle;
    float distance = length(away);
    float beyondCrest = distance - 0.3 * age;
    return seen * away / max(distance, 0.02) * (1 - age) * exp(-beyondCrest * beyondCrest * 900) * sin(beyondCrest * 60 + 1.2);
}

#endif
