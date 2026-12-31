// What the land and the road look like, for every shader that draws some. It needs URP's Lighting.hlsl and the
// material's values before it.
#ifndef BUMPOLINO_GROUND_SURFACE
#define BUMPOLINO_GROUND_SURFACE

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
};

float Hash(float2 cell)
{
    // Otherwise the same corner of two squares can differ in the last digit, and a hard edge shows between them.
    precise float3 p = frac(float3(cell.xyx) * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

#include "Wetness.hlsl"

// To compute the noise takes most of the time of a picture. Below High it is read from a texture instead, which looks a
// little different in detail. Graphics Levels says which. Red is the fractal noise, green the plain one.
half _ReadsNoise;
TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
static const float UnitsOfNoiseMap = 32;

// Smooth random values between 0 and 1, one per unit.
float Noise(float2 place)
{
    UNITY_BRANCH if (_ReadsNoise > 0) return SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, place / UnitsOfNoiseMap).g;
    float2 cell = floor(place);
    float2 share = place - cell;
    share = share * share * share * (share * (share * 6 - 15) + 10);
    return lerp(
        lerp(Hash(cell), Hash(cell + float2(1, 0)), share.x),
        lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), share.x), share.y);
}

// Large shapes with ever smaller ones on top. Turned each time, so that no grid shows.
float FractalNoise(float2 place)
{
    UNITY_BRANCH if (_ReadsNoise > 0) return SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, place / UnitsOfNoiseMap).r;
    const float2x2 turn = float2x2(0.8, 0.6, -0.6, 0.8);
    float sum = 0;
    float weight = 0.5;
    for (int i = 0; i < 5; i++)
    {
        sum += weight * Noise(place);
        place = mul(turn, place) * 2.03 + 17.1;
        weight *= 0.5;
    }
    return sum / 0.96875;
}

// The texture around its own average, so that it brings structure but no colour of its own.
half3 Structure(float2 uv)
{
    half3 average = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, 0.5, 16).rgb;
    return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb / max(average, 0.01);
}

half2 Bump(float2 uv)
{
    return UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv)).xy;
}

// Which way rocks with rough faces rise.
half2 SlopeOfRocks(float2 place)
{
    const float apart = 0.15;
    const float height = 0.9;
    float here = FractalNoise(place / 1.8);
    float right = FractalNoise((place + float2(apart, 0)) / 1.8);
    float ahead = FractalNoise((place + float2(0, apart)) / 1.8);
    return float2(right - here, ahead - here) * height / apart;
}

Varyings Vertex(Attributes input)
{
    Varyings output;
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return output;
}

// A film of water that mirrors the cloudy sky, thicker in some places than in others.
half3 Shining(half3 colour, Varyings input, half3 normal, half3 view)
{
    float2 place = input.positionWS.xz;
    float2 drops = SlopeOfRain(place, 0.8);
    half film = _ShineInRain * _Wetness * lerp(0.15, 1, smoothstep(0.32, 0.68, FractalNoise(place / 5 + 9.1))) * smoothstep(0.7, 0.9, normal.y);
    // As if all of it was level. The normals of the road have a step where its slope changes, and so would the mirrored sky.
    half3 level = normalize(half3(-drops.x * 0.35, 1, -drops.y * 0.35));
    half3 mirrored = reflect(-view, level);
    // Noise bends the clouds and frays them, otherwise they would look like rows of rectangles.
    float2 above = mirrored.xz / max(mirrored.y, 0.2) * 3 + place * 0.05;
    above += 0.5 * float2(Noise(above * 1.3 + 4.7), Noise(above * 1.3 + 23.1));
    half clouds = smoothstep(0.36, 0.68, FractalNoise(above));
    half glancing = pow(1 - saturate(dot(level, view)), 4);
    return lerp(colour, lerp(RainySky, RainyClouds, clouds), film * saturate(0.1 + 0.22 * clouds + 0.7 * glancing));
}

// What the ground looks like in the light.
half3 LitGround(Varyings input)
{
    half3 normal = normalize(input.normalWS);

    // From the side that the surface faces most, so that walls are not smeared.
    half3 facing = abs(normal);
    bool isWall = max(facing.x, facing.z) > facing.y;
    float2 place = !isWall ? input.positionWS.xz : facing.x > facing.z ? input.positionWS.zy : input.positionWS.xy;

    // The same texture a second time, turned and in another size. Noise decides where which one shows.
    // Not for a pattern such as paving, which lies in rows.
    float2 uv = place / _TextureSize;
    float2 otherUv = mul(float2x2(0.36, 0.93, -0.93, 0.36), uv) * 0.73 + 0.37;
    half mix = _Mixing * smoothstep(0.35, 0.65, FractalNoise(place / (_TextureSize * 0.8)));
    half3 structure = lerp(Structure(uv), Structure(otherUv), mix);

    // And a third time far larger, because from high above the fine structure melts into one colour.
    structure *= lerp(1, Structure(otherUv * 0.17), 0.6 * _Mixing);

    half patches = FractalNoise(place / _PatchSize + 5.3);
    half3 colour = lerp(_BaseColor.rgb, _PatchColor.rgb, smoothstep(0.3, 0.7, patches) * _PatchStrength);
    colour *= lerp(1, structure, _TextureStrength);

    // Bare rock, first where it is steep, and snow high up where it is not. Noise frays the edges.
    half2 crags = 0;
    if (_Rocks > 0)
    {
        half fray = FractalNoise(place / 6 + 2.7) - 0.5;
        half rock = smoothstep(0, 0.07, fray + 0.5 + (1 - facing.y) * 3 - (1 - 0.8 * _Rocks));
        half cracks = smoothstep(0, 0.035, abs(FractalNoise(place / 4 + 31.7) - 0.5));
        half3 stone = _RockColor.rgb * lerp(1, structure, 0.15) * lerp(0.72, 1.18, FractalNoise(place / 2.5 + 11.1)) * lerp(0.7, 1, cracks);
        colour = lerp(colour, stone, rock);
        half snow = smoothstep(0, 1, input.positionWS.y - _SnowFrom + fray * 26) * smoothstep(0.62, 0.8, facing.y + fray * 0.3);
        colour = lerp(colour, _SnowColor.rgb * lerp(0.86, 1.08, FractalNoise(place / 3 + 7.9)), snow);
        crags = SlopeOfRocks(place) * rock * (1 - 0.8 * snow);
    }

    if (!isWall)
    {
        half2 bump = lerp(Bump(uv), Bump(otherUv), mix) * _BumpStrength;
        normal = normalize(normal + half3(bump.x - crags.x, 0, bump.y - crags.y));
    }

    // Wet ground is darker.
    colour *= 1 - _Wetness * lerp(0.14, 0.34, _ShineInRain);

    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.positionCS = input.positionCS;
    inputData.normalWS = normal;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    inputData.bakedGI = SampleSH(normal);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.shadowMask = 1;

    SurfaceData surface = (SurfaceData)0;
    surface.albedo = saturate(colour);
    surface.smoothness = _Smoothness;
    surface.occlusion = 1;
    surface.alpha = 1;
    surface.normalTS = half3(0, 0, 1);
    half3 lit = UniversalFragmentBlinnPhong(inputData, surface).rgb;
    return _Wetness > 0 ? Shining(lit, input, normalize(input.normalWS), inputData.viewDirectionWS) : lit;
}

#endif
