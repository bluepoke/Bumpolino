// How surfaces with a texture laid on from all sides are lit, for every shader that draws some. It needs URP's Lighting.hlsl
// and the material's values before it.
#ifndef BUMPOLINO_TEXTURED_SURFACE
#define BUMPOLINO_TEXTURED_SURFACE

// 0 when it is dry, 1 in the rain. Weather Look sets it for all materials.
half _Wetness;

TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 place : TEXCOORD1;
    half3 normalOS : TEXCOORD2;
};

Varyings Vertex(Attributes input)
{
    Varyings output;
    output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    // In metres, so that stretched objects do not stretch the texture.
    float4x4 toWorld = GetObjectToWorldMatrix();
    float3 scale = float3(length(toWorld._m00_m10_m20), length(toWorld._m01_m11_m21), length(toWorld._m02_m12_m22));
    output.place = input.positionOS.xyz * scale / _TextureSize;
    output.normalOS = input.normalOS;
    return output;
}

half3 Texture(float2 uv) { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb; }

half2 Bump(float2 uv) { return UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv)).xy; }

half3 LitColour(Varyings input)
{
    half3 normal = normalize(input.normalOS);
    float3 place = input.place;

    // Each side gets the texture from the direction it faces, round shapes a little of several.
    half3 share = pow(abs(normal), 6);
    share /= share.x + share.y + share.z;

    // Around its own average, so that the texture brings no colour of its own.
    half3 average = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, 0.5, 16).rgb;
    half3 structure = Texture(place.zy) * share.x + Texture(place.xz) * share.y + Texture(place.xy) * share.z;
    half3 colour = _BaseColor.rgb * lerp(1, structure / max(average, 0.01), _TextureStrength);

    half2 x = Bump(place.zy) * share.x;
    half2 y = Bump(place.xz) * share.y;
    half2 z = Bump(place.xy) * share.z;
    normal += half3(y.x + z.x, x.y + z.y, x.x + y.y) * _BumpStrength;
    half3 normalWS = TransformObjectToWorldNormal(normal);

    // Rain makes whatever lies open to it darker and shiny.
    half wet = _Wetness * saturate(normalWS.y);

    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.positionCS = input.positionCS;
    inputData.normalWS = normalWS;
    inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    inputData.bakedGI = SampleSH(normalWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.shadowMask = 1;

    SurfaceData surface = (SurfaceData)0;
    surface.albedo = saturate(colour) * (1 - 0.22 * wet);
    surface.specular = max(_Highlight, 0.35 * wet);
    surface.smoothness = lerp(_Smoothness, 0.75, wet);
    surface.occlusion = 1;
    surface.alpha = 1;
    surface.normalTS = half3(0, 0, 1);
    return UniversalFragmentBlinnPhong(inputData, surface).rgb;
}

#endif
