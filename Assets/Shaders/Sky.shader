// The sky of the Chase View: clouds and far hills in haze, in which the edge of the land gets lost. Everything is painted in
// shades of the single colour that is behind the scene in the current Weather, so that it suits every Track.
Shader "Bumpolino/Sky"
{
    Properties
    {
        _HazeStrength("How much brighter the Haze is", Range(0, 1)) = 0.45
        _Deepness("How much deeper the Colour is high up", Range(0, 1)) = 0.5
        _HillColor("Colour that the Hills are tinted with", Color) = (0.3, 0.48, 0.55, 1)
        _HillHeight("Height of the Hills (Degrees)", Range(0, 12)) = 4.5
        _Clouds("How much of the Sky is cloudy", Range(0, 1)) = 0.45
        _Stars("How many Stars there are at Night", Range(0, 0.02)) = 0.004
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Night.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _HillColor;
                half _HazeStrength;
                half _Deepness;
                float _HillHeight;
                half _Clouds;
                half _Stars;
            CBUFFER_END

            // What is behind everything in the Shared Zoom.
            half4 _Distance;
            float _Wetness;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }

            float Random(float2 place)
            {
                place = frac(place * float2(123.34, 456.21));
                place += dot(place, place + 45.32);
                return frac(place.x * place.y);
            }

            float Noise(float2 place)
            {
                float2 cell = floor(place);
                float2 within = frac(place);
                within = within * within * (3 - 2 * within);
                return lerp(lerp(Random(cell), Random(cell + float2(1, 0)), within.x), lerp(Random(cell + float2(0, 1)), Random(cell + 1), within.x), within.y);
            }

            float Puffs(float2 place)
            {
                return Noise(place) * 0.55 + Noise(place * 2.1 + 7.3) * 0.28 + Noise(place * 4.3 + 1.7) * 0.17;
            }

            // Waves that fit around the whole circle. From 0 to 1.
            float Ridge(float around, float4 waves, float4 shifts)
            {
                return 0.5 + 0.5 * dot(sin(around * waves + shifts), float4(0.4, 0.3, 0.2, 0.1));
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                half3 distance = _Distance.rgb;
                half brightness = dot(distance, half3(0.3, 0.5, 0.2));
                half3 haze = distance + (1 - distance) * _HazeStrength * brightness;
                half3 high = distance * lerp(1, half3(0.5, 0.74, 0.96), _Deepness * (1 - _Wetness));
                half3 colour = lerp(haze, high, pow(saturate(direction.y * 1.6), 0.6));

                // Drift slowly, and get lost in the haze.
                float2 above = direction.xz / max(0.08, direction.y + 0.12) * 1.3;
                float cover = lerp(_Clouds, 0.9, _Wetness);
                half cloud = smoothstep(1 - cover, 1.28 - cover, Puffs(above + _Time.y * float2(0.012, 0.005)));
                half3 cloudColour = lerp(distance + (1 - distance) * 0.85 * brightness, distance * 0.82, _Wetness);
                colour = lerp(colour, cloudColour, cloud * 0.85 * smoothstep(0.05, 0.3, direction.y));

                float2 cell = floor(direction.xz / (1 + abs(direction.y)) * 260);
                half star = step(1 - _Stars, Random(cell + 3.1)) * smoothstep(0.08, 0.35, direction.y) * (1 - cloud);
                colour += star * _Night * (0.25 + 0.5 * Random(cell));

                float around = atan2(direction.x, direction.z);
                float degrees = asin(direction.y) * 57.2958;
                float soft = max(fwidth(degrees), 0.02);
                float far = (0.45 + 0.55 * Ridge(around, float4(3, 7, 13, 29), float4(0.3, 1.9, 4.1, 2.2))) * _HillHeight;
                float near = (0.15 + 0.5 * Ridge(around, float4(4, 9, 17, 37), float4(2.6, 0.4, 5.2, 1.1))) * _HillHeight;
                half3 hills = _HillColor.rgb * brightness * 1.1;
                // Their feet are in the haze.
                half foot = smoothstep(-1.5, 3, degrees);
                colour = lerp(colour, lerp(haze, hills, 0.3 * foot + 0.05), smoothstep(-soft, soft, far - degrees));
                colour = lerp(colour, lerp(haze, hills, 0.5 * foot + 0.05), smoothstep(-soft, soft, near - degrees));
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
