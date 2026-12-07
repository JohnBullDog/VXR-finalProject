using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VXR.EditorTools.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// Dresses the back storage room of the Hallway (behind the glass door behind the unit). The handler's Request 5
    /// line puts the termination order (record C5) on a drawer there, so this adds the downloaded nightstand
    /// (Environment/BackRoom/Drawer) against the back wall facing the door, with C5 on top. It shrinks the oversized
    /// old computer to the size of the one on the interview table and sets it on a desk (a copy of the interview table)
    /// along the left wall with a stool. The rest of the room is copies of the Hallway's own props: two server racks,
    /// crates and a pallet, a tall wooden box, electric boxes on the wall, cobwebs in the corners, planks and blocks
    /// on the floor. Run it again to rebuild (it replaces "Back Room Dressing"). Then bake the lighting
    /// (the batch does both). Batch: ... -executeMethod VXR.EditorTools.BackRoomSetup.Batch (env VXR_BAKE=0 skips the bake).
    /// </summary>
    public static partial class BackRoomSetup
    {
        const string ScenePath = "Assets/Scenes/Hallway.unity";
        const string DrawerDir = "Assets/Environment/BackRoom/Drawer";
        const string RootName = "Back Room Dressing";

        // the room (Unity world): walls' inner faces, from BackRoomSurvey
        const float MinX = -4.40f, MaxX = 1.92f, MinZ = 26.67f, MaxZ = 32.15f;   // MaxX: the wall that closes the side doorway (Wall_01.017 (2))
        const float Gap = 0.03f;   // from the wall

        static readonly StringBuilder Log = new StringBuilder();
        static void Note(string s) { Log.AppendLine(s); Debug.Log("[Back Room] " + s); }

        [MenuItem("VXR/Story/Dress Back Room")]
        public static void Menu()
        {
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            Dress();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Lightmapping.BakeAsync();
            EditorUtility.DisplayDialog("Back room", Log + "\nThe lighting is baking now. Save the scene when it's done.", "OK");
        }

        public static void Batch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath);
                Dress();
                EditorSceneManager.SaveScene(scene);
                if (System.Environment.GetEnvironmentVariable("VXR_BAKE") != "0")
                {
                    var t = System.DateTime.Now;
                    bool ok = Lightmapping.Bake();
                    EditorSceneManager.SaveScene(scene);
                    Note($"bake {(ok ? "succeeded" : "FAILED")} in {(System.DateTime.Now - t).TotalSeconds:F0} s");
                    if (!ok) code = 1;
                }
            }
            catch (System.Exception e) { Note("ERROR " + e); code = 1; }
            File.WriteAllText("Logs/vxr_backroom.txt", Log.ToString());
            EditorApplication.Exit(code);
        }

        public static void Dress()
        {
            Log.Clear();
            var hallway = GameObject.Find("Hallway") ?? throw new System.Exception("no Hallway in the scene");
            var old = GameObject.Find(RootName);
            if (old) Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;
            Physics.SyncTransforms();

            var computer = Find(hallway, "BM86_Portable");
            float floor = FloorY(new Vector3(0.6f, 0f, 28.0f));
            Note($"floor y {floor:F3}");

            // ---- the drawer: against the back wall, facing the door; the termination order on top
            var drawer = Drawer(root);
            Face(drawer, Vector3.back);
            var db = Bounds(drawer);
            Put(drawer, new Vector3(-1.05f, floor, MaxZ - db.extents.z - Gap));
            Note($"drawer at {Bounds(drawer).center:F2}, size {Bounds(drawer).size:F2}");

            // ---- desk along the left wall, the old computer on it at its real size, a stool in front
            var desk = Copy(hallway, "Table", root, 90f);
            var kb = Bounds(desk);
            Put(desk, new Vector3(MinX + kb.extents.x + Gap, floor, 29.9f));
            var top = Bounds(desk);
            ShrinkComputer(hallway, computer, new Vector3(top.center.x + 0.02f, top.max.y, top.center.z - 0.15f));
            var stool = Copy(hallway, "Stool", root, 0f);
            Put(stool, new Vector3(top.max.x + 0.35f, floor, 29.75f));

            // ---- two stacked server racks backed onto the back wall, right of the drawer
            var rack1 = Copy(hallway, "Server_4002422", root, 0f);   // slotted front toward the door (-z)
            var rb = Bounds(rack1);
            Put(rack1, new Vector3(1.35f, floor, MaxZ - rb.extents.z - Gap));
            var rack2 = Copy(hallway, "Server_4002422", root, 0f);
            Put(rack2, new Vector3(1.35f, Bounds(rack1).max.y, MaxZ - rb.extents.z - Gap));

            // ---- a tall wooden box in the back-left corner
            var tall = CopyBySize(hallway, "Woodbox", s => s.y > 1.1f && s.y < 1.4f, root, 0f);
            if (tall) { var tb = Bounds(tall); Put(tall, new Vector3(MinX + tb.extents.x + Gap, floor, MaxZ - tb.extents.z - Gap)); }

            // ---- crates in the front-left corner (left of the glass door), one on top
            var crate1 = Copy(hallway, "Box_01.004", root, 90f);
            var c1 = Bounds(crate1);
            Put(crate1, new Vector3(MinX + c1.extents.x + Gap, floor, MinZ + c1.extents.z + Gap));
            var crate2 = Copy(hallway, "Box_01.006", root, 84f);
            Put(crate2, new Vector3(Bounds(crate1).center.x + 0.03f, Bounds(crate1).max.y, Bounds(crate1).center.z + 0.02f));
            var crate3 = Copy(hallway, "Box_01.007", root, 3f);
            var c3 = Bounds(crate3);
            Put(crate3, new Vector3(Bounds(crate1).max.x + c3.extents.x + 0.08f, floor, MinZ + c3.extents.z + Gap));

            // ---- a pallet in the front-right corner with a crate on it
            var pallet = CopyBySize(hallway, "Woodbox", s => s.y < 0.12f && s.x > 0.85f && s.z > 0.95f, root, 0f);
            if (pallet)
            {
                var pb = Bounds(pallet);
                Put(pallet, new Vector3(MaxX - pb.extents.x - Gap, floor, MinZ + pb.extents.z + Gap));
                var onPallet = Copy(hallway, "Box_01.012", root, 8f);
                Put(onPallet, new Vector3(Bounds(pallet).center.x, Bounds(pallet).max.y, Bounds(pallet).center.z));
            }

            // ---- electric boxes on the left wall above the desk, a lamp-less conduit look like the hall's back wall
            WallBox(hallway, "Electricbox_04.002", root, new Vector3(MinX, floor + 1.75f, 29.45f));
            WallBox(hallway, "Electricbox_04.003", root, new Vector3(MinX, floor + 1.75f, 29.88f));
            WallBox(hallway, "Electricbox_01.002", root, new Vector3(MinX, floor + 1.80f, 30.42f));

            // ---- cobwebs: the hall's back-room-wall corners, moved to this room's back wall
            float dz = MaxZ - 26.45f;
            foreach (var n in new[] { "Cobweb_Corner_BackLeft", "Cobweb_Corner_BackRight", "Cobweb_FloorCorner_BackLeft", "Cobweb_Seam_BackWall" })
            {
                var src = Find(hallway, n);
                if (!src) continue;
                var c = Object.Instantiate(src.gameObject, root);
                c.name = n + " (back room)";
                c.transform.SetPositionAndRotation(src.position + new Vector3(0f, 0f, dz), src.rotation);
            }

            // ---- the decorations from the team (placed by them in SampleScene at back-room coordinates)
            var decorations = Decorations(root);

            // ---- the mannequin: just inside the glass door, to the left of the way in and facing it, so walking in brings
            // the player within reach and it falls on them; after that it moves about the room while unseen
            float doorLeft = -1.87f;   // Door_01.002's left edge
            var mannequin = Mannequin(hallway, root, new Vector3(Mathf.Max(doorLeft - 0.3f, Bounds(crate3).max.x + 0.3f), floor, 27.45f),
                                      new Vector3(-0.9f, floor, 27.0f));

            // ---- debris on the floor: planks, blocks and concrete chunks, mostly near the walls
            var rng = new System.Random(41);
            var debris = new[] { "Plankwood", "Block", "Concrete" }
                .SelectMany(p => hallway.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith(p)).Take(12)).ToList();
            var keepOut = new List<Bounds> { Bounds(drawer), Bounds(desk), Bounds(stool), Bounds(rack1), Bounds(mannequin), Bounds(decorations[2]),
                                            new Bounds(new Vector3(-1.04f, floor, 27.6f), new Vector3(2.0f, 2f, 2.0f)) };   // the way in
            int placed = 0;
            for (int i = 0; i < 60 && placed < 14; i++)
            {
                var src = debris[rng.Next(debris.Count)];
                bool nearWall = rng.NextDouble() < 0.75;
                float x = Mathf.Lerp(MinX + 0.2f, MaxX - 0.2f, (float)rng.NextDouble());
                float z = Mathf.Lerp(MinZ + 0.2f, MaxZ - 0.2f, (float)rng.NextDouble());
                if (nearWall) { if (rng.NextDouble() < 0.5) x = rng.NextDouble() < 0.5 ? MinX + 0.25f : MaxX - 0.25f; else z = MaxZ - 0.25f; }
                var p = new Vector3(x, floor, z);
                if (keepOut.Any(b => { var e = b; e.Expand(new Vector3(0.15f, 4f, 0.15f)); return e.Contains(p); })) continue;
                var d = Object.Instantiate(src.gameObject, root);
                d.name = src.name + " (back room)";
                d.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * src.transform.rotation;
                Put(d, p);
                var db2 = Bounds(d);
                if (Physics.OverlapBox(db2.center + Vector3.up * 0.02f, db2.extents * 0.9f)   // landed on a pallet or in a wall: skip it
                           .Any(c => !c.transform.IsChildOf(d.transform) && c.bounds.max.y > floor + 0.02f))
                { Object.DestroyImmediate(d); continue; }
                placed++;
            }
            Note($"debris pieces: {placed}");

            // ---- the termination order onto the drawer
            Physics.SyncTransforms();
            var c5 = Object.FindObjectsByType<RecordData>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.name.Contains("C5"));
            if (c5)
            {
                var mf = c5.GetComponentInChildren<MeshFilter>();
                var dt = Bounds(drawer);
                var at = new Vector2(dt.center.x + 0.06f, dt.center.z - 0.04f);
                string on = TheseusStoryBuilder.PlaceOnSurface(c5.gameObject, mf.sharedMesh, at, new List<GameObject> { c5.gameObject });
                EditorUtility.SetDirty(c5.transform);
                Note($"C5 on \"{on}\" at {c5.transform.position:F3}");
            }
            else Note("WARNING no C5 record in the scene");

            Overlaps(root, hallway);
        }

        // ------------------------------------------------------------------ pieces

        static GameObject Drawer(Transform root)
        {
            ImportDrawer();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(DrawerDir + "/Drawer.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
            go.name = "Drawer";
            var mat = DrawerMaterial();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials = Enumerable.Repeat(mat, r.sharedMaterials.Length).ToArray();
                r.receiveGI = ReceiveGI.Lightmaps;
                r.shadowCastingMode = ShadowCastingMode.On;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
                var mc = r.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
            }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        const string MannequinDir = "Assets/Environment/BackRoom/Mannequin";
        const string MannequinAudio = "Assets/Story/BackRoom/Audio";

        /// <summary>The mannequin (one of the downloaded set, exported alone from Blender), with CreepyMannequin.</summary>
        static GameObject Mannequin(GameObject hallway, Transform root, Vector3 at, Vector3 faceToward)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(MannequinDir + "/Mannequin.fbx");
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importAnimation)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false;
                mi.importCameras = false; mi.importLights = false;
                mi.SaveAndReimport();
            }
            var fabricTex = (TextureImporter)AssetImporter.GetAtPath(MannequinDir + "/Textures/Set_03_Fabric_Diffuse.jpg");
            if (fabricTex.maxTextureSize != 1024) { fabricTex.maxTextureSize = 1024; fabricTex.SaveAndReimport(); }

            Material Mat(string name, Color color, float smooth, Texture tex)
            {
                string path = $"{MannequinDir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
                m.SetColor("_BaseColor", color); m.SetTexture("_BaseMap", tex); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(m);
                return m;
            }
            var plastic = Mat("M_Mannequin_Plastic", new Color(0.05f, 0.05f, 0.055f), 0.72f, null);
            var fabric = Mat("M_Mannequin_Fabric", new Color(0.62f, 0.6f, 0.58f), 0.15f,
                             AssetDatabase.LoadAssetAtPath<Texture>(MannequinDir + "/Textures/Set_03_Fabric_Diffuse.jpg"));
            AssetDatabase.SaveAssets();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MannequinDir + "/Mannequin.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
            go.name = "Mannequin";
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                // slots in the order Blender exported them: plastic body/shoes, then the outfit
                r.sharedMaterials = r.sharedMaterials.Select((_, i) => i == 0 ? plastic : fabric).ToArray();
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);   // it moves: lit by the light probes
                r.receiveGI = ReceiveGI.LightProbes;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            var dir = new Vector3(faceToward.x - at.x, 0f, faceToward.z - at.z);
            go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            go.transform.position = at;
            var b = Bounds(go);
            go.transform.position += Vector3.up * (at.y - b.min.y);

            var cm = go.AddComponent<VXR.Story.CreepyMannequin>();
            cm.area = new Bounds(new Vector3((MinX + MaxX) / 2f, at.y, (MinZ + MaxZ) / 2f), new Vector3(MaxX - MinX, 4f, MaxZ - MinZ));   // the whole room
            var door = Find(hallway, "Door_01.002");   // the glass door into the room: seen through
            cm.seeThrough = door ? door.GetComponentsInChildren<Collider>() : new Collider[0];
            var audio = new GameObject("Sound").AddComponent<AudioSource>();
            audio.transform.SetParent(go.transform, false);
            audio.transform.localPosition = Vector3.up * 0.9f;
            audio.playOnAwake = false; audio.spatialBlend = 1f; audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = 1f; audio.maxDistance = 16f; audio.dopplerLevel = 0f;
            cm.sound = audio;
            cm.fallClip = AssetDatabase.LoadAssetAtPath<AudioClip>(MannequinAudio + "/SFX_MannequinFall.wav");
            Note($"mannequin at {Bounds(go).center:F2}, size {Bounds(go).size:F2}, fall sound {(cm.fallClip ? "ok" : "MISSING")}, see-through {cm.seeThrough.Length}");
            return go;
        }

        /// <summary>The fish-bone plaque (left wall), fish trophy (on the desk) and robot velociraptor head (floor by the
        /// drawer), at the places a teammate gave them in SampleScene. Lit by the light probes (the .glb files have no
        /// lightmap UVs); static so the head's 979 pieces batch into a few draw calls; the head gets a box collider so
        /// the mannequin doesn't move into it and the player doesn't walk through it.</summary>
        static GameObject[] Decorations(Transform root)
        {
            var list = new (string file, Vector3 pos, Quaternion rot, float scale)[]
            {
                ("fish_bone_wall_decoration", new Vector3(-4.23f, 1.009f, 28.497f), new Quaternion(0f, 0.7089113f, 0f, 0.705297649f), 1.9122f),
                ("fish_trophy", new Vector3(-3.9198f, -0.174f, 30.413f), new Quaternion(-0.258392841f, -0.6563698f, 0.6595436f, -0.259642273f), -0.005711734f),
                ("the_head_of_a_velociraptor_robot", new Vector3(-0.244f, -0.964f, 31.8f), new Quaternion(-0.33163175f, 0.624516249f, 0.62451607f, 0.33163175f), 2.40906978f),
            };
            var made = new GameObject[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                var (file, pos, rot, scale) = list[i];
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Environment/BackRoom/{file}.glb");
                if (!asset) throw new System.Exception($"{file}.glb didn't import (is the glTFast package installed?)");
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
                go.transform.SetLocalPositionAndRotation(pos, rot);
                go.transform.localScale = Vector3.one * scale;
                int verts = 0, n = 0;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
                    if (r is MeshRenderer mr) mr.receiveGI = ReceiveGI.LightProbes;
                    r.lightProbeUsage = LightProbeUsage.BlendProbes;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf && mf.sharedMesh) verts += mf.sharedMesh.vertexCount;
                    n++;
                }
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, GameObjectUtility.GetStaticEditorFlags(t.gameObject) | StaticEditorFlags.BatchingStatic);
                if (file.Contains("velociraptor"))
                {
                    var b = Bounds(go);
                    var box = new GameObject("Collider").AddComponent<BoxCollider>();
                    box.transform.SetParent(root, false);
                    box.transform.position = b.center;
                    box.size = b.size;
                    box.transform.SetParent(go.transform, true);
                }
                made[i] = go;
                Note($"{file}: {n} renderers, {verts} vertices, at {Bounds(go).center:F2} size {Bounds(go).size:F2}");
            }
            return made;
        }

        static void ImportDrawer()
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(DrawerDir + "/Drawer.fbx");
            bool dirty = false;
            if (!mi.generateSecondaryUV) { mi.generateSecondaryUV = true; dirty = true; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
            if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; dirty = true; }
            if (dirty) mi.SaveAndReimport();
            foreach (var (file, normal, srgb) in new[] { ("Drawer_Base_Color", false, true), ("Drawer_Normal_OpenGL", true, false),
                                                         ("Drawer_Mixed_AO", false, false), ("Drawer_MetallicSmoothness", false, false) })
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath($"{DrawerDir}/Textures/{file}.png");
                bool d = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; d = true; }
                if (ti.sRGBTexture != srgb && !normal) { ti.sRGBTexture = srgb; d = true; }
                if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; d = true; }
                if (d) ti.SaveAndReimport();
            }
        }

        static Material DrawerMaterial()
        {
            string path = DrawerDir + "/M_Drawer.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            Texture T(string n) => AssetDatabase.LoadAssetAtPath<Texture>($"{DrawerDir}/Textures/{n}.png");
            mat.SetTexture("_BaseMap", T("Drawer_Base_Color"));
            mat.SetColor("_BaseColor", new Color(0.6f, 0.58f, 0.56f));   // a little dimmer: the hall's props are grimy
            mat.SetTexture("_BumpMap", T("Drawer_Normal_OpenGL")); mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_OcclusionMap", T("Drawer_Mixed_AO")); mat.EnableKeyword("_OCCLUSIONMAP");
            mat.SetTexture("_MetallicGlossMap", T("Drawer_MetallicSmoothness")); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 0.6f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        /// <summary>Turns the drawer so its front (the side the open drawers stick out of) faces <paramref name="dir"/>.</summary>
        static void Face(GameObject go, Vector3 dir)
        {
            var mf = go.GetComponentInChildren<MeshFilter>();
            var v = mf.sharedMesh.vertices.Select(p => mf.transform.TransformPoint(p)).ToArray();
            float minY = v.Min(p => p.y), maxY = v.Max(p => p.y);
            var tops = v.Where(p => p.y > maxY - 0.05f).ToArray();
            var low = v.Where(p => p.y < minY + 0.6f * (maxY - minY) && p.y > minY + 0.15f).ToArray();
            // which side do the open drawers stick out past the top?
            var sides = new (Vector3 d, float over)[]
            {
                (Vector3.right,   low.Max(p => p.x) - tops.Max(p => p.x)), (Vector3.left, tops.Min(p => p.x) - low.Min(p => p.x)),
                (Vector3.forward, low.Max(p => p.z) - tops.Max(p => p.z)), (Vector3.back, tops.Min(p => p.z) - low.Min(p => p.z)),
            };
            var front = sides.OrderByDescending(s => s.over).First().d;
            go.transform.rotation = Quaternion.FromToRotation(front, dir) * go.transform.rotation;
            Note($"drawer front was {front}, now faces {dir}");
        }

        static void ShrinkComputer(GameObject hallway, Transform computer, Vector3 onTop)
        {
            var model = Find(hallway, "BM86_Portable.001");   // the one on the interview table: the right size, facing the player (-z)
            computer.rotation = Quaternion.Euler(0f, -90f, 0f) * model.rotation;   // facing into the room (+x)
            float want = Mathf.Max(Bounds(model.gameObject).size.x, Bounds(model.gameObject).size.z);
            var b = Bounds(computer.gameObject);
            float have = Mathf.Max(b.size.x, b.size.z);
            computer.localScale *= want / have;
            Put(computer.gameObject, onTop);
            EditorUtility.SetDirty(computer);
            Note($"old computer now {Bounds(computer.gameObject).size:F2} at {Bounds(computer.gameObject).center:F2}");
        }

        static void WallBox(GameObject hallway, string name, Transform root, Vector3 atWall)
        {
            var src = Find(hallway, name);
            if (!src) { Note($"WARNING no {name}"); return; }
            var go = Object.Instantiate(src.gameObject, root);
            go.name = name + " (back room)";
            // the hall's boxes hang on a wall facing -z; this one hangs on the left wall, facing +x
            go.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * src.rotation;
            var b = Bounds(go);
            go.transform.position += new Vector3(atWall.x + 0.005f - b.min.x, atWall.y - b.center.y, atWall.z - b.center.z);
        }

        // ------------------------------------------------------------------ helpers

        static GameObject Copy(GameObject hallway, string name, Transform root, float yaw)
        {
            var src = Find(hallway, name) ?? throw new System.Exception("no " + name + " in the Hallway");
            var go = Object.Instantiate(src.gameObject, root);
            go.name = name + " (back room)";
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * src.rotation;
            return go;
        }

        static GameObject CopyBySize(GameObject hallway, string prefix, System.Func<Vector3, bool> fits, Transform root, float yaw)
        {
            var src = hallway.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith(prefix) && fits(r.bounds.size));
            if (!src) { Note($"WARNING no {prefix} of that size"); return null; }
            return Copy(hallway, src.name, root, yaw);
        }

        static Transform Find(GameObject hallway, string name) =>
            hallway.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            var b = rs[0].bounds;
            foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Moves <paramref name="go"/> so its bounds' bottom centre lands on <paramref name="p"/>.</summary>
        static void Put(GameObject go, Vector3 p)
        {
            var b = Bounds(go);
            go.transform.position += new Vector3(p.x - b.center.x, p.y - b.min.y, p.z - b.center.z);
            Physics.SyncTransforms();
        }

        static float FloorY(Vector3 xz)
        {
            var hits = Physics.RaycastAll(new Vector3(xz.x, 2.4f, xz.z), Vector3.down, 6f).OrderBy(h => h.distance).ToArray();
            return hits.Length > 0 ? hits.Last().point.y : -0.99f;
        }

        /// <summary>Logs any new prop that runs into the room's walls or the Hallway's own props.</summary>
        static void Overlaps(Transform root, GameObject hallway)
        {
            Physics.SyncTransforms();
            int n = 0;
            foreach (Transform t in root)
            {
                if (t.name.StartsWith("Cobweb") || t.name.StartsWith("Electricbox")) continue;
                var b = Bounds(t.gameObject);
                var hits = Physics.OverlapBox(b.center + Vector3.up * 0.03f, b.extents * 0.92f - Vector3.up * 0.03f)
                                  .Where(c => !c.transform.IsChildOf(root) && c.transform.IsChildOf(hallway.transform) && !c.name.StartsWith("Floor"))
                                  .Select(c => c.name).Distinct().ToArray();
                if (hits.Length > 0) { Note($"  overlap: {t.name} touches {string.Join(", ", hits)}"); n++; }
            }
            Note($"overlap check: {n} props touch something");
        }
    }
}

