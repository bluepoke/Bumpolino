// How the Spectators around the bumper car rink moves, for every pass that draws it. Each corner of the mesh says where it is in
// its person and where that person stands.
#ifndef BUMPOLINO_SPECTATORS
#define BUMPOLINO_SPECTATORS

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// As many as in Spectators.cs. The x and z of a place, how many metres around it they cheer and how much.
float4 _Cheers[4];

struct Attributes
{
    // In a person who stands at the origin and looks along the z axis.
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    half4 colour : COLOR;
    // Where the person stands and which way they face
    float4 person : TEXCOORD0;
    // Their mood, size, which arm it is or 0, and the height of the shoulders
    float4 of : TEXCOORD1;
};

float CheerOf(float3 place, float mood)
{
    float most = 0;
    for (int i = 0; i < 4; i++)
        most = max(most, _Cheers[i].w * saturate(1.4 * (1 - distance(place.xz, _Cheers[i].xy) / max(_Cheers[i].z, 0.01))));
    // Not everybody is as excited.
    return most * lerp(0.55, 1, frac(mood * 7.3));
}

void Turn(inout float2 v, float angle)
{
    float s, c;
    sincos(angle, s, c);
    v = float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

void Move(Attributes input, out float3 positionWS, out float3 normalWS)
{
    float3 place = input.positionOS.xyz;
    float3 normal = input.normalOS;
    float mood = input.of.x;
    float cheer = CheerOf(input.person.xyz, mood);

    // The arms go up to the sides and wave.
    float2 shoulder = float2(input.of.z * 0.29, input.of.w);
    float raised = input.of.z * (0.12 + 0.05 * sin(_Time.y * 1.7 + mood) + cheer * (2.6 + 0.35 * sin(_Time.y * 11 + mood)));
    if (input.of.z != 0)
    {
        place.xy -= shoulder;
        Turn(place.xy, raised);
        Turn(normal.xy, raised);
        place.xy += shoulder;
    }

    // They sway a little, and jump for joy.
    place.x += 0.035 * place.y * sin(_Time.y * 1.4 + mood);
    place.y *= 1 + 0.012 * sin(_Time.y * 2.3 + mood * 1.7);
    place.y += 0.38 * cheer * abs(sin(_Time.y * 7 + mood));

    place *= input.of.y;
    Turn(place.xz, -input.person.w);
    Turn(normal.xz, -input.person.w);
    positionWS = place + input.person.xyz;
    normalWS = normal;
}

#endif
