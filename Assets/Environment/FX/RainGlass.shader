// Rain on a dirty window, fully procedural (no video, loops forever).
//  - beaded drops that sit on the glass and slowly appear / evaporate
//  - running drops that slide down in stop-start bursts, leaving a trail of tiny droplets
//  - running drops wipe clean streaks through the grime
//  - drops glint when a realtime light (the truck's headlight) is on them
// Drops are sized in world metres, projected onto the glass plane, so every window looks the same.
// Transparent, no shadow caster (the car light passes through). Quest / single-pass-instanced safe.
Shader "VXR/RainGlass"
{
    Properties
    {
        _BaseMap ("Grime (RGB film, A opacity)", 2D) = "white" {}
        _BaseColor ("Grime tint", Color) = (1, 1, 1, 1)
        _Ambient ("Ambient light on the glass", Color) = (0.035, 0.04, 0.05, 1)
        _DropTint ("Drop tint", Color) = (0.55, 0.62, 0.7, 1)
        _DropOpacity ("Drop opacity", Range(0, 1)) = 0.35
        _StaticDensity ("Beaded drops amount", Range(0, 1)) = 0.6
        _RunningSpeed ("Running drop speed", Float) = 1.0
        _TrailClean ("Trails wipe grime", Range(0, 1)) = 0.75
        _Glint ("Glint strength", Float) = 2.5
        _LightScale ("Light on grime", Float) = 0.35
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor, _Ambient, _DropTint;
                half _DropOpacity, _StaticDensity, _RunningSpeed, _TrailClean, _Glint, _LightScale;
            CBUFFER_END

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float2 Hash22(float2 p) { float n = Hash21(p); return float2(n, Hash21(p + n)); }

            // beaded drops: one per 2 cm cell, random size and lifetime. Returns coverage; grad = drop surface slope.
            float StaticDrops(float2 p, float t, out float2 grad)
            {
                const float cs = 0.020;
                float2 id = floor(p / cs);
                float2 f = frac(p / cs) - 0.5;
                float2 h = Hash22(id);
                float2 o = (h - 0.5) * 0.6;
                float life = saturate(sin(t * (0.15 + h.x * 0.25) + h.y * 6.2831) * 1.6);   // appear / evaporate
                float present = step(1.0 - _StaticDensity, Hash21(id + 7.7));
                float r = lerp(0.12, 0.36, frac(h.x * 13.7)) * life * present;
                float2 v = f - o;
                float d = length(v);
                float drop = smoothstep(r, r * 0.55, d);
                grad = (r > 0.001) ? v / r : 0;
                return drop;
            }

            // running drops: columns 4.5 cm wide, cells 30 cm tall; each slides down in bursts and leaves a trail
            float RunningDrops(float2 p, float t, out float2 grad, out float trail)
            {
                const float2 cs = float2(0.045, 0.30);
                float colId = floor(p.x / cs.x);
                float colRand = Hash21(float2(colId, 3.1));
                p.y += colRand * cs.y * 3.0;                                  // de-sync columns
                float2 id = float2(colId, floor(p.y / cs.y));
                float2 st = frac(p / cs) - 0.5;                               // -0.5..0.5 in the cell
                float h = Hash21(id);
                float speed = (0.6 + h * 0.8) * _RunningSpeed;
                float ph = t * speed * 0.35 + h * 10.0;
                // stop-start motion: mostly fast, with pauses
                float y = frac(ph);
                y = y + 0.12 * sin(y * 6.2831 * 2.0);
                float dropY = 0.45 - y * 0.9;                                 // top -> bottom of the cell
                float wiggle = sin(dropY * 18.0 + h * 40.0) * 0.12 + (frac(h * 7.3) - 0.5) * 0.4;
                float2 m = (st - float2(wiggle, dropY)) * cs;                 // metres from the drop centre
                float r = lerp(0.004, 0.0072, frac(h * 3.9));
                float d = length(m * float2(1.0, 0.8));
                float drop = smoothstep(r, r * 0.5, d);
                grad = m / r;

                // trail above the drop: a clean streak with tiny droplets in it
                float above = step(dropY, st.y) * smoothstep(0.5, dropY, st.y);
                float wx = abs((st.x - wiggle) * cs.x);
                float streak = smoothstep(r * 0.9, r * 0.3, wx) * above;
                float2 tc = float2((st.x - wiggle) * cs.x, st.y * cs.y);
                float dotsY = frac(tc.y / 0.012) - 0.5;
                float dots = smoothstep(0.0018, 0.0008, length(float2(tc.x, dotsY * 0.012))) * above
                           * step(0.35, Hash21(float2(colId, floor(tc.y / 0.012))));
                trail = streak;
                return saturate(drop + dots * 0.8);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                if (dot(n, V) < 0) n = -n;                                    // light the side we're looking at

                // project onto the glass plane (windows are vertical): metres along the wall, metres up
                bool xWall = abs(n.x) >= abs(n.z);
                float2 p = xWall ? i.positionWS.zy : i.positionWS.xy;
                float3 t1 = xWall ? float3(0, 0, 1) : float3(1, 0, 0);
                float3 t2 = float3(0, 1, 0);
                float t = _Time.y;

                float2 g1, g2; float trail;
                float stat = StaticDrops(p, t, g1);
                float run = RunningDrops(p, t, g2, trail);
                float wet = saturate(stat + run);
                float2 grad = g1 * stat + g2 * run;
                float3 dropN = normalize(n + (t1 * grad.x + t2 * grad.y) * 0.9);

                // lighting: faint ambient + realtime lights (headlight, flicker)
                half3 diffuse = _Ambient.rgb;
                half3 glint = 0;
                #if defined(_ADDITIONAL_LIGHTS) || defined(_ADDITIONAL_LIGHTS_VERTEX)
                uint lightCount = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                InputData inputData = (InputData)0;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.positionWS = i.positionWS;
                #endif
                LIGHT_LOOP_BEGIN(lightCount)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    half3 lc = l.color * l.distanceAttenuation;
                    diffuse += lc * _LightScale * (0.35 + 0.65 * abs(dot(n, l.direction)));   // thin film: lit from either side
                    float3 H = normalize(l.direction + V);
                    glint += lc * pow(saturate(dot(dropN, H)), 80.0);
                LIGHT_LOOP_END
                #endif

                half4 grime = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                half clean = trail * _TrailClean;
                half grimeA = grime.a * (1.0 - clean);

                half3 grimeCol = grime.rgb * diffuse;
                // drop body: darker centre, bright rim catching light, plus specular glints
                half rim = saturate(length(grad));
                half3 dropCol = _DropTint.rgb * diffuse * (0.4 + 0.9 * rim) + glint * _Glint;
                half dropA = wet * _DropOpacity;

                half3 col = lerp(grimeCol, dropCol, saturate(dropA / max(grimeA + dropA, 1e-3)));
                half alpha = saturate(grimeA + dropA + saturate(max(glint.r, max(glint.g, glint.b)) * _Glint * wet) * 0.5);
                col = MixFog(col, i.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
