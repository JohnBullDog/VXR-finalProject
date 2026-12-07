using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// VXR > Story > Set Up Robot Walking: re-imports the robot's clips (walk/run cycles and the leap stepping on the
    /// spot so the scripts carry it along its path), rebuilds its Animator (Walk, Run, StandStill...) and saves the
    /// Hallway. Put a Mixamo walk in Characters/Robot/Animations/Robot_Walk_Loop.fbx first for a real walk.
    /// Batch: -executeMethod VXR.EditorTools.Story.RobotWalkSetup.Batch
    /// </summary>
    public static class RobotWalkSetup
    {
        [MenuItem("VXR/Story/Set Up Robot Walking", false, 25)]
        public static void Menu() => Debug.Log("[RobotWalk] " + Run());

        public static void Batch()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            Debug.Log("[RobotWalk] " + Run());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
        }

        static string Run()
        {
            var msg = RobotModelSetup.RebuildAnimationsQuiet();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Characters/Robot/Animations" }))
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<AnimationClip>())
                    if (!c.name.StartsWith("__preview"))
                        msg += $"\n  {c.name}: {c.length:F2}s loop={c.isLooping} avgSpeed={c.averageSpeed.magnitude:F2}";
            var way = Object.FindFirstObjectByType<EscapeWay>(FindObjectsInactive.Include);
            if (way != null)
            {
                Undo.RecordObject(way, "Robot walking");
                way.standStillTrigger = RobotModelSetup.StandStill;
                EditorUtility.SetDirty(way);
            }
            var rampage = Object.FindFirstObjectByType<RobotRampage>(FindObjectsInactive.Include);
            if (rampage != null)
            {
                Undo.RecordObject(rampage, "Robot walking");
                rampage.standStillTrigger = RobotModelSetup.StandStill;
                rampage.turnDegreesPerSecond = Mathf.Min(rampage.turnDegreesPerSecond, 300f);   // a turn, not a whip
                var scream = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Story/Theseus/Audio/SFX_RobotScream.wav");
                if (scream != null) rampage.roar = scream;
                EditorUtility.SetDirty(rampage);
            }
            EditorSceneManager.MarkAllScenesDirty();
            return msg;
        }
    }
}
