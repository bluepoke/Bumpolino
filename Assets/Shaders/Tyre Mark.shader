// Rubber on the road and ruts in the grass, with the tread of the tyre. Only changes the colour of what is below, so
// that light and shadows stay as they are. In sand and gravel a rut can be a furrow, which is lit like one.
Shader "Bumpolino/Tyre Mark"
{
    Properties
    {
        [NoScaleOffset] _Tread("Tread, dark where it presses", 2D) = "black" {}
        [NoScaleOffset] _Earth("Earth in the Ruts", 2D) = "white" {}
        _TreadLength("Length of the Tread (m)", Float) = 0.9
        _EarthSize("Size of the Earth (m)", Float) = 1.5
        _Rubber("What Rubber leaves of the Road", Color) = (0.28, 0.28, 0.3, 1)
        _Rut("What a Rut makes of the Grass, half is unchanged", Color) = (0.62, 0.3, 0.45, 1)
        _Furrow("Depth of Furrows (m), 0 for flat Ruts", Range(0, 0.2)) = 0
        _Crumbs("How rough Furrows are", Range(0, 1)) = 0.3
        _FadingPieces("Oldest Pieces that fade out", Float) = 1500
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-100" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Darken"
            Tags { "LightMode" = "UniversalForward" }
            // Twice the product, so that earth can be redder than the grass.
            Blend DstColor SrcColor
            ZWrite Off
            Cull Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Rubber;
                half4 _Rut;
                float _FadingPieces;
                float _TreadLength;
                float _EarthSize;
                float _Oldest;
                half _Furrow;
                half _Crumbs;
            CBUFFER_END

            TEXTURE2D(_Tread); SAMPLER(sampler_Tread);
            TEXTURE2D(_Earth); SAMPLER(sampler_Earth);

            struct Attributes
            {
                float4 positionOS : POSITION;
                // Across from 0 to 1, strength, 1 for a rut, number of the piece.
                float4 mark : TEXCOORD0;
                float along : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 mark : TEXCOORD0;
                float3 place : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                float age = saturate((input.mark.w - _Oldest) / _FadingPieces);
                output.mark = float3(input.mark.x, input.mark.y * age, input.mark.z);
                output.place = float3(input.positionOS.xz, input.along);
                return output;
            }

            float Hash(float2 cell)
            {
                float3 p = frac(float3(cell.xyx) * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float2 place)
            {
                float2 cell = floor(place);
                float2 share = smoothstep(0, 1, place - cell);
                return lerp(
                    lerp(Hash(cell), Hash(cell + float2(1, 0)), share.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), share.x), share.y);
            }

            // Low in the middle and with a bank on either side, from -1 to about 0.5.
            float Profile(float across)
            {
                float side = abs(across);
                return 0.5 * smoothstep(0.35, 0.72, side) * smoothstep(1, 0.76, side) - smoothstep(0.62, 0.1, side);
            }

            // How much brighter or darker the sides of a furrow are than level ground.
            half3 Furrow(Varyings input)
            {
                float2 place = input.place.xy;
                float crumbs = Noise(place * 7) + 0.5 * Noise(place * 17) - 0.75;
                float across = input.mark.x * 2 - 1 + crumbs * _Crumbs * 0.5;
                float slope = (Profile(across + 0.04) - Profile(across - 0.04)) / 0.08;

                // Which way across the furrow leads on the ground.
                float2 right = ddx(place);
                float2 up = ddy(place);
                float2 change = float2(ddx(input.mark.x), ddy(input.mark.x)) * 2;
                float2 sideways = (change.x * float2(up.y, -up.x) + change.y * float2(-right.y, right.x)) / (right.x * up.y - right.y * up.x + 1e-7);

                float2 rough = float2(Noise(place * 11 + 0.4) - Noise(place * 11 - 0.4), Noise(place * 13 + 7.3) - Noise(place * 13 + 6.5)) * _Crumbs * 0.9;
                float3 normal = normalize(float3(-sideways * slope * _Furrow - rough, 1).xzy);
                float3 light = _MainLightPosition.xyz;
                half lit = max(0, dot(normal, light)) / max(0.2, light.y);
                // The sky lights the shady side too.
                half brightness = lerp(1, lit, 0.55) * lerp(1, 0.93, saturate(-Profile(across)));
                return _Rut.rgb * clamp(brightness, 0.66, 1.4);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // Soft at the sides, and patchy like the ground that takes the mark.
                half edge = 1 - abs(input.mark.x * 2 - 1);
                half strength = input.mark.y * smoothstep(0, 0.3, edge) * lerp(0.7, 1, Noise(input.place.xy * 4));

                float2 uv = float2(input.place.z / _TreadLength, lerp(0.12, 0.86, input.mark.x));
                half pressed = smoothstep(0.65, 0.3, SAMPLE_TEXTURE2D(_Tread, sampler_Tread, uv).r);

                // Whoever slides smears the tread, in soft ground it stays.
                half rubber = strength * lerp(0.55, 1, pressed);
                half3 average = SAMPLE_TEXTURE2D_LOD(_Earth, sampler_Earth, 0.5, 16).rgb;
                half3 earth = SAMPLE_TEXTURE2D(_Earth, sampler_Earth, input.place.xy / _EarthSize).rgb / max(average, 0.01);
                half3 rut = _Rut.rgb * earth * lerp(1, 0.6, pressed);
                if (_Furrow > 0)
                {
                    rut = Furrow(input);
                    strength = input.mark.y * smoothstep(0, 0.12, edge);
                }

                half3 change = input.mark.z > 0.5 ? lerp(0.5, rut, saturate(strength)) : lerp(0.5, _Rubber.rgb * 0.5, saturate(rubber));
                return half4(change, 1);
            }
            ENDHLSL
        }
    }
}
