using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VXR.EditorTools
{
    /// <summary>
    /// Generates a panoramic night-sky texture (gradient, stars, faint milky way, moon) and applies it as the skybox.
    /// The moon is placed where the street's moonlight comes from. The sky is background only: ambient light stays
    /// black, so it doesn't brighten the hallway. Delete the PNG (or use the menu) to regenerate.
    /// </summary>
    public static class NightSky
    {
        const string Dir = "Assets/Environment/FX/";
        const string TexPath = Dir + "night_sky.png";
        const string MatPath = Dir + "NightSky.mat";
        const int W = 4096, H = 2048;
        const int StarCount = 5200;
        const int Seed = 1337;
        const float MoonRadiusDeg = 1.4f;       // exaggerated a little so it reads in VR
        const float Exposure = 1.0f;

        [MenuItem("VXR/Regenerate Night Sky")]
        public static void Regenerate()
        {
            if (File.Exists(TexPath)) AssetDatabase.DeleteAsset(TexPath);
            Apply(HallwayStreetMoonDirection());
        }

        /// <summary>Direction TO the moon = opposite of the moonlight's travel direction.</summary>
        public static Vector3 HallwayStreetMoonDirection()
        {
            var moon = GameObject.Find("Moonlight (street only)");
            Vector3 fwd = moon != null ? moon.transform.forward : Quaternion.Euler(32f, -76f, 0f) * Vector3.forward;
            return -fwd.normalized;
        }

        public static string Apply(Vector3 toMoon)
        {
            Directory.CreateDirectory(Dir);
            if (!File.Exists(TexPath)) Generate(toMoon);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);

            var shader = Shader.Find("Skybox/Panoramic");
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, MatPath); }
            m.shader = shader;
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Mapping", 1f);        // latitude-longitude
            m.SetFloat("_ImageType", 0f);      // 360 degrees
            m.SetFloat("_Exposure", Exposure);
            m.SetFloat("_Rotation", 0f);
            m.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));   // neutral (tint is x2)
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            RenderSettings.skybox = m;
            // the sky is background only: keep the hallway's black ambient
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;

            int cams = 0;
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (c.targetTexture != null) continue;
                c.clearFlags = CameraClearFlags.Skybox; cams++; EditorUtility.SetDirty(c);
            }
            return $"night sky skybox applied ({W}x{H}, {StarCount} stars, moon toward {toMoon:F2}); {cams} camera(s) clear to skybox";
        }

        // Unity's Skybox/Panoramic lat-long lookup: u = 0.5 - atan2(z, x) / 2pi, v = 1 - acos(y) / pi
        static Vector2 DirToUV(Vector3 d)
        {
            d.Normalize();
            float u = 0.5f - Mathf.Atan2(d.z, d.x) / (2f * Mathf.PI);
            float v = 1f - Mathf.Acos(Mathf.Clamp(d.y, -1f, 1f)) / Mathf.PI;
            return new Vector2(Mathf.Repeat(u, 1f), v);
        }

        static Vector3 UVToDir(float u, float v)
        {
            float lon = (0.5f - u) * 2f * Mathf.PI;
            float lat = (1f - v) * Mathf.PI;               // 0 at the zenith
            float s = Mathf.Sin(lat);
            return new Vector3(s * Mathf.Cos(lon), Mathf.Cos(lat), s * Mathf.Sin(lon));
        }

        static void Generate(Vector3 toMoon)
        {
            var px = new Color[W * H];
            // milky way: a great circle tilted across the sky
            var bandNormal = (Quaternion.Euler(62f, 25f, 0f) * Vector3.up).normalized;

            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H;
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    var d = UVToDir(u, v);
                    float h = d.y;                                       // -1 .. 1
                    // night gradient: very dark navy overhead, a touch lighter and greyer at the horizon, black below
                    Color top = new Color(0.006f, 0.010f, 0.028f);
                    Color hor = new Color(0.030f, 0.036f, 0.060f);
                    Color c = h >= 0 ? Color.Lerp(hor, top, Mathf.Pow(h, 0.45f))
                                     : Color.Lerp(hor * 0.6f, new Color(0.003f, 0.003f, 0.006f), Mathf.Clamp01(-h * 4f));
                    if (h > -0.05f)
                    {
                        float band = Mathf.Exp(-Mathf.Pow(Vector3.Dot(d, bandNormal) / 0.16f, 2f));
                        float n = Mathf.PerlinNoise(u * 40f, v * 20f) * 0.6f + Mathf.PerlinNoise(u * 140f, v * 70f) * 0.4f;
                        c += new Color(0.030f, 0.032f, 0.045f) * band * n * Mathf.Clamp01(h * 6f + 0.3f);
                    }
                    // moon glow
                    float ang = Vector3.Angle(d, toMoon);
                    c += new Color(0.10f, 0.12f, 0.16f) * Mathf.Exp(-ang / 5f) + new Color(0.05f, 0.06f, 0.08f) * Mathf.Exp(-ang / 20f);
                    px[y * W + x] = c;
                }
            }

            // stars (only above the horizon)
            var rng = new System.Random(Seed);
            for (int i = 0; i < StarCount; i++)
            {
                // uniform on the upper hemisphere
                float z = (float)rng.NextDouble();
                float phi = (float)(rng.NextDouble() * Mathf.PI * 2);
                float r = Mathf.Sqrt(1 - z * z);
                var d = new Vector3(r * Mathf.Cos(phi), z, r * Mathf.Sin(phi));
                if (d.y < 0.03f || Vector3.Angle(d, toMoon) < 8f) continue;   // none in the moon's glare
                var uv = DirToUV(d);
                float mag = Mathf.Pow((float)rng.NextDouble(), 6f);            // mostly faint, a few bright
                float bright = Mathf.Lerp(0.15f, 1.4f, mag);
                float tintR = 0.85f + 0.3f * (float)rng.NextDouble();
                var col = new Color(bright * tintR, bright, bright * (1.15f - 0.25f * (tintR - 0.85f) / 0.3f));
                int cx = Mathf.RoundToInt(uv.x * W), cy = Mathf.RoundToInt(uv.y * H);
                float stretch = 1f / Mathf.Max(0.15f, Mathf.Sqrt(1 - d.y * d.y));  // lat-long widens near the pole
                int rx = Mathf.Clamp(Mathf.CeilToInt(1.2f * stretch), 1, 12), ry = 1;
                for (int oy = -ry; oy <= ry; oy++)
                for (int ox = -rx; ox <= rx; ox++)
                {
                    int sx = (cx + ox + W) % W, sy = cy + oy;
                    if (sy < 0 || sy >= H) continue;
                    float fall = Mathf.Exp(-((ox / stretch) * (ox / stretch) + oy * oy) / 0.6f);
                    px[sy * W + sx] += col * fall;
                }
            }

            // moon disc with soft limb and a few maria
            var moonUV = DirToUV(toMoon);
            int mcx = Mathf.RoundToInt(moonUV.x * W), mcy = Mathf.RoundToInt(moonUV.y * H);
            int span = Mathf.CeilToInt(MoonRadiusDeg / 360f * W * 4f);
            for (int oy = -span; oy <= span; oy++)
            for (int ox = -span; ox <= span; ox++)
            {
                int sx = (mcx + ox + W) % W, sy = mcy + oy;
                if (sy < 0 || sy >= H) continue;
                var d = UVToDir((sx + 0.5f) / W, (sy + 0.5f) / H);
                float a = Vector3.Angle(d, toMoon);
                if (a > MoonRadiusDeg * 1.15f) continue;
                float disc = Mathf.Clamp01((MoonRadiusDeg - a) / (MoonRadiusDeg * 0.12f));
                float maria = 0.78f + 0.22f * Mathf.PerlinNoise(sx * 0.09f, sy * 0.09f);
                var moonCol = new Color(0.86f, 0.88f, 0.92f) * maria;
                px[sy * W + sx] = Color.Lerp(px[sy * W + sx], moonCol, disc);
            }

            var t = new Texture2D(W, H, TextureFormat.RGB24, false);
            for (int i = 0; i < px.Length; i++) px[i] = new Color(Mathf.Clamp01(px[i].r), Mathf.Clamp01(px[i].g), Mathf.Clamp01(px[i].b));
            t.SetPixels(px);
            t.Apply();
            File.WriteAllBytes(TexPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(TexPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(TexPath);
            ti.wrapModeU = TextureWrapMode.Repeat;
            ti.wrapModeV = TextureWrapMode.Clamp;
            ti.mipmapEnabled = false;
            ti.sRGBTexture = true;
            ti.maxTextureSize = 4096;
            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true; android.maxTextureSize = 4096; android.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(android);
            ti.SaveAndReimport();
        }
    }
}
