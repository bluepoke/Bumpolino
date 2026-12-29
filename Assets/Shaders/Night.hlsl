// What the night does to colours that no light falls on, such as a sky that is painted in a shader. Weather Look says whether
// it is night.
#ifndef BUMPOLINO_NIGHT
#define BUMPOLINO_NIGHT

// 0 by day, 1 at night. The same for all materials.
half _Night;

half3 AtThisTime(half3 byDay) { return byDay * lerp(1, half3(0.2, 0.26, 0.42), _Night); }

#endif