namespace VXR.EditorTools
{
    public static partial class BackRoomSetup
    {
        /// <summary>Pictures of the dressed room (Logs/vxr_backroom_*.png), lit by a temporary light. Batch.</summary>
        public static void PhotoBatch()
        {
            int code = 0;
            try
            {
                EditorSceneManager.OpenScene(ScenePath);
                var lightGo = new GameObject("Photo Light"); var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point; l.range = 9f; l.intensity = 2.5f; lightGo.transform.position = new Vector3(-0.9f, 1.6f, 29.0f);
                RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.37f);
                const float eye = 0.6f;
                BackRoomSurvey.Shot("vxr_backroom_door", new Vector3(-1.0f, eye, 26.0f), new Vector3(-1.0f, -0.4f, 32f));
                BackRoomSurvey.Shot("vxr_backroom_left", new Vector3(1.6f, eye, 27.2f), new Vector3(-4.4f, -0.5f, 31f));
                BackRoomSurvey.Shot("vxr_backroom_back", new Vector3(-0.2f, eye, 31.6f), new Vector3(-1.5f, -0.6f, 26.7f));
                BackRoomSurvey.Shot("vxr_backroom_drawer", new Vector3(-1.0f, 0.4f, 30.3f), new Vector3(-1.0f, -0.3f, 31.8f));
            }
            catch (System.Exception e) { Debug.LogError(e); code = 1; }
            EditorApplication.Exit(code);
        }
    }
}
