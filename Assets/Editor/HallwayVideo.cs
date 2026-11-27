using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VXR.EditorTools
{
    /// <summary>
    /// Puts a video screen on the BM86 portable computer on the desk: a glowing quad over its screen, a VideoPlayer
    /// rendering into a render texture, 3D audio from the computer, and an XR simple interactable (select = next clip).
    /// Clips: every .mp4/.mov/.webm in Assets/Videos, in name order.
    /// Runs as part of VXR > Set Up Baked Lighting; also VXR > Set Up Computer Screen.
    /// </summary>
    public static class HallwayVideo
    {
        const string ScenePath = "Assets/Scenes/Hallway.unity";
        const string VideoDir = "Assets/Videos/";
        const string RTPath = VideoDir + "ComputerScreen.renderTexture";
        const string MatPath = VideoDir + "ComputerScreen.mat";
        const string ComputerName = "BM86_Portable.001";

        // Screen face of the BM86 (measured from the model, world space): centre, outward normal, visible size
        static readonly Vector3 ScreenCenter = new Vector3(-0.592f, 0.043f, 23.551f);
        static readonly Vector3 ScreenNormal = new Vector3(0.42f, 0.27f, -0.86f);
        static readonly Vector2 ScreenSize = new Vector2(0.262f, 0.150f);
        const float SurfaceOffset = 0.004f;            // just in front of the glass
        const int RTWidth = 512, RTHeight = 320;

        [MenuItem("VXR/Set Up Computer Screen")]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log(Setup());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        public static string Setup()
        {
            Directory.CreateDirectory(VideoDir);
            var clips = Directory.GetFiles(VideoDir)
                .Where(f => new[] { ".mp4", ".mov", ".webm" }.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Select(f => AssetDatabase.LoadAssetAtPath<VideoClip>(f.Replace('\\', '/')))
                .Where(c => c != null).ToArray();

            // render texture + glowing (unlit) screen material
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RTPath);
            if (rt == null)
            {
                rt = new RenderTexture(RTWidth, RTHeight, 0, RenderTextureFormat.ARGB32) { name = "ComputerScreen", useMipMap = false };
                AssetDatabase.CreateAsset(rt, RTPath);
            }
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null) { mat = new Material(unlit); AssetDatabase.CreateAsset(mat, MatPath); }
            mat.shader = unlit;
            mat.SetTexture("_BaseMap", rt);
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            var old = GameObject.Find("Computer Screen");
            if (old) UnityEngine.Object.DestroyImmediate(old);

            var n = ScreenNormal.normalized;
            var up = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);           // a quad faces -Z
            go.name = "Computer Screen";
            UnityEngine.Object.DestroyImmediate(go.GetComponent<MeshCollider>());
            go.transform.SetPositionAndRotation(ScreenCenter + n * SurfaceOffset, Quaternion.LookRotation(-n, up));
            go.transform.localScale = new Vector3(ScreenSize.x, ScreenSize.y, 1f);
            var computer = GameObject.Find("Hallway")?.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ComputerName);
            if (computer != null) go.transform.SetParent(computer, true);

            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            GameObjectUtility.SetStaticEditorFlags(go, 0);

            var col = go.AddComponent<BoxCollider>();                          // for pointing/selecting
            col.size = new Vector3(1f, 1f, 0.05f);

            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;                                           // 3D: sound comes from the computer
            audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 0.6f;
            audio.maxDistance = 12f;
            audio.volume = 0.8f;

            var vp = go.AddComponent<VideoPlayer>();
            vp.playOnAwake = false;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = rt;
            vp.aspectRatio = VideoAspectRatio.FitInside;
            vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
            vp.controlledAudioTrackCount = 1;
            vp.EnableAudioTrack(0, true);
            vp.SetTargetAudioSource(0, audio);
            vp.isLooping = true;
            vp.waitForFirstFrame = true;
            vp.skipOnDrop = true;

            go.AddComponent<XRSimpleInteractable>();                           // point + trigger = next clip

            var screen = go.AddComponent<VXR.VideoScreen>();
            screen.clips = clips;
            screen.screen = r;
            screen.audioOut = audio;
            EditorUtility.SetDirty(go);
            return $"computer screen on {(computer ? computer.name : "(computer not found)")}: {clips.Length} clip(s): {string.Join(", ", clips.Select(c => c.name))}";
        }
    }
}
