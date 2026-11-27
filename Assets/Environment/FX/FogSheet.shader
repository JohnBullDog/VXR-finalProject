// Layered outdoor fog: a large vertical sheet of drifting mist. Base colour is the moonlit mist; realtime lights
// (the truck's headlight) add glow inside their range/cone regardless of direction. Edges fade at the ground, the top,
// the sheet's ends and close to the camera, so the sheets never show hard lines. Quest / single-pass-instanced safe.
Shader "VXR/FogSheet"
{
    Properties
    {
        _NoiseTex ("Noise (R)", 2D) = "gray" {}
        _Color ("Mist colour (a = max opacity)", Color) = (0.13, 0.15, 0.19, 0.42)
        _NoiseScale ("Noise scale (world metres per tile)", Float) = 9
        _ScrollSpeed ("Drift (m/s, xy)", Vector) = (0.35, 0.05, 0, 0)
        _NoiseContrast ("Noise contrast", Range(0, 1)) = 0.55
        _LightScale ("Realtime light glow", Float) = 0.25
        _BottomFade ("Ground fade height (m)", Float) = 0.9
        _TopFade ("Top fade (m)", Float) = 6
        _SideFade ("End fade (m)", Float) = 6
        _NearFade ("Camera fade (start, end m)", Vector) = (0.6, 2.5, 0, 0)
        _SheetSize ("Sheet size (m, set by tool)", Vector) = (50, 18, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;          // 0..1 across the sheet
                float3 positionWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _Color;
                float _NoiseScale;
                float4 _ScrollSpeed;
                half _NoiseContrast;
                half _LightScale;
                float _BottomFade, _TopFade, _SideFade;
                float4 _NearFade;
                float4 _SheetSize;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // drifting two-octave noise in sheet space (metres)
                float2 m = i.uv * _SheetSize.xy;
                float2 drift = _ScrollSpeed.xy * _Time.y;
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, (m + drift) / _NoiseScale).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, (m * 2.3 - drift * 0.6) / _NoiseScale).r;
                half n = lerp(1.0h, n1 * 0.65h + n2 * 0.35h, _NoiseContrast) * 1.15h;

                // soft edges: ground, top, ends of the sheet, and near the camera
                half fade = saturate(m.y / _BottomFade)
                          * saturate((_SheetSize.y - m.y) / _TopFade)
                          * saturate(m.x / _SideFade) * saturate((_SheetSize.x - m.x) / _SideFade);
                float camDist = distance(GetCameraPositionWS(), i.positionWS);
                fade *= saturate((camDist - _NearFade.x) / max(0.01, _NearFade.y - _NearFade.x));

                half alpha = saturate(_Color.a * n * fade);

                // headlight glow inside the fog
                half3 glow = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                uint lightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                InputData inputData = (InputData)0;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.positionWS = i.positionWS;
                #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    glow += l.color * l.distanceAttenuation;
                LIGHT_LOOP_END
                #endif

                half3 col = _Color.rgb + glow * _LightScale * n;
                col = MixFog(col, i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
