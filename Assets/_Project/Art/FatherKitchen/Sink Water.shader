Shader "The Visitor/Sink Water"
{
    Properties
    {
        [HideInInspector] _FloorPuddle ("Floor Puddle", Float) = 0
        _Tint ("Water Tint", Color) = (0.12, 0.25, 0.25, 0.82)
        _Reflection ("Reflection Tint", Color) = (0.58, 0.71, 0.64, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _Reflection;
                half _FloorPuddle;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 FloorPuddle(float2 uv)
            {
                float2 offset = uv * 2.0 - 1.0;
                float angle = atan2(offset.y, offset.x + 0.0001);
                float outline = 0.77 + 0.07 * sin(angle * 3.0 + 0.7)
                    + 0.07 * cos(angle * 5.0 - 0.4) + 0.025 * sin(angle * 8.0);
                float distanceToEdge = outline - length(offset);
                float coverage = smoothstep(0.0, 0.055, distanceToEdge);
                float rim = coverage * (1.0 - smoothstep(0.035, 0.11, distanceToEdge));
                float sheen = smoothstep(0.23, 0.95, 1.0 - abs(offset.x + offset.y * 0.42 - 0.28));
                half3 color = lerp(_Tint.rgb, _Reflection.rgb, 0.32 * sheen + 0.33 * rim);
                return half4(color, _Tint.a * coverage);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                if (_FloorPuddle > 0.5) return FloorPuddle(uv);

                float time = _Time.y;
                float ripple = sin(uv.y * 45.0 + 1.2 * sin(uv.x * 8.0 - time * .55) - time * .85);
                float glint = smoothstep(.83, 1.0, ripple);
                float reflection = smoothstep(.12, .82, 1.0 - abs(uv.x - .63) * 2.0);
                float shade = sin(dot(uv, float2(12.0, 16.0)) + time * .37);
                half3 color = _Tint.rgb * (.92 + shade * .08);
                color = lerp(color, _Reflection.rgb, reflection * (.08 + glint * .20));
                return half4(color, _Tint.a);
            }
            ENDHLSL
        }
    }
}
