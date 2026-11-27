using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace VXR.EditorTools
{
    /// <summary>
    /// Quest-friendly atmosphere: dark distance fog, dust falling from the ceiling, and a few low fog wisps.
    /// Particles use a lit material, so they are only visible where there is light (lamps, the table spot,
    /// the flicker and the passing car light) and stay invisible in the dark parts of the hall.
    /// Menu: VXR > Set Up Fog And Dust (also run automatically by VXR > Set Up Baked Lighting).
    /// </summary>
    public static class HallwayAtmosphere
    {
        const string ScenePath = "Assets/Scenes/Hallway.unity";
        const string FxDir = "Assets/Environment/FX/";

        // Fog: exp-squared, near black so distant parts of the hall fade into darkness
        static readonly Color FogColor = new Color(0.012f, 0.014f, 0.018f);
        const float FogDensity = 0.04f;   // thin enough that the street's buildings read faintly through the windows

        // Dust
        const float DustPerSquareMetrePerSecond = 0.22f;   // general dust (seen in flicker / car light)
        const float LampDustPerSecond = 14f;               // per baked lamp
        const float DustFallSpeed = 0.22f;          // m/s
        const float DustLifetime = 15f;              // long enough to reach the floor from the ceiling
        const float CeilingAboveFloor = 3.5f;

        // Floor fog wisps
        const int WispsPerArea = 6;

        [MenuItem("VXR/Set Up Fog And Dust")]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            ApplyToActiveScene();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        public static string ApplyToActiveScene()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = FogDensity;

            var hallway = GameObject.Find("Hallway");
            var areas = FloorAreas(hallway);
            Directory.CreateDirectory(FxDir);
            var dustMat = MakeDustMaterial(MakeDotTexture("dust_dot", 64, 2.2f));
            var wispMat = MakeMaterial("FogWisp", MakeWispTexture("fog_wisp", 128), new Color(0.6f, 0.64f, 0.7f, 0.09f));

            var old = GameObject.Find("Atmosphere");
            if (old) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject("Atmosphere").transform;

            int i = 0, maxDust = 0;
            float floorY = areas.Count > 0 ? areas.Min(b => b.max.y) : -1f;
            // General dust over every floor area: only visible when the flicker or the car light reaches it
            foreach (var b in areas)
            {
                i++;
                var top = new Vector3(b.center.x, b.max.y + CeilingAboveFloor - 0.1f, b.center.z);
                var size = new Vector3(b.size.x * 0.95f, 0.05f, b.size.z * 0.95f);
                maxDust += MakeDust(root, $"Dust {i}", top, size, b.size.x * b.size.z * DustPerSquareMetrePerSecond, 0f, dustMat);
                MakeWisps(root, $"Floor Fog {i}", b, wispMat);
            }
            // Denser dust falling through each baked lamp's light, pre-lit to that lamp's brightness
            int lampDust = 0;
            var lights = GameObject.Find("Lights");
            if (lights != null)
            {
                foreach (var l in lights.GetComponentsInChildren<Light>().Where(l => l.lightmapBakeType == LightmapBakeType.Baked))
                {
                    float brightness = l.type == LightType.Spot ? 0.55f : Mathf.Clamp(l.intensity * 0.09f, 0.08f, 0.8f);
                    var foot = l.type == LightType.Rectangle ? new Vector3(Mathf.Max(1.2f, l.areaSize.x * 1.4f), 0.05f, Mathf.Max(1.2f, l.areaSize.y * 1.4f))
                                                              : new Vector3(1.1f, 0.05f, 1.1f);
                    var top = l.transform.position + Vector3.down * 0.1f;
                    if (l.type == LightType.Spot)   // drift through the middle of the beam
                        top = l.transform.position + l.transform.forward * 0.4f;
                    maxDust += MakeDust(root, $"Lamp Dust {l.name}", top, foot, LampDustPerSecond, brightness, dustMat, top.y - floorY);
                    lampDust++;
                }
            }
            string summary = $"fog exp2 density {FogDensity}; dust emitters {areas.Count} + {lampDust} under lamps (~{maxDust} particles max); floor fog wisps {areas.Count * WispsPerArea}";
            Debug.Log("[VXR Atmosphere] " + summary);
            return summary;
        }

        static List<Bounds> FloorAreas(GameObject hallway)
        {
            if (hallway == null) return new List<Bounds>();
            var tp = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea", false))
                .FirstOrDefault(t => t != null);
            if (tp == null) return new List<Bounds>();
            return hallway.GetComponentsInChildren(tp, true)
                          .Select(c => ((Component)c).GetComponent<Renderer>().bounds).ToList();
        }

        /// <param name="bakedBrightness">0 = only visible in realtime light; &gt;0 = lit by the lamp it falls under.</param>
        static int MakeDust(Transform root, string name, Vector3 top, Vector3 boxSize, float rate, float bakedBrightness, Material mat, float fallHeight = CeilingAboveFloor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = top;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            float lifetime = Mathf.Clamp(fallHeight / DustFallSpeed, 4f, DustLifetime);
            int max = Mathf.CeilToInt(rate * lifetime * 1.2f);

            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;                          // already falling when the scene starts
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.022f);
            // rgb = baked (lamp) brightness for the dust shader, a = opacity
            float b = bakedBrightness;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(b * 0.7f, b * 0.7f, b * 0.7f, 0.5f), new Color(b, b * 0.95f, b * 0.88f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
            vel.y = new ParticleSystem.MinMaxCurve(-DustFallSpeed * 1.3f, -DustFallSpeed * 0.7f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);

            var noise = ps.noise;                          // gentle drifting
            noise.enabled = true;
            noise.strength = 0.06f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.1f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.octaveCount = 1;

            var col = ps.colorOverLifetime;               // fade in at the ceiling, out near the floor
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(1, 0.85f), new GradientAlphaKey(0, 1) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;            // lighting comes from the dust shader
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.sortMode = ParticleSystemSortMode.None;           // additive: order doesn't matter
            r.minParticleSize = 0.0005f;
            r.maxParticleSize = 0.012f;   // motes drifting past your face stay specks, not blobs
            return max;
        }

        static void MakeWisps(Transform root, string name, Bounds floor, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(floor.center.x, floor.max.y + 0.25f, floor.center.z);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 20f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(16f, 24f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = WispsPerArea + 2;

            var em = ps.emission;
            em.rateOverTime = WispsPerArea / 20f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(floor.size.x * 0.8f, 0.2f, floor.size.z * 0.8f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0.01f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;   // lies flat over the floor, no popping as you turn
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.sortMode = ParticleSystemSortMode.None;
        }

        // ------------------------------------------------------------------ assets

        static Material MakeDustMaterial(Texture2D tex)
        {
            string path = FxDir + "Dust.mat";
            var shader = Shader.Find("VXR/DustScatter");
            if (shader == null) throw new Exception("VXR/DustScatter shader not found (Assets/Environment/FX/DustScatter.shader)");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_Tint", new Color(0.9f, 0.85f, 0.76f, 0.85f));
            m.SetFloat("_BakedScale", 1f);
            m.SetFloat("_RealtimeScale", 0.7f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        static Material MakeMaterial(string name, Texture2D tex, Color tint)
        {
            string path = FxDir + name + ".mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Simple Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);                  // transparent
            m.SetFloat("_Blend", 0f);                    // alpha blend
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_SoftParticlesEnabled", 0f);     // needs a depth texture; off on Quest
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        static Texture2D MakeDotTexture(string name, int size, float falloff)
        {
            return SaveTexture(name, size, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), Vector2.one * 0.5f) * 2f;
                return Mathf.Pow(Mathf.Clamp01(1f - d), falloff);
            });
        }

        static Texture2D MakeWispTexture(string name, int size)
        {
            return SaveTexture(name, size, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), Vector2.one * 0.5f) * 2f;
                float radial = Mathf.SmoothStep(1f, 0f, d);
                float n = Mathf.PerlinNoise(x * 4f + 13.1f, y * 4f + 7.7f) * 0.65f + Mathf.PerlinNoise(x * 9f + 3.3f, y * 9f + 1.9f) * 0.35f;
                return radial * Mathf.Clamp01(n * 1.4f - 0.2f);
            });
        }

        static Texture2D SaveTexture(string name, int size, Func<float, float, float> alpha)
        {
            string path = FxDir + name + ".png";
            if (!File.Exists(path))
            {
                var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    t.SetPixel(x, y, new Color(1, 1, 1, alpha((x + 0.5f) / size, (y + 0.5f) / size)));
                File.WriteAllBytes(path, t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
