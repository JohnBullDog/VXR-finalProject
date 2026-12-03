using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// VXR > Story > Add Firefly Hint: puts one firefly swarm per story track in the open scene ("Firefly Hints") and gives
    /// them to the Story Director, so after the player hasn't played a record for a while each track's next record gets
    /// fireflies, slightly tinted by track (see <see cref="TrackTint"/>). Run it again after adding or renaming tracks.
    /// </summary>
    public static class FireflySetup
    {
        const string MatPath = "Assets/Environment/FX/Firefly.mat";

        [MenuItem("VXR/Story/Add Firefly Hint", false, 26)]
        public static void Menu()
        {
            Debug.Log("[Fireflies] " + Run());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        public static void Batch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                Debug.Log("[Fireflies] " + Run());
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Fireflies] BATCH OK, scene saved");
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Run()
        {
            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            if (director == null) throw new System.Exception("No Story Director in the open scene.");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                var sh = Shader.Find("VXR/Firefly");
                if (sh == null) throw new System.Exception("Shader VXR/Firefly not found.");
                mat = new Material(sh) { name = "Firefly" };
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            mat.SetColor("_Color", new Color(0.85f, 1f, 0.35f, 1f));
            mat.SetFloat("_Intensity", 2.5f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);

            // one swarm per track, each with a slight tint of its own (the base glow is yellow-green)
            foreach (var old in Object.FindObjectsByType<FireflyHint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (old != null && old.transform.parent == null || old.name == "Firefly Hint") Undo.DestroyObjectImmediate(old.gameObject);
            var rootGo = GameObject.Find("Firefly Hints");
            if (rootGo != null) Undo.DestroyObjectImmediate(rootGo);
            rootGo = new GameObject("Firefly Hints");
            Undo.RegisterCreatedObjectUndo(rootGo, "Add Firefly Hints");

            var tracks = director.trackStory != null ? director.trackStory.tracks.Select(t => t.name).ToList() : new System.Collections.Generic.List<string> { "Story" };
            var swarms = new FireflyHint[tracks.Count];
            for (int i = 0; i < tracks.Count; i++)
            {
                var go = new GameObject("Fireflies - " + tracks[i]);
                go.transform.SetParent(rootGo.transform, false);
                var hint = go.AddComponent<FireflyHint>();
                hint.material = mat;
                hint.color = TrackTint(tracks[i]);
                var lg = new GameObject("Glow");
                lg.transform.SetParent(go.transform, false);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = hint.color;
                l.range = 1.2f;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                l.enabled = false;
                hint.glowLight = l;
                swarms[i] = hint;
            }

            Undo.RecordObject(director, "Firefly Hints");
            director.fireflies = swarms;
            if (director.fireflyHintSeconds <= 0f) director.fireflyHintSeconds = 90f;
            EditorUtility.SetDirty(director);
            return $"{swarms.Length} firefly swarms ({string.Join(", ", tracks)}) wired to {director.name}: they come after {director.fireflyHintSeconds:0} s without a record.";
        }

        /// <summary>
        /// A slight tint per track, all close to the firefly yellow-green so it reads as the same fireflies:
        /// Comply warm gold, Entity ember orange, Truth cool mint.
        /// </summary>
        public static Color TrackTint(string track)
        {
            switch (track.ToLowerInvariant())
            {
                case "comply": return new Color(1f, 0.9f, 0.35f);
                case "entity": return new Color(1f, 0.64f, 0.3f);
                case "truth":  return new Color(0.55f, 1f, 0.72f);
                default:       return new Color(0.85f, 1f, 0.35f);
            }
        }
    }
}
