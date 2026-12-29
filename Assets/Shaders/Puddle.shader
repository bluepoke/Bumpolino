// Water on the road. Shows the mirror image that Puddle Surfaces takes from below, and the sky with clouds where
// that is empty. Waves that run out in rings and a light breeze bend both.
Shader "Bumpolino/Puddle"
{
    Properties
    {
        [MainColor] _BaseColor("Colour of the Water", Color) = (0.1, 0.27, 0.38, 1)
        _SkyColor("Colour of the Sky", Color) = (0.42, 0.72, 0.95, 1)
        _CloudColor("Colour of the Clouds", Color) = (1, 1, 1, 1)
        _Reflectance("Share that is mirrored", Range(0, 1)) = 0.75
        _Breeze("Strength of the Breeze", Range(0, 0.02)) = 0.003
        _WaveHeight("Height of the Waves", Range(0, 1)) = 0.16
        _Bend("How far Waves bend the Mirror Image", Range(0, 0.5)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SkyColor;
                half4 _CloudColor;
                half _Reflectance;
                half _Breeze;
                half _WaveHeight;
                half _Bend;
            CBUFFER_END

            TEXTURE2D(_Mirror);
            float4x4 _MirrorMatrix;
            float _HasMirror;

            // x and z of the place, seconds since then, strength
            float4 _PuddleWaves[64];
            int _PuddleWaveCount;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half share : TEXCOORD2;
            };

            float Hash(float2 cell)
            {
                float3 p = frac(float3(cell.xyx) * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            #include "Wetness.hlsl"
            #include "Night.hlsl"

            float Noise(float2 place)
            {
                float2 cell = floor(place);
                float2 share = place - cell;
                share = share * share * (3 - 2 * share);
                return lerp(
                    lerp(Hash(cell), Hash(cell + float2(1, 0)), share.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), share.x), share.y);
            }

            // How steep small waves are that run into one direction.
            float2 Ripple(float2 place, float2 direction, float speed)
            {
                return direction * cos(dot(place, direction) + _Time.y * speed);
            }

            // How steep the water is towards x and z.
            float2 Slope(float2 place)
            {
                // Noise bends the crests, so that no pattern shows.
                float2 bent = place + 0.8 * Noise(place * 0.9 + _Time.y * 0.2);
                float2 slope = _Breeze * (Ripple(bent, float2(2.1, 1.3), 1.7) + Ripple(bent, float2(-1.4, 3.1), 2.3) + Ripple(bent, float2(4.3, -2.2), 3.1));
                for (int i = 0; i < _PuddleWaveCount; i++)
                {
                    float4 wave = _PuddleWaves[i];
                    float2 away = place - wave.xy;
                    float distance = length(away);
                    float beyondCrest = distance - 0.25 - wave.z * 1.5;
                    float height = wave.w * _WaveHeight * exp(-1.1 * wave.z) * exp(-beyondCrest * beyondCrest * 9);
                    slope += away / max(distance, 0.05) * height * sin(beyondCrest * 14);
                }
                if (_Wetness > 0) slope += 0.5 * (SlopeOfDrops(place, 0.7) + SlopeOfDrops(place + 31.7, 1.1));
                return slope;
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.share = input.uv.x;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 slope = Slope(input.positionWS.xz);
                half3 normal = normalize(normalize(input.normalWS) - half3(slope.x, 0, slope.y));
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 mirrored = reflect(-view, normal);

                float2 above = mirrored.xz / max(mirrored.y, 0.2) * 7;
                half clouds = smoothstep(0.4, 0.8, Noise(above) * 0.75 + Noise(above * 2.3 + 7) * 0.25);
                half3 image = lerp(lerp(_SkyColor.rgb, RainySky, _Wetness), _CloudColor.rgb, clouds * lerp(0.8, 0.35, _Wetness));
                image = AtThisTime(image);

                float4 place = mul(_MirrorMatrix, float4(input.positionWS - float3(slope.x, 0, slope.y) * _Bend * 10, 1));
                half4 things = SAMPLE_TEXTURE2D(_Mirror, sampler_LinearClamp, place.xy / place.w * 0.5 + 0.5);
                image = lerp(image, things.rgb, things.a * _HasMirror);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half glancing = pow(1 - saturate(dot(normal, view)), 5);
                half3 colour = lerp(AtThisTime(_BaseColor.rgb), image, lerp(_Reflectance, 1, glancing));
                colour *= lerp(0.7, 1, sun.shadowAttenuation);
                colour += sun.color * sun.shadowAttenuation * pow(saturate(dot(normal, normalize(sun.direction + view))), 350) * 1.5;
                // The sides of the rings that face the sun are brighter.
                colour *= 1 - clamp(dot(slope, normalize(sun.direction.xz)) * 5, -0.7, 0.45);

                return half4(colour, _BaseColor.a * smoothstep(1, 0.93, input.share));
            }
            ENDHLSL
        }
    }
}
