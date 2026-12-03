// A firefly: a soft glowing dot on a camera-facing quad (FireflyHint turns the quads), additive.
// Each one blinks on its own rhythm (seeded from its position), so no per-object material data is needed.
Shader "VXR/Firefly"
{
    Properties
    {
        [HDR] _Color ("Glow Color", Color) = (0.85, 1.0, 0.35, 1)
        _Intensity ("Intensity", Float) = 2.5
        _BlinkSpeed ("Blink Speed", Float) = 1.3
        _Fade ("Fade (set by script)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float blink : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _BlinkSpeed;
                half _Fade;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                // per-fly seed: each fly's quad has a slightly different scale (see FireflyHint)
                float sc = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float seed = frac(sin(sc * 9137.13) * 43758.5453);
                float t = _Time.y * _BlinkSpeed + seed * 6.2831;
                // slow swell with an occasional brighter flash
                o.blink = 0.35 + 0.65 * saturate(sin(t) * 0.5 + 0.5) + 0.6 * pow(saturate(sin(t * 0.37 + seed * 11.0)), 12.0);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 d = (i.uv - 0.5) * 2.0;
                float r2 = dot(d, d);
                half edge = saturate(1.0 - r2); edge *= edge;                  // reaches 0 inside the quad: no square
                half glow = (exp(-r2 * 14.0) * 1.6 + exp(-r2 * 3.5) * 0.35) * edge;   // hot core + soft halo
                return half4(_Color.rgb * (glow * _Intensity * i.blink * _Fade), 1);
            }
            ENDHLSL
        }
    }
}
