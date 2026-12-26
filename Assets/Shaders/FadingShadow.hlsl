// The shadow of something that turns transparent. It needs URP's Shadows.hlsl and the material's _Opacity before it.
#ifndef BUMPOLINO_FADING_SHADOW
#define BUMPOLINO_FADING_SHADOW

float3 _LightDirection;
float3 _LightPosition;

float4 Vertex(Attributes input) : SV_POSITION
{
    float3 position = TransformObjectToWorld(input.positionOS.xyz);
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 light = normalize(_LightPosition - position);
    #else
        float3 light = _LightDirection;
    #endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, TransformObjectToWorldNormal(input.normalOS), light)));
}

half4 Fragment(float4 position : SV_POSITION) : SV_Target
{
    // Leaves out a share of the points, which the soft shadow blurs.
    float2 cell = floor(fmod(position.xy, 4));
    float2 large = floor(cell / 2);
    float2 rest = cell - 2 * large;
    float order = 4 * (2 * abs(rest.x - rest.y) + rest.y) + 2 * abs(large.x - large.y) + large.y;
    clip(_Opacity - (order + 0.5) / 16);
    return 0;
}

#endif
