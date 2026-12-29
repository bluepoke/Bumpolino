// The Sea and Rivers. Turquoise and clear where it is shallow, blue where it is deep. Foam comes and goes at the shore, small
// waves catch the sun. The depth in m comes with the
// mesh, and for a River also where along and across its course a place is, so that the waves run down it.
Shader "Bumpolino/Sea"
{
    Properties
    {
        [MainColor] _BaseColor("Colour of deep Water", Color) = (0.05, 0.33, 0.55, 1)
        _ShallowColor("Colour of shallow Water", Color) = (0.25, 0.78, 0.78, 1)
        _FoamColor("Colour of the Foam", Color) = (1, 1, 1, 1)
        _SkyColor("Colour of the Sky", Color) = (0.62, 0.85, 1, 1)
        _DeepAt("Depth with the full Colour (m)", Float) = 2.6
        _WaveSteepness("Steepness of the Waves", Range(0, 0.6)) = 0.22
        _FoamDepth("Depth that the Foam reaches (m)", Float) = 0.42
        _Flow("Speed of a River (m/s), 0 for the Sea", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }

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
                half4 _ShallowColor;
                half4 _FoamColor;
                half4 _SkyColor;
                float _DeepAt;
                half _WaveSteepness;
                float _FoamDepth;
                float _Flow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 course : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float depth : TEXCOORD1;
                float2 course : TEXCOORD2;
            };

            float Hash(float2 cell)
            {
                float3 p = frac(float3(cell.xyx) * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            #include "Wetness.hlsl"

            float Noise(float2 place)
            {
                float2 cell = floor(place);
                float2 share = place - cell;
                share = share * share * (3 - 2 * share);
                return lerp(
                    lerp(Hash(cell), Hash(cell + float2(1, 0)), share.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), share.x), share.y);
            }

            // How high the small waves are, about 0 to 1.
            float Height(float2 place)
            {
                float time = _Time.y;
                return 0.6 * Noise(place * 0.45 + float2(0.1, -0.35) * time) + 0.4 * Noise(place * 1.3 + float2(-0.4, -0.5) * time);
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.depth = input.uv.x;
                output.course = input.course;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 place = input.positionWS.xz;
                // Drawn out along the course and faster in the middle, where it is deeper.
                if (_Flow > 0) place = 1.5 * float2(input.course.x, 0.55 * (input.course.y - _Flow * _Time.y));
                float height = Height(place);
                float2 slope = float2(Height(place + float2(0.3, 0)), Height(place + float2(0, 0.3))) - height;
                if (_Wetness > 0) slope += 0.12 * (SlopeOfDrops(input.positionWS.xz, 0.9) + SlopeOfDrops(input.positionWS.xz + 31.7, 1.3));
                half3 normal = normalize(half3(-slope.x, _WaveSteepness > 0 ? 0.3 / (_WaveSteepness * 4) : 1, -slope.y));
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half deep = smoothstep(0, 1, input.depth / _DeepAt);
                half3 colour = lerp(_ShallowColor.rgb, _BaseColor.rgb, deep) * (0.86 + 0.28 * height);
                half mirrored = 0.06 + 0.5 * pow(1 - saturate(dot(normal, view)), 4);
                colour = lerp(colour, lerp(_SkyColor.rgb, RainySky, _Wetness), mirrored);

                // Washes up and down the shore.
                float wash = _FoamDepth * (0.75 + 0.35 * sin(_Time.y * 0.9 + 5 * Noise(place * 0.08))) + 0.52 * _FoamDepth * (Noise(place * 1.6 + _Time.y * 0.25) - 0.5);
                half edge = 1 - smoothstep(wash * 0.45, wash, input.depth);
                half second = smoothstep(0.12, 0, abs(input.depth - wash * 2.1)) * smoothstep(0.35, 0.7, Noise(place * 0.7 - _Time.y * 0.15));
                half crests = smoothstep(0.8, 0.9, height) * (_Flow > 0 ? 0.12 : 0.35) * deep;
                half foam = saturate(max(edge, (_Flow > 0 ? 0.3 : 0.75) * second) + crests);
                colour = lerp(colour, _FoamColor.rgb, foam);

                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lit = colour * (SampleSH(half3(0, 1, 0)) + light.color * light.shadowAttenuation * saturate(light.direction.y) * 0.9);
                half sparkle = pow(saturate(dot(normal, normalize(light.direction + view))), 260) * light.shadowAttenuation;
                lit += light.color * sparkle * 0.8 * (1 - foam);

                half alpha = lerp(0.45, 0.95, saturate(input.depth / (_DeepAt * 0.75)));
                alpha = max(alpha, foam * 0.92) * smoothstep(-0.12, 0.02, input.depth);
                return half4(lit, alpha);
            }
            ENDHLSL
        }
    }
}
