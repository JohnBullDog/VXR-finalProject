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
        [ToggleUI] _Rain ("Rain drops (off = plain grimy glass, e.g. inside doors)", Float) = 1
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
                half _DropOpacity, _StaticDensity, _RunningSpeed, _TrailClean, _Glint, _LightScale, _Rain;
            CBUFFER_END

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float2 Hash22(float2 p) { float n = Hash21(p); return float2(n, Hash21(p + n)); }

            // ---- running drops (sliding) ----
            static const float2 RUN_CELL = float2(0.045, 0.30);   // columns 4.5 cm wide, drops ~30 cm apart

            // stop-start slide distance. Always increasing, so a drop never moves back up or wraps around:
            // mostly fast, with short pauses.
            float Slide(float ph) { return ph - 0.15 * sin(ph * 6.2831); }

            // how far (in cells) a column's conveyor has slid; speed and phase differ per column
            float ColumnSlide(float colId, float t)
            {
                float colRand = Hash21(float2(colId, 3.1));
                float speed = (0.6 + colRand * 0.8) * _RunningSpeed;
                return Slide(t * speed * 0.35 + colRand * 10.0);
            }

            // one drop on a column's conveyor: place (conveyor coords), radius (m), vertical stretch, trail length (m)
            void RunDrop(float colId, float id, out float h, out float qd, out float r, out float stretch, out float trailLen)
            {
                h = Hash21(float2(colId, id));
                qd = id + 0.5 + (frac(h * 5.1) - 0.5) * 0.5;               // uneven spacing
                float sz = pow(frac(h * 3.9), 2.2);                         // mostly small, some medium, the odd fat one
                r = lerp(0.0025, 0.0095, sz);                               // 2.5 mm .. 9.5 mm
                stretch = lerp(0.85, 0.7, sz);                              // big drops are heavier and taller
                trailLen = lerp(0.12, 0.27, frac(h * 2.7));
            }

            // sideways meander of drop h (radius r) at world height y (metres from the column centre).
            // Kept inside the column so big drops never get clipped at its edge.
            float Wiggle(float y, float h, float r, float colW)
            {
                float w = (sin(y * 60.0 + h * 40.0) * 0.12 + (frac(h * 7.3) - 0.5) * 0.4) * colW;
                float lim = max(colW * 0.5 - r * 1.3, 0.0);
                return clamp(w, -lim, lim);
            }

            // merging: how much of a bead at world point c (radius beadR, metres) survives the sliding drops.
            // A drop that runs into the bead swallows it (the bead shrinks into the drop as their edges meet),
            // then the swept path stays clear and beads slowly re-form as the drop moves away.
            // Checks the bead's own column and the nearer neighbour, since a drop near a column edge can reach across.
            float BeadKept(float2 c, float beadR, float t)
            {
                const float2 cs = RUN_CELL;
                float cx = c.x / cs.x;
                float col0 = floor(cx);
                float kept = 1.0;
                [unroll] for (int j = 0; j < 2; j++)
                {
                    float colId = (j == 0) ? col0 : col0 + ((frac(cx) < 0.5) ? -1.0 : 1.0);
                    float q = c.y / cs.y + ColumnSlide(colId, t);
                    float sx = c.x - (colId + 0.5) * cs.x;
                    [unroll] for (int k = 0; k < 2; k++)
                    {
                        float h, qd, r, stretch, trailLen;
                        RunDrop(colId, floor(q) - k, h, qd, r, stretch, trailLen);
                        float s = (q - qd) * cs.y;                            // bead height above the drop centre
                        float reach = r + beadR;
                        float side = smoothstep(reach, reach * 0.8, abs(sx - Wiggle(c.y, h, r, cs.x)));
                        float contact = r / stretch + beadR;                  // drop's lower edge meets the bead's top
                        float gone = smoothstep(-contact, -contact * 0.5, s) * (1.0 - smoothstep(0.05, 0.3, s));
                        kept = min(kept, 1.0 - gone * side);
                    }
                }
                return kept;
            }

            // beaded drops: one per 2 cm cell, random size and lifetime. Returns coverage; grad = drop surface slope.
            float StaticDrops(float2 p, float t, out float2 grad)
            {
                const float cs = 0.020;
                float2 id = floor(p / cs);
                float2 f = frac(p / cs) - 0.5;
                float2 h = Hash22(id);
                float life = saturate(sin(t * (0.15 + h.x * 0.25) + h.y * 6.2831) * 1.6);   // appear / evaporate
                float present = step(1.0 - _StaticDensity, Hash21(id + 7.7));
                float rMax = lerp(0.08, 0.42, pow(frac(h.x * 13.7), 1.8));                  // mostly fine beads, a few big
                float2 o = (h - 0.5) * (1.0 - 2.0 * rMax);                                  // keep the bead inside its cell
                float r = rMax * life * present;
                if (r > 0.001) r *= BeadKept((id + 0.5 + o) * cs, rMax * cs, t);           // swallowed by sliding drops
                float2 v = f - o;
                float d = length(v);
                float drop = smoothstep(r, r * 0.55, d);
                grad = (r > 0.001) ? v / r : 0;
                return drop;
            }

            // running drops: each column is a conveyor of drops that keeps sliding down without ever resetting,
            // so a drop only goes away when it slides off the bottom of the glass, and new ones slide in from the top.
            // Trails stay fixed on the glass and dry up behind the drop.
            float RunningDrops(float2 p, float t, out float2 grad, out float trail)
            {
                const float2 cs = RUN_CELL;
                float colId = floor(p.x / cs.x);
                float q = p.y / cs.y + ColumnSlide(colId, t);                 // conveyor coordinate: fixed per drop
                float sx = (frac(p.x / cs.x) - 0.5) * cs.x;                   // metres from the column centre

                float drop = 0, dots = 0;
                grad = 0; trail = 0;
                // this pixel's cell carries its drop; the cell below can carry a drop whose trail reaches up here
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float h, qd, r, stretch, trailLen;
                    RunDrop(colId, floor(q) - k, h, qd, r, stretch, trailLen);
                    float dy = (q - qd) * cs.y;                               // metres above the drop centre
                    float yd = p.y - dy;                                      // drop centre height in the world

                    float2 m = float2(sx - Wiggle(yd, h, r, cs.x), dy);
                    float d = smoothstep(r, r * 0.5, length(m * float2(1.0, stretch)));
                    if (d > drop) { drop = d; grad = m / r; }

                    // trail above the drop: a clean streak with tiny droplets in it, following the path the drop took
                    float above = step(0.0, dy) * smoothstep(trailLen, 0.0, dy);
                    float wx = abs(sx - Wiggle(p.y, h, r, cs.x));
                    trail = max(trail, smoothstep(r * 0.9, r * 0.3, wx) * above);
                    float dotsY = (frac(p.y / 0.012) - 0.5) * 0.012;
                    dots = max(dots, smoothstep(0.0018, 0.0008, length(float2(wx, dotsY))) * above
                                   * step(0.35, Hash21(float2(colId, floor(p.y / 0.012)))));
                }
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

                float2 g1 = 0, g2 = 0; float trail = 0, stat = 0, run = 0;
                UNITY_BRANCH if (_Rain > 0.5)                                 // material-wide, so the whole draw skips the drops
                {
                    stat = StaticDrops(p, t, g1);
                    run = RunningDrops(p, t, g2, trail);
                }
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
