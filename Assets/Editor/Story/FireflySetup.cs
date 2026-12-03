using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// VXR > Story > Add Firefly Hint: puts a Firefly Hint in the open scene and gives it to the Story Director, so
    /// fireflies gather around the next record after the player hasn't played one for a while.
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

            var hint = Object.FindFirstObjectByType<FireflyHint>(FindObjectsInactive.Include);
            if (hint == null)
            {
                var go = new GameObject("Firefly Hint");
                Undo.RegisterCreatedObjectUndo(go, "Add Firefly Hint");
                hint = go.AddComponent<FireflyHint>();
            }
            hint.material = mat;

            if (hint.glowLight == null)
            {
                var lg = new GameObject("Firefly Glow");
                lg.transform.SetParent(hint.transform, false);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.8f, 1f, 0.4f);
                l.range = 1.2f;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                l.enabled = false;
                hint.glowLight = l;
            }

            director.fireflies = hint;
            if (director.fireflyHintSeconds <= 0f) director.fireflyHintSeconds = 90f;
            EditorUtility.SetDirty(hint);
            EditorUtility.SetDirty(director);
            return $"Firefly Hint wired to {director.name}: fireflies after {director.fireflyHintSeconds:0} s without a record.";
        }
    }
}
