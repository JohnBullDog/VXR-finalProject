using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Story > Swap Robot Mesh: shows the modified robot model (Characters/Robot/clanker (1).fbx, from the
    /// bot-replacement branch) in place of the desk robot's mesh in the Hallway, changing nothing else: the original
    /// robot keeps its Animator, animations, IK and every script reference, with its own meshes hidden, and the new
    /// model copies its pose each frame (<see cref="RetargetedMesh"/>). Materials as on the bot-replacement branch.
    /// Run again to redo it; Undo Swap puts the original mesh back.
    /// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod VXR.EditorTools.RobotMeshSwap.Batch
    /// </summary>
    public static class RobotMeshSwap
    {
        const string ScenePath = "Assets/Scenes/Hallway.unity";
        const string ModelPath = "Assets/Characters/Robot/clanker (1).fbx";
        const string MetalMat = "Assets/Characters/Robot/New Material.mat";
        const string RobotMat = "Assets/Characters/Robot/Robot.mat";
        const string ChildName = "Robot Mesh (clanker)";
        // which mesh got which material in the bot-replacement branch's scene (by the meshes' ids in the FBX)
        static readonly long[] MetalParts = { -4482573519750127894, -1268572380652989793 };
        static readonly long[] RobotParts = { -4150528445758918444, -3052583916384249547, 8921411935887384341 };

        [MenuItem("VXR/Story/Swap Robot Mesh", false, 29)]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorUtility.DisplayDialog("Swap Robot Mesh", Run(), "OK");
        }

        [MenuItem("VXR/Story/Swap Robot Mesh (Undo Swap)", false, 30)]
        public static void UndoMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var s = EditorSceneManager.OpenScene(ScenePath);
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            string msg = robot != null ? Remove(robot.animator.transform) : "no StoryRobot in the Hallway";
            EditorSceneManager.SaveScene(s);
            EditorUtility.DisplayDialog("Swap Robot Mesh", msg, "OK");
        }

        public static void Batch()
        {
            int code = 0;
            try { Debug.Log("[RobotMeshSwap] " + Run()); }
            catch (System.Exception e) { Debug.LogError("[RobotMeshSwap] failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Run()
        {
            var log = new System.Text.StringBuilder();
            var avatar = ImportAsHumanoid(log);
            if (avatar == null) return log.ToString();

            var scene = EditorSceneManager.OpenScene(ScenePath);
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            if (robot == null || robot.animator == null || robot.animator.avatar == null || !robot.animator.avatar.isHuman)
                return log.Append("No humanoid StoryRobot in the Hallway.").ToString();
            var rig = robot.animator.transform;
            Remove(rig);

            // the new model, inside the robot so it moves, hides and shows with it
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, rig);
            go.name = ChildName;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);   // it never animates itself
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = rig.gameObject.layer;

            // same size as the robot: match the hips height of the two models' rest poses
            float ratio = HipsHeight(robot.animator.avatar, SourceModel(robot.animator)) / HipsHeight(avatar, model);
            go.transform.localScale = Vector3.one * ratio;
            log.AppendLine($"size: x{ratio:F4} of its import (hips height matched)");

            // materials, as on the branch
            var metal = AssetDatabase.LoadAssetAtPath<Material>(MetalMat);
            var robotMat = AssetDatabase.LoadAssetAtPath<Material>(RobotMat);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var src = PrefabUtility.GetCorrespondingObjectFromSource(smr);
                if (src == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(src, out _, out long id)) continue;
                var m = MetalParts.Contains(id) ? metal : RobotParts.Contains(id) ? robotMat : null;
                if (m != null) { var ms = smr.sharedMaterials; for (int i = 0; i < ms.Length; i++) ms[i] = m; smr.sharedMaterials = ms; }
                smr.updateWhenOffscreen = true;   // its bounds follow the copied pose, not its own animation
                log.AppendLine($"  {smr.name}: {(m != null ? m.name : "its own material")}");
            }

            // the robot's own meshes: hidden (the rig under them keeps animating)
            var mine = new HashSet<Renderer>(go.GetComponentsInChildren<Renderer>(true));
            var hidden = rig.GetComponentsInChildren<Renderer>(true).Where(r => !mine.Contains(r) && (r is SkinnedMeshRenderer || r is MeshRenderer)).ToList();
            foreach (var r in hidden) r.enabled = false;

            var rt = go.AddComponent<RetargetedMesh>();
            rt.source = robot.animator;
            rt.avatar = avatar;
            rt.hidden = hidden;
            log.AppendLine($"hid the robot's own {hidden.Count} mesh(es): {string.Join(", ", hidden.Select(r => r.name))}");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.Append("saved " + ScenePath);
            return log.ToString();
        }

        static string Remove(Transform rig)
        {
            var old = rig.GetComponentsInChildren<RetargetedMesh>(true);
            if (old.Length == 0) return "no swapped mesh to remove";
            foreach (var r in old)
            {
                foreach (var h in r.hidden) if (h != null) h.enabled = true;
                Object.DestroyImmediate(r.gameObject);
            }
            return "original robot mesh restored";
        }

        static Avatar ImportAsHumanoid(System.Text.StringBuilder log)
        {
            var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (imp == null) { log.Append(ModelPath + " not found (it comes from the bot-replacement branch)."); return null; }
            if (imp.animationType != ModelImporterAnimationType.Human || imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel || imp.importAnimation)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = false;
                imp.SaveAndReimport();
            }
            var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) { log.Append("The model's humanoid avatar didn't build: check its rig in the import settings."); return null; }
            log.AppendLine("model imported as a humanoid (avatar OK)");
            return avatar;
        }

        static GameObject SourceModel(Animator a)
        {
            var path = AssetDatabase.GetAssetPath(a.avatar);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>The hips' height above the model's root in its rest pose, in world units at scale 1.</summary>
        static float HipsHeight(Avatar avatar, GameObject model)
        {
            var inst = (GameObject)Object.Instantiate(model);
            try
            {
                inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                inst.transform.localScale = Vector3.one;
                var anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
                anim.avatar = avatar;
                var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                return hips != null ? hips.position.y : 1f;
            }
            finally { Object.DestroyImmediate(inst); }
        }
    }
}
