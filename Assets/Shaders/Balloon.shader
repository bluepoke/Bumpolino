// The cloth of a Balloon, with the symbol of a Player Marker on all four sides, and everything that hangs below it. It can turn
// transparent, and glows at night because of its burner.
Shader "Bumpolino/Balloon"
{
    Properties
    {
        [MainColor] _BaseColor("Colour", Color) = (1, 1, 1, 1)
        _Opacity("Opacity", Range(0, 1)) = 1
        _Glow("How much it shines at night", Range(0, 1)) = 0.2

        [Header(Cloth)]
        _Stripes("Pairs of Stripes, 0 for none", Float) = 0
        _StripeStrength("Strength of the Stripes", Range(0, 1)) = 0.35

        [Header(Symbol)]
        [NoScaleOffset] _SymbolMap("Symbol", 2D) = "white" {}
        _SymbolSize("Size (m), 0 for none", Float) = 0
        _SymbolHeight("Height of its Middle (m)", Float) = 0
        _SymbolRadius("Radius of the Cloth there (m)", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            // Writes its depth, so that nothing inside it shows through.
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Night.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Opacity;
                half _Glow;
                float _Stripes;
                half _StripeStrength;
                float _SymbolSize;
                float _SymbolHeight;
                float _SymbolRadius;
            CBUFFER_END

            TEXTURE2D(_SymbolMap); SAMPLER(sampler_SymbolMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionOS = input.positionOS.xyz;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                const float quarter = HALF_PI;
                half3 colour = _BaseColor.rgb;
                // 0 where it faces backwards.
                float angle = atan2(input.positionOS.x, -input.positionOS.z);
                if (_Stripes > 0)
                {
                    float wave = sin(angle * _Stripes);
                    // Darker, so that the white symbol stands out from all of them.
                    colour *= 1 - _StripeStrength * saturate(0.5 + wave / max(fwidth(wave), 1e-3));
                }
                if (_SymbolSize > 0)
                {
                    // The nearest of four.
                    float aside = angle - quarter * round(angle / quarter);
                    float2 uv = float2(aside * _SymbolRadius, input.positionOS.y - _SymbolHeight) / _SymbolSize + 0.5;
                    // The angle jumps at the back, where the smallest version of the texture would be chosen.
                    half4 symbol = SAMPLE_TEXTURE2D_LOD(_SymbolMap, sampler_SymbolMap, uv, 0);
                    colour = lerp(colour, symbol.rgb, symbol.a * all(saturate(uv) == uv));
                }

                half3 normal = normalize(input.normalWS);
                Light sun = GetMainLight();
                // Thin cloth lets some light through.
                half lit = saturate(dot(normal, sun.direction) * 0.75 + 0.25);
                half3 light = SampleSH(normal) + sun.color * lit + _Glow * _Night;
                return half4(colour * light, _Opacity);
            }
            ENDHLSL
        }
    }
}
