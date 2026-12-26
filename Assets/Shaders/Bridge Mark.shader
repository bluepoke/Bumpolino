// Shows nothing. Marks where a bridge is the foremost thing on the screen, for the silhouettes of what is behind it.
Shader "Bumpolino/Bridge Mark"
{
    SubShader
    {
        // After everything solid, so that a Vehicle on the bridge keeps its part of the screen unmarked.
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+40" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Stencil { Ref 1 WriteMask 1 Pass Replace }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vertex(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }

            half4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
