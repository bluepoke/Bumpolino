// What rain does to everything it falls on, for every shader that shows it. It needs a Hash(float2) before it. Weather Look
// says whether it rains.
#ifndef BUMPOLINO_WETNESS
#define BUMPOLINO_WETNESS

// 0 when it is dry, 1 in the rain. The same for all materials.
half _Wetness;

static const half3 RainySky = half3(0.6, 0.68, 0.76);
static const half3 RainyClouds = half3(0.93, 0.96, 1);

// How steep the rings are that falling drops make on water. Each square has at most one drop at a time, at ever new places.
float2 SlopeOfDrops(float2 place, float size)
{
    float2 cell = floor(place / size);
    // Each square at its own pace, otherwise all of them would beat together.
    float time = _Time.y * lerp(1.1, 2.3, Hash(cell + 3.7)) + Hash(cell) * 9;
    float turn = floor(time);
    float age = time - turn;
    float2 drop = cell + turn * float2(1.37, 2.11);
    // Showers that move on: many drops in one place and few in another.
    float chance = lerp(0.4, 1, Hash(floor(cell / 3 + turn * 0.13) + 41.3));
    if (Hash(drop + 17.9) > chance) return 0;
    // Mostly small ones and a few large ones, as far apart from the edge of the square as their ring grows.
    float chosen = Hash(drop.yx + 8.3);
    float share = lerp(0.5, 1, chosen * chosen);
    float2 middle = lerp(0.36 * share, 1 - 0.36 * share, float2(Hash(drop), Hash(drop.yx + 5.3)));
    // Too fine to be seen from high above, where they would only flicker.
    float seen = saturate(1.6 - 5 * max(fwidth(place.x), fwidth(place.y)) / (size * share));
    float2 away = (place / size - cell - middle) / share;
    float distance = length(away);
    float beyondCrest = distance - 0.3 * age;
    return seen * lerp(0.6, 1, chosen) * away / max(distance, 0.02) * (1 - age) * exp(-beyondCrest * beyondCrest * 900) * sin(beyondCrest * 60 + 1.2);
}

// All rings of the rain. Two layers with squares of different sizes, turned against each other and against the world, so
// that no rows show.
float2 SlopeOfRain(float2 place, float size)
{
    const float2x2 one = float2x2(0.857, 0.515, -0.515, 0.857);
    const float2x2 other = float2x2(0.326, -0.945, 0.945, 0.326);
    return mul(SlopeOfDrops(mul(one, place), size), one) + mul(SlopeOfDrops(mul(other, place) + 31.7, size * 1.45), other);
}

#endif
