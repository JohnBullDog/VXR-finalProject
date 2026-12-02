using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Props > Add Flashlight: builds a flashlight (simple placeholder model) that can be picked up and switched
    /// on and off with the trigger, and lays it on the table by the record player. Run again to rebuild it.
    /// </summary>
    public static class FlashlightSetup
    {
        const string Name = "Flashlight";
        const string MatDir = "Assets/Environment/Props/Flashlight";
        // lies along the front edge of the table (right of the records, in front of the record player)
        static readonly Vector2 SpotXZ = new Vector2(0.6f, 22.93f);
        const float Yaw = 95f;   // along the table edge, beam pointing away from the records

        [MenuItem("VXR/Props/Add Flashlight", false, 60)]
        public static void Menu()
        {
            string msg = Build();
            EditorUtility.DisplayDialog("Flashlight", msg + "\n\nSave the scene to keep it.", "OK");
        }

        /// <summary>Unity.exe -batchmode -quit -projectPath &lt;project&gt; -executeMethod VXR.EditorTools.FlashlightSetup.Batch</summary>
        public static void Batch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                Debug.Log("[Flashlight] " + Build());
                EditorSceneManager.SaveScene(scene);
            }
            catch (System.Exception e) { Debug.LogError("[Flashlight] failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Build()
        {
            var old = GameObject.Find(Name);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var body = Mat("Flashlight_Body", new Color(0.08f, 0.085f, 0.09f), 0.85f, 0.45f);
            var grip = Mat("Flashlight_Grip", new Color(0.03f, 0.03f, 0.03f), 0f, 0.15f);
            var chrome = Mat("Flashlight_Bezel", new Color(0.75f, 0.75f, 0.72f), 1f, 0.8f);
            var lensMat = Mat("Flashlight_Lens", new Color(0.85f, 0.85f, 0.8f), 0f, 0.95f);
            var switchMat = Mat("Flashlight_Switch", new Color(0.55f, 0.08f, 0.06f), 0f, 0.4f);

            // built along +Z (the beam points +Z); total length about 25 cm
            var root = new GameObject(Name);
            Undo.RegisterCreatedObjectUndo(root, "Add flashlight");
            Part(root, "Handle", PrimitiveType.Cylinder, new Vector3(0, 0, -0.02f), new Vector3(0.034f, 0.08f, 0.034f), body);
            Part(root, "Grip", PrimitiveType.Cylinder, new Vector3(0, 0, -0.05f), new Vector3(0.037f, 0.045f, 0.037f), grip);
            Part(root, "Neck", PrimitiveType.Cylinder, new Vector3(0, 0, 0.075f), new Vector3(0.042f, 0.02f, 0.042f), body);
            Part(root, "Head", PrimitiveType.Cylinder, new Vector3(0, 0, 0.1f), new Vector3(0.052f, 0.025f, 0.052f), body);
            Part(root, "Bezel", PrimitiveType.Cylinder, new Vector3(0, 0, 0.126f), new Vector3(0.056f, 0.004f, 0.056f), chrome);
            var lens = Part(root, "Lens", PrimitiveType.Cylinder, new Vector3(0, 0, 0.129f), new Vector3(0.046f, 0.0015f, 0.046f), lensMat);
            Part(root, "Tail Cap", PrimitiveType.Cylinder, new Vector3(0, 0, -0.1f), new Vector3(0.036f, 0.004f, 0.036f), chrome);
            var sw = Part(root, "Switch", PrimitiveType.Cube, new Vector3(0, 0.018f, 0.035f), new Vector3(0.008f, 0.006f, 0.016f), switchMat);
            sw.transform.localRotation = Quaternion.identity;

            // one collider for the whole thing (the parts' own colliders are removed)
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; col.center = new Vector3(0, 0, 0.015f); col.radius = 0.027f; col.height = 0.235f;

            // the beam
            var beamGo = new GameObject("Beam");
            beamGo.transform.SetParent(root.transform, false);
            beamGo.transform.localPosition = new Vector3(0, 0, 0.132f);
            var beam = beamGo.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.lightmapBakeType = LightmapBakeType.Realtime;
            beam.color = new Color(1f, 0.93f, 0.8f);
            beam.intensity = 6f;
            beam.range = 14f;
            beam.spotAngle = 52f;
            beam.innerSpotAngle = 22f;
            beam.shadows = LightShadows.Soft;
            beam.shadowNearPlane = 0.1f;
            beam.renderMode = LightRenderMode.ForcePixel;

            // sound
            var src = root.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 0.3f; src.maxDistance = 6f;

            // physics + XR grab: held by the handle, beam pointing where the hand points
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.35f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var attach = new GameObject("Grip Attach").transform;
            attach.SetParent(root.transform, false);
            attach.localPosition = new Vector3(0, 0, -0.04f);
            attach.localRotation = Quaternion.identity;
            var grab = root.AddComponent<XRGrabInteractable>();
            grab.attachTransform = attach;
            grab.useDynamicAttach = false;          // always held by the handle, beam forward
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = true;

            var fl = root.AddComponent<VXR.Flashlight>();
            fl.beam = beam;
            fl.lens = lens.GetComponent<Renderer>();
            fl.clickSource = src;
            fl.onClick = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Scene/Flashlight_On.wav");
            fl.offClick = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Scene/Flashlight_Off.wav");
            fl.startOn = false;

            // lay it on the table, on its side
            Vector3 p = new Vector3(SpotXZ.x, -1f, SpotXZ.y);
            if (Physics.Raycast(new Vector3(SpotXZ.x, 2.4f, SpotXZ.y), Vector3.down, out var hit, 5f)) p = hit.point;
            root.transform.SetPositionAndRotation(p + Vector3.up * 0.03f, Quaternion.Euler(0f, Yaw, 0f));

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            return $"Flashlight added at {root.transform.position:F2}" + (hit.collider != null ? $" (on {hit.collider.name})" : "") +
                   ". Grip to pick it up, trigger to switch it on/off.";
        }

        static GameObject Part(GameObject root, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            // Unity cylinders run along Y and are 2 units tall: turn them to run along Z
            if (type == PrimitiveType.Cylinder) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            return go;
        }

        static Material Mat(string name, Color c, float metallic, float smoothness)
        {
            if (!AssetDatabase.IsValidFolder(MatDir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Environment/Props")) AssetDatabase.CreateFolder("Assets/Environment", "Props");
                AssetDatabase.CreateFolder("Assets/Environment/Props", "Flashlight");
            }
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
