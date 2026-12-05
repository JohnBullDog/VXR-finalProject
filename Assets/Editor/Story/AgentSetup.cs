using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// VXR > Story > Set Up Agent And Lights Out: puts the AAD agent (Assets/Characters/Agent, the SWAT operator
    /// with a pistol) into the scene for the Silenced ending, and adds the Lights Out event he uses.
    ///  - imports: humanoid model + Mixamo clips (Rifle Walk To Stop with root motion, Shooting Gun in place),
    ///    URP materials from the textures (the goggles glow), the Animator Controller (Ready / Walk / Shoot);
    ///  - the agent: a pistol in his right hand (the model's rifle is removed), voice on his head, footsteps/shot source, muzzle flash; starts hidden;
    ///  - where he appears: the doorway behind the unit, then a walk up to the table on whichever side is clear
    ///    (found with physics checks around the bench seat), stopping beside the player;
    ///  - Lights Out in the scene, the Story Director's Agent + Lights Out fields, and "Agent Silences" on the
    ///    Silenced ending of the Theseus story.
    /// Run it again after changing anything in Characters/Agent: it rebuilds the agent cleanly.
    /// </summary>
    public static class AgentSetup
    {
        const string Root = "Assets/Characters/Agent";
        const string ModelPath = Root + "/Agent.fbx";
        const string WalkPath = Root + "/Animations/Agent_RifleWalkToStop.fbx";
        const string ShootPath = Root + "/Animations/Agent_ShootingGun.fbx";
        const string ControllerPath = Root + "/Agent.controller";
        const string AudioDir = "Assets/Story/Theseus/Audio";
        const string AgentName = "AAD Agent";
        const string PointsName = "AAD Agent Points";
        const string LightsOutName = "Lights Out";

        [MenuItem("VXR/Story/Set Up Agent And Lights Out", false, 25)]
        public static void Menu()
        {
            string log;
            try { log = Run(); }
            catch (System.Exception e) { log = "Failed: " + e.Message; Debug.LogException(e); }
            Debug.Log("[Agent] " + log);
            EditorUtility.DisplayDialog("Agent and Lights Out", log + "\nSave the scene to keep this.", "OK");
        }

        /// <summary>Unity.exe -batchmode -quit -projectPath &lt;project&gt; -executeMethod VXR.EditorTools.Story.AgentSetup.Batch</summary>
        public static void Batch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                Debug.Log("[Agent] " + Run());
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Agent] BATCH OK, scene saved");
            }
            catch (System.Exception e) { Debug.LogError("[Agent] failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Run()
        {
            var log = new System.Text.StringBuilder();
            TheseusStoryBuilder.ConfigureAudioImports();
            var mats = BuildMaterials();
            ConfigureImports(mats);
            var controller = BuildController();
            log.AppendLine("imports, materials and Animator Controller ready");

            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            var seat = Object.FindFirstObjectByType<Seat>(FindObjectsInactive.Include);
            if (seat == null || seat.eyePoint == null) throw new System.Exception("No Bench Seat (with an Eye Point) in the open scene: run VXR > Props > Add Bench Seat first.");

            // ---- Lights Out
            var lo = Object.FindFirstObjectByType<LightsOut>(FindObjectsInactive.Include);
            if (lo == null)
            {
                var go = new GameObject(LightsOutName);
                Undo.RegisterCreatedObjectUndo(go, "Lights Out");
                if (director != null) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, director.gameObject.scene);
                lo = go.AddComponent<LightsOut>();
            }
            Undo.RecordObject(lo, "Lights Out");
            lo.fadeShader = Shader.Find("VXR/ScreenFade");
            var moon = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
            lo.keepOn = moon != null ? new[] { moon } : new Light[0];
            lo.sfx = lo.GetComponent<AudioSource>();
            if (lo.sfx == null) lo.sfx = Undo.AddComponent<AudioSource>(lo.gameObject);
            lo.sfx.playOnAwake = false; lo.sfx.spatialBlend = 0f; lo.sfx.volume = 0.8f;   // the whole building's power: no direction
            lo.powerDown = Clip("SFX_LightsOut");
            lo.powerUp = Clip("SFX_LightsOn");
            EditorUtility.SetDirty(lo);
            log.AppendLine($"Lights Out ready (keeps {(moon != null ? moon.name : "nothing")} on)");

            // ---- the agent
            var oldAgent = Object.FindFirstObjectByType<StoryAgent>(FindObjectsInactive.Include);
            if (oldAgent != null) Undo.DestroyObjectImmediate(oldAgent.gameObject);
            var oldPoints = Find(PointsName);
            if (oldPoints != null) Undo.DestroyObjectImmediate(oldPoints);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var agentGo = (GameObject)PrefabUtility.InstantiatePrefab(model, seat.gameObject.scene);
            PrefabUtility.UnpackPrefabInstance(agentGo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            agentGo.name = AgentName;
            Undo.RegisterCreatedObjectUndo(agentGo, "Agent");
            agentGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var animator = agentGo.GetComponent<Animator>();
            if (animator == null) animator = agentGo.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().First();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (hand == null || head == null) throw new System.Exception("The agent's avatar has no right hand / head bone (check the Agent.fbx Rig tab).");

            // rifle: every mesh that isn't the body, into one "Rifle" under the right hand (keeps its held pose)
            var body = agentGo.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(s => s.sharedMesh ? s.sharedMesh.vertexCount : 0).First();
            var rifle = new GameObject("Rifle").transform;
            rifle.SetParent(agentGo.transform, false);
            var rifleParts = agentGo.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.transform)
                                    .Where(t => t.parent == agentGo.transform || t.parent.GetComponent<MeshRenderer>() == null && t.parent != rifle && !t.parent.IsChildOf(body.rootBone))
                                    .Distinct().ToList();
            // top-most only (pieces can be parented to each other)
            rifleParts = rifleParts.Where(t => !rifleParts.Any(o => o != t && t.IsChildOf(o))).ToList();
            var rb = new Bounds(); bool first = true;
            foreach (var r in rifleParts.SelectMany(t => t.GetComponentsInChildren<Renderer>(true)))
            { if (first) { rb = r.bounds; first = false; } else rb.Encapsulate(r.bounds); }
            rifle.position = rb.center;
            foreach (var t in rifleParts) t.SetParent(rifle, true);
            rifle.SetParent(hand, true);
            int rifleRenderers = rifle.GetComponentsInChildren<Renderer>(true).Length;
            log.AppendLine($"rifle: {rifleParts.Count} pieces / {rifleRenderers} meshes moved into the right hand");

            foreach (var r in agentGo.GetComponentsInChildren<Renderer>(true))
            {
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.renderingLayerMask |= 1u << 5;   // casts the truck headlight's custom shadows like the robot/figure
                if (r is MeshRenderer) r.sharedMaterial = mats["Rifle"];
            }
            foreach (var smr in agentGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = false;
                smr.quality = SkinQuality.Bone2;   // Quest
            }

            // sound + muzzle flash
            var voiceGo = new GameObject("Agent Voice");
            voiceGo.transform.SetParent(head, false);
            voiceGo.transform.localPosition = Vector3.zero;
            var voice = Spatial(voiceGo.AddComponent<AudioSource>(), 1.2f, 1f);
            var bodyGo = new GameObject("Agent Body Audio");
            bodyGo.transform.SetParent(agentGo.transform, false);
            bodyGo.transform.localPosition = new Vector3(0, 0.9f, 0);
            var bodyAudio = Spatial(bodyGo.AddComponent<AudioSource>(), 1.5f, 1f);

            var agent = agentGo.AddComponent<StoryAgent>();
            agent.animator = animator;
            agent.lightsOut = lo;
            agent.voice = voice;
            agent.body = bodyAudio;
            agent.askLine = Clip("END_Silenced_AgentAsk");
            agent.handlerReply = Clip("END_Silenced_HandlerReply");
            agent.lastLine = Clip("END_Silenced_AgentLast");
            agent.steps = Clip("SFX_AgentSteps");
            agent.gunshot = Clip("SFX_Gunshot");

            log.AppendLine(Measure(agent, rifle));
            log.AppendLine(BuildPistol(agent, mats));
            Undo.DestroyObjectImmediate(rifle.gameObject);   // the downloaded rifle didn't match his pistol shot

            // ---- where he appears
            var points = new GameObject(PointsName).transform;
            Undo.RegisterCreatedObjectUndo(points.gameObject, "Agent points");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(points.gameObject, agentGo.scene);
            log.AppendLine(PlacePoints(agent, seat, points));

            agentGo.transform.SetPositionAndRotation(agent.appearPoints.Length > 0 ? agent.appearPoints[0].position : agent.stopAt.position,
                                                     agent.appearPoints.Length > 0 ? agent.appearPoints[0].rotation : agent.stopAt.rotation);
            agentGo.SetActive(false);   // not in the room until the ending
            log.AppendLine("agent hidden until the Silenced ending");

            // ---- the story
            if (director != null)
            {
                Undo.RecordObject(director, "Agent");
                director.agent = agent;
                director.lightsOut = lo;
                EditorUtility.SetDirty(director);
                var ts = director.trackStory;
                if (ts != null)
                {
                    Undo.RecordObject(ts, "Agent");
                    foreach (var t in ts.tracks)
                    {
                        if (t.ending == null) continue;
                        if (t.ending.name.Contains("Silenced")) { t.ending.agentSilences = true; log.AppendLine($"\"{t.ending.name}\" ({t.name}): the agent comes for the player"); }
                        if (t.ending.name.Contains("Escape") && t.ending.flickerLightsSeconds <= 0) t.ending.flickerLightsSeconds = 1.6f;
                    }
                    EditorUtility.SetDirty(ts);
                }
                log.AppendLine("Story Director: Agent and Lights Out set");
            }
            else log.AppendLine("WARNING: no Story Director in the scene");

            EditorSceneManager.MarkSceneDirty(agentGo.scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        // ------------------------------------------------------------------ assets

        static AudioClip Clip(string n)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{n}.wav");
            if (c == null) Debug.LogWarning($"[Agent] {AudioDir}/{n}.wav missing: run Tools/MakeTheseusAudio.py END_Silenced SFX_");
            return c;
        }

        static AudioSource Spatial(AudioSource s, float minDistance, float volume)
        {
            s.playOnAwake = false; s.loop = false;
            s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minDistance; s.maxDistance = 20f; s.volume = volume; s.dopplerLevel = 0f;
            return s;
        }

        static Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/Agent_{n}.png");

        static void Tex(string n, TextureImporterType type, bool srgb)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath($"{Root}/Textures/Agent_{n}.png");
            if (t == null) return;
            if (t.textureType == type && t.sRGBTexture == srgb && t.maxTextureSize == 2048 && t.mipmapEnabled) return;
            t.textureType = type; t.sRGBTexture = srgb; t.maxTextureSize = 2048; t.mipmapEnabled = true; t.alphaIsTransparency = false;
            t.SaveAndReimport();
        }

        static Dictionary<string, Material> BuildMaterials()
        {
            foreach (var p in new[] { "Body", "HeadGear", "Rifle" })
            {
                Tex(p + "_BaseColor", TextureImporterType.Default, true);
                Tex(p + "_Normal", TextureImporterType.NormalMap, false);
                Tex(p + "_AO", TextureImporterType.Default, false);
                Tex(p + "_MetallicSmoothness", TextureImporterType.Default, false);
                Tex(p + "_Emission", TextureImporterType.Default, true);
            }
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material Mat(string name)
            {
                string path = $"{Root}/Agent_{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
                m.shader = lit;
                m.enableInstancing = true;
                return m;
            }
            void Pbr(Material m, string p, Color emission)
            {
                m.SetTexture("_BaseMap", T(p + "_BaseColor")); m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_BumpMap", T(p + "_Normal")); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_OcclusionMap", T(p + "_AO")); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP");
                m.SetTexture("_MetallicGlossMap", T(p + "_MetallicSmoothness")); m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_SmoothnessTextureChannel", 0); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                var em = T(p + "_Emission");
                if (em != null && emission.maxColorComponent > 0)
                {
                    m.SetTexture("_EmissionMap", em); m.SetColor("_EmissionColor", emission); m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;   // only the glow itself, nothing baked
                }
                else { m.SetColor("_EmissionColor", Color.black); m.DisableKeyword("_EMISSION"); }
                EditorUtility.SetDirty(m);
            }
            var mats = new Dictionary<string, Material>();
            Pbr(mats["Body"] = Mat("Body"), "Body", Color.black);
            Pbr(mats["HeadGear"] = Mat("HeadGear"), "HeadGear", Color.white * 2.5f);   // the night-vision goggles glow green in the dark
            Pbr(mats["Rifle"] = Mat("Rifle"), "Rifle", Color.white * 1.2f);
            var pistol = mats["Pistol"] = Mat("Pistol");
            pistol.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.055f)); pistol.SetFloat("_Metallic", 0.7f); pistol.SetFloat("_Smoothness", 0.45f);
            EditorUtility.SetDirty(pistol);
            var lash = mats["Eyelashes"] = Mat("Eyelashes");
            lash.SetColor("_BaseColor", new Color(0.02f, 0.015f, 0.012f)); lash.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(lash);
            AssetDatabase.SaveAssets();
            return mats;
        }

        static void ConfigureImports(Dictionary<string, Material> mats)
        {
            var m = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            m.animationType = ModelImporterAnimationType.Human;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.importAnimation = false;
            m.importCameras = m.importLights = false;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            m.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var (src, key) in new[] { ("Body.001", "Body"), ("Body", "Body"), ("HeadGear.001", "HeadGear"), ("HeadGear", "HeadGear"),
                                               ("Eyelashes.001", "Eyelashes"), ("Eyelashes", "Eyelashes"), ("KSVR", "Rifle") })
                m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src), mats[key]);
            m.SaveAndReimport();

            // walk to stop: keeps its forward motion (root motion carries him to the table); the last frame = "Ready"
            var w = Importer(WalkPath);
            var wsrc = w.defaultClipAnimations.First();
            var walk = Clip(wsrc, "Walk", wsrc.firstFrame, wsrc.lastFrame, lockXZ: false);
            var ready = Clip(wsrc, "Ready", wsrc.lastFrame - 1, wsrc.lastFrame, lockXZ: true);
            ready.loopTime = true;
            w.clipAnimations = new[] { walk, ready };
            w.SaveAndReimport();

            var s = Importer(ShootPath);
            var ssrc = s.defaultClipAnimations.First();
            s.clipAnimations = new[] { Clip(ssrc, "Shoot", ssrc.firstFrame, ssrc.lastFrame, lockXZ: true) };
            s.SaveAndReimport();
        }

        static ModelImporter Importer(string path)
        {
            var m = (ModelImporter)AssetImporter.GetAtPath(path);
            m.animationType = ModelImporterAnimationType.Human;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.importAnimation = true;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.importCameras = m.importLights = false;
            return m;
        }

        static ModelImporterClipAnimation Clip(ModelImporterClipAnimation src, string name, float first, float last, bool lockXZ)
        {
            return new ModelImporterClipAnimation
            {
                name = name, takeName = src.takeName, firstFrame = first, lastFrame = last,
                loopTime = false, loopPose = false,
                lockRootRotation = true, keepOriginalOrientation = true,
                lockRootHeightY = true, keepOriginalPositionY = true,
                // in-place clips are centred on the body (the walk ends ~2 m from where it started: "original" would
                // put the standing pose 2 m in front of the object)
                lockRootPositionXZ = lockXZ, keepOriginalPositionXZ = !lockXZ,
            };
        }

        /// <summary>
        /// Poses the agent through his Animator (state at a time in seconds), the way it plays at runtime: humanoid
        /// retargeting and the clips' root settings applied. (AnimationClip.SampleAnimation doesn't do that in the editor.)
        /// </summary>
        public static void PoseAt(Animator a, string state, float seconds)
        {
            var go = a.gameObject;
            var pos = go.transform.position; var rot = go.transform.rotation;
            bool rm = a.applyRootMotion; a.applyRootMotion = false;
            a.Rebind();
            var clip = ((AnimatorController)a.runtimeAnimatorController).layers[0].stateMachine.states.First(s => s.state.name == state).state.motion as AnimationClip;
            a.Play(state, 0, clip != null && clip.length > 0 ? Mathf.Clamp01(seconds / clip.length) : 0f);
            a.Update(0f);
            go.transform.SetPositionAndRotation(pos, rot);
            a.applyRootMotion = rm;
        }

        static AnimationClip LoadClip(string path, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => c.name == name);

        static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            foreach (var p in new[] { "Ready", "Walk", "Shoot" }) c.AddParameter(p, AnimatorControllerParameterType.Trigger);
            var layers = c.layers; layers[0].iKPass = true; c.layers = layers;   // looks at the player (and aims down at them)
            var sm = c.layers[0].stateMachine;
            var readyS = sm.AddState("Ready", new Vector3(300, 0)); readyS.motion = LoadClip(WalkPath, "Ready");
            var walkS = sm.AddState("Walk", new Vector3(300, 100)); walkS.motion = LoadClip(WalkPath, "Walk");
            var shootS = sm.AddState("Shoot", new Vector3(300, 200)); shootS.motion = LoadClip(ShootPath, "Shoot");
            sm.defaultState = readyS;
            void AnyTo(AnimatorState to, string trigger, float dur)
            {
                var t = sm.AddAnyStateTransition(to);
                t.AddCondition(AnimatorConditionMode.If, 0, trigger);
                t.hasExitTime = false; t.duration = dur; t.canTransitionToSelf = false;
            }
            AnyTo(readyS, "Ready", 0f);
            AnyTo(walkS, "Walk", 0.15f);
            AnyTo(shootS, "Shoot", 0.2f);
            AssetDatabase.SaveAssets();
            return c;
        }

        // ------------------------------------------------------------------ measuring the clips

        /// <summary>
        /// Walk length and distance; the rifle in the hand (barrel axis, up, muzzle) from the model's own pose, where
        /// he holds it level and pointing ahead. The shot raises it onto the player with IK (the downloaded
        /// "Shooting Gun" clip keeps the rifle hand at the hip, so it can't aim the rifle).
        /// </summary>
        static string Measure(StoryAgent agent, Transform rifle)
        {
            var anim = agent.animator;
            var t0 = agent.transform;
            var walk = LoadClip(WalkPath, "Walk");
            agent.walkSeconds = walk.length;
            agent.walkDistance = new Vector2(walk.averageSpeed.x, walk.averageSpeed.z).magnitude * walk.length;

            // every rifle mesh's bounding-box corners, in world space (model pose)
            var pts = new List<Vector3>();
            foreach (var mf in rifle.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds; var m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                    pts.Add(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, ((i & 4) >> 1) - 1))));
            }
            var c = pts.Aggregate(Vector3.zero, (a, p) => a + p) / pts.Count;
            // longest axis (power iteration on the covariance), pointing ahead of him
            var axis = t0.forward;
            for (int it = 0; it < 30; it++)
            {
                var next = Vector3.zero;
                foreach (var p in pts) { var d = p - c; next += d * Vector3.Dot(d, axis); }
                axis = next.normalized;
            }
            if (Vector3.Dot(axis, t0.forward) < 0) axis = -axis;
            var muzzle = pts.OrderByDescending(p => Vector3.Dot(p - c, axis)).First();
            muzzle = c + axis * Vector3.Dot(muzzle - c, axis);   // on the axis line
            var up = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            agent.barrelInHand = hand.InverseTransformDirection(axis);
            agent.upInHand = hand.InverseTransformDirection(up);
            var lh = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            agent.foregripDistance = Mathf.Clamp(Vector3.Dot(lh.position - hand.position, axis), 0.15f, 0.45f);

            float len = pts.Max(p => Vector3.Dot(p - c, axis)) - pts.Min(p => Vector3.Dot(p - c, axis));
            return $"walk: {agent.walkSeconds:F2} s, carries him {agent.walkDistance:F2} m; rifle {len:F2} m long, " +
                   $"barrel {axis:F2} (level {Vector3.Dot(axis, Vector3.up):F2}), support hand {agent.foregripDistance:F2} m up the barrel";
        }

        // ------------------------------------------------------------------ the pistol

        /// <summary>
        /// A compact service pistol built from boxes, in the right hand where the rifle's pistol grip was (same barrel
        /// direction and up, measured by <see cref="Measure"/>), with the muzzle flash (light + additive sprites).
        /// </summary>
        static string BuildPistol(StoryAgent agent, Dictionary<string, Material> mats)
        {
            var anim = agent.animator;
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 fwd = hand.TransformDirection(agent.barrelInHand).normalized;
            Vector3 up = Vector3.ProjectOnPlane(hand.TransformDirection(agent.upInHand), fwd).normalized;
            Vector3 right = Vector3.Cross(up, fwd);
            // the grip goes where his curled fingers are (the rifle's pistol grip in the model's pose)
            var fingers = new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightMiddleProximal,
                                  HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate,
                                  HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate }
                          .Select(b => anim.GetBoneTransform(b)).Where(t => t != null).Select(t => t.position).ToList();
            Vector3 gripAt = fingers.Count > 0 ? fingers.Aggregate(Vector3.zero, (x, y) => x + y) / fingers.Count : hand.position + fwd * 0.06f;
            Vector3 gripLocal = new Vector3(0, -0.07f, -0.022f);   // the Grip part's centre (below)
            Vector3 top = gripAt - up * gripLocal.y - fwd * gripLocal.z + up * PistolAbovePalm + fwd * PistolForward;

            var pistol = new GameObject("Pistol").transform;
            pistol.SetPositionAndRotation(top, Quaternion.LookRotation(fwd, up));
            pistol.SetParent(hand, true);
            var metal = mats["Pistol"];
            void Part(string n, Vector3 c, Vector3 size, float tiltX = 0f, PrimitiveType type = PrimitiveType.Cube)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = n;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(pistol, false);
                go.transform.localPosition = c;
                go.transform.localRotation = Quaternion.Euler(tiltX, 0, 0);
                go.transform.localScale = size;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = metal; r.shadowCastingMode = ShadowCastingMode.On;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                r.renderingLayerMask |= 1u << 5;
            }
            // local: z = barrel, y = up; origin on the bore line above the grip
            Part("Slide", new Vector3(0, 0.004f, 0.045f), new Vector3(0.028f, 0.032f, 0.19f));
            Part("Frame", new Vector3(0, -0.02f, 0.06f), new Vector3(0.025f, 0.018f, 0.14f));
            Part("Grip", gripLocal, new Vector3(0.027f, 0.11f, 0.046f), -16f);
            Part("Trigger Guard", new Vector3(0, -0.047f, 0.035f), new Vector3(0.008f, 0.006f, 0.05f));
            Part("Trigger Guard Front", new Vector3(0, -0.037f, 0.058f), new Vector3(0.008f, 0.022f, 0.006f));
            Part("Trigger", new Vector3(0, -0.034f, 0.028f), new Vector3(0.005f, 0.018f, 0.005f), 12f);
            Part("Front Sight", new Vector3(0, 0.023f, 0.13f), new Vector3(0.004f, 0.007f, 0.006f));
            Part("Rear Sight", new Vector3(0, 0.023f, -0.04f), new Vector3(0.022f, 0.007f, 0.006f));
            Part("Barrel", new Vector3(0, 0.004f, 0.142f), new Vector3(0.012f, 0.006f, 0.012f), 90f, PrimitiveType.Cylinder);

            // muzzle flash: a light and three crossed additive sprites (one facing ahead, two along the barrel)
            var flash = new GameObject("Muzzle Flash").transform;
            flash.SetParent(pistol, false);
            flash.localPosition = new Vector3(0, 0.004f, 0.15f);
            var fl = flash.gameObject.AddComponent<Light>();
            fl.type = LightType.Point; fl.color = new Color(1f, 0.75f, 0.4f); fl.intensity = 14f; fl.range = 8f;
            fl.shadows = LightShadows.None; fl.lightmapBakeType = LightmapBakeType.Realtime; fl.enabled = false;
            agent.muzzleFlash = fl;
            var vis = new GameObject("Muzzle Flash Sprites").transform;
            vis.SetParent(flash, false);
            var fmat = MuzzleFlashMaterial();
            void Sprite(string n, Vector3 pos, Quaternion rot, Vector3 size)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = n;
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(vis, false);
                q.transform.localPosition = pos; q.transform.localRotation = rot; q.transform.localScale = size;
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = fmat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            Sprite("Front", new Vector3(0, 0, 0.03f), Quaternion.identity, new Vector3(0.34f, 0.34f, 1f));
            Sprite("Side A", new Vector3(0, 0, 0.12f), Quaternion.Euler(0, 90, 0), new Vector3(0.3f, 0.13f, 1f));
            Sprite("Side B", new Vector3(0, 0, 0.12f), Quaternion.Euler(0, 90, 90), new Vector3(0.3f, 0.13f, 1f));
            vis.gameObject.SetActive(false);
            agent.muzzleFlashVisual = vis.gameObject;
            agent.gun = pistol;
            EditorUtility.SetDirty(agent);
            return $"pistol built in the right hand (barrel {fwd:F2}, grip {Vector3.Distance(gripAt, hand.position):F2} m from the wrist, {fingers.Count} finger bones), muzzle flash light + sprites";
        }

        // tuned from the preview shots (VXR > Story > Agent Preview Shots)
        const float PistolAbovePalm = 0f, PistolForward = 0f;

        // bump to regenerate the flash texture
        const string FlashTexVersion = "2";
        static bool TexVersion(string texPath)
        {
            var ti = AssetImporter.GetAtPath(texPath);
            return ti == null || ti.userData != FlashTexVersion;
        }

        static Material MuzzleFlashMaterial()
        {
            string texPath = $"{Root}/Textures/Agent_MuzzleFlash.png";
            if (!System.IO.File.Exists(texPath) || AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null || TexVersion(texPath))
            {
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                var rnd = new System.Random(7);
                var spikes = Enumerable.Range(0, 7).Select(_ => (a: (float)(rnd.NextDouble() * Mathf.PI * 2), w: 0.08f + (float)rnd.NextDouble() * 0.1f, l: 0.6f + (float)rnd.NextDouble() * 0.4f)).ToArray();
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                        float core = Mathf.Exp(-r * r / 0.06f), glow = Mathf.Exp(-r * r / 0.25f) * 0.6f, spike = 0;
                        foreach (var sp in spikes)
                        {
                            float d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, sp.a * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                            spike = Mathf.Max(spike, Mathf.Exp(-d * d / (sp.w * sp.w)) * Mathf.Clamp01(1 - r / sp.l));
                        }
                        float v = Mathf.Clamp01(core + glow + spike * 0.9f) * Mathf.Clamp01((1 - r) * 3f);
                        var c = Color.Lerp(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.95f, 0.8f), Mathf.Clamp01(core * 1.5f + spike * 0.3f)) * v;
                        c.a = v;
                        tex.SetPixel(x, y, c);
                    }
                System.IO.File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
                ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.alphaIsTransparency = true;
                ti.userData = FlashTexVersion;
                ti.SaveAndReimport();
            }
            string path = $"{Root}/Agent_MuzzleFlash.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("Universal Render Pipeline/Unlit");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", new Color(3.5f, 3.1f, 2.6f, 1f));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);   // transparent, additive
            m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ where he appears

        static string PlacePoints(StoryAgent agent, Seat seat, Transform parent)
        {
            var log = new System.Text.StringBuilder();
            Vector3 eye = seat.eyePoint.position;
            Vector3 fwd = Vector3.ProjectOnPlane(seat.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            if (robot != null && Mathf.Abs(robot.transform.position.y - eye.y) > 2.5f) robot = null;
            // the room's floor: under the robot's chair edge / behind the bench (not under the table)
            float floorY = robot != null ? robot.transform.position.y : Floor(eye - fwd * 0.9f, float.NaN);
            if (float.IsNaN(floorY)) floorY = eye.y - 1.2f;
            log.AppendLine($"floor at y {floorY:F2}");

            Transform Point(string name, Vector3 pos, Vector3 faceTo)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                var d = faceTo - pos; d.y = 0;
                t.SetPositionAndRotation(pos, Quaternion.LookRotation(d.sqrMagnitude > 1e-4f ? d.normalized : -fwd, Vector3.up));
                return t;
            }

            // 1. stop: beside the table, a little ahead of the player and off to one side, about 1.4 m away, with a
            //    clear walk up to it from behind (he comes up the hall, past the player)
            float dist = Mathf.Clamp(agent.walkDistance, 0.8f, 4f);
            Vector3? stop = null, from = null;
            foreach (float r in new[] { 1.45f, 1.6f, 1.3f, 1.75f })
            {
                foreach (float a in new[] { -60f, 60f, -50f, 50f, -70f, 70f, -80f, 80f, -40f, 40f })
                {
                    var p = eye + Quaternion.AngleAxis(a, Vector3.up) * fwd * r;
                    var f = FloorNear(p, floorY);
                    if (f == null || !Clear(f.Value)) continue;
                    foreach (float turn in new[] { 0f, 15f, -15f, 30f, -30f, 45f, -45f })
                    {
                        var dir = Quaternion.AngleAxis(turn, Vector3.up) * fwd;   // walking up the hall's direction
                        var w = FloorNear(f.Value - dir * dist, floorY);
                        if (w == null || Blockers(w.Value, f.Value) != null) continue;
                        stop = f; from = w;
                        log.AppendLine($"stop: {a:0} deg, {r:F2} m from the player at {f.Value:F2}; walks up from {w.Value:F2} (turned {turn:0} deg)");
                        break;
                    }
                    if (stop != null) break;
                }
                if (stop != null) break;
            }
            if (stop == null)
            {
                stop = new Vector3(eye.x, floorY, eye.z) + fwd * 0.6f - right * 1.2f;
                from = stop.Value - fwd * dist;
                log.AppendLine("WARNING: no clear stop + walk beside the table; using a default (check AAD Agent Points)");
            }
            agent.stopAt = Point("Stop At", stop.Value, eye);
            agent.walkFrom = Point("Walk From", from.Value, stop.Value);

            // 2. down the hall behind the player: far, then nearer (each blink he's closer). Turn round and he's there.
            // grid search: on the bare floor (not on the chairs and pallets), clear, in sight; closest to the wanted distance
            Vector3? Hall(float want, float min, float max, string label)
            {
                Vector3? best = null; float bestScore = float.MaxValue; float bd = 0, bx = 0;
                for (float d = min; d <= max; d += 0.25f)
                    for (float x = -1.8f; x <= 1.8f; x += 0.3f)
                    {
                        var p = new Vector3(eye.x, floorY, eye.z) - fwd * d + right * x;
                        var f = FloorNear(p, floorY, 0.05f);
                        if (f == null || !Clear(f.Value) || !Visible(eye, f.Value + Vector3.up * 1.6f)) continue;
                        float score = Mathf.Abs(d - want) + Mathf.Abs(x) * 0.5f;
                        if (score < bestScore) { bestScore = score; best = f; bd = d; bx = x; }
                    }
                log.AppendLine(best != null ? $"{label}: {bd:F1} m behind the player, {bx:+0.0;-0.0} m to the side at {best.Value:F2}"
                                            : $"WARNING: no clear, visible spot for {label} in the hall");
                return best;
            }
            var far = Hall(7f, 5.5f, 10f, "hall, far");
            var near = Hall(3.5f, 2.5f, 4.75f, "hall, near");
            agent.appearPoints = new[] { far, near }.Where(p => p != null)
                                   .Select((p, i) => Point($"Appear {i + 1} (hall)", p.Value, eye)).ToArray();
            return log.ToString().TrimEnd();
        }

        static bool IsPlayerOrAgent(Collider c) =>
            c.isTrigger || c.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null || c.GetComponentInParent<StoryAgent>(true) != null ||
            c.GetComponentInParent<RecordData>() != null || c.GetComponentInParent<Flashlight>() != null;

        static float Floor(Vector3 from, float fallback)
        {
            var hits = Physics.RaycastAll(from + Vector3.up * 0.2f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
            var h = hits.Where(x => !IsPlayerOrAgent(x.collider)).OrderBy(x => x.distance).Select(x => (float?)x.point.y).FirstOrDefault();
            return h ?? float.NaN;
        }

        /// <summary>The floor under p (looking down from head height), if it's at the room's floor level.</summary>
        static Vector3? FloorNear(Vector3 p, float floorY, float tolerance = 0.12f)
        {
            var top = new Vector3(p.x, floorY + 1.9f, p.z);
            var hits = Physics.RaycastAll(top, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
                              .Where(x => !IsPlayerOrAgent(x.collider)).OrderBy(x => x.distance).ToArray();
            if (hits.Length == 0) return null;
            var y = hits[0].point.y;
            return Mathf.Abs(y - floorY) < tolerance ? new Vector3(p.x, y, p.z) : (Vector3?)null;   // first thing below is a table/crate = not floor
        }

        static bool Clear(Vector3 feet)
        {
            var cols = Physics.OverlapCapsule(feet + Vector3.up * 0.35f, feet + Vector3.up * 1.7f, 0.3f, ~0, QueryTriggerInteraction.Ignore);
            return cols.All(IsPlayerOrAgent);
        }

        /// <summary>What's in the way of walking from a to b (standing there included), or null if it's clear.</summary>
        static string Blockers(Vector3 a, Vector3 b)
        {
            var d = b - a; float len = d.magnitude;
            var cols = Physics.OverlapCapsule(a + Vector3.up * 0.35f, a + Vector3.up * 1.7f, 0.25f, ~0, QueryTriggerInteraction.Ignore).ToList();
            cols.AddRange(Physics.CapsuleCastAll(a + Vector3.up * 0.35f, a + Vector3.up * 1.7f, 0.25f, d / len, len, ~0, QueryTriggerInteraction.Ignore).Select(h => h.collider));
            var names = cols.Where(c => !IsPlayerOrAgent(c)).Select(c => c.name).Distinct().ToList();
            return names.Count == 0 ? null : string.Join(", ", names);
        }

        static bool Visible(Vector3 eye, Vector3 p)
        {
            var d = p - eye;
            var hits = Physics.RaycastAll(eye, d.normalized, d.magnitude - 0.1f, ~0, QueryTriggerInteraction.Ignore);
            return hits.All(h => IsPlayerOrAgent(h.collider) || h.collider.GetComponentInParent<StoryRobot>() != null);
        }

        static GameObject Find(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                  .Where(t => t.name == name && t.parent == null).Select(t => t.gameObject).FirstOrDefault();
    }
}
