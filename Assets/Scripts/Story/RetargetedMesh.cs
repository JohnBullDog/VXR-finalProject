using System.Collections.Generic;
using UnityEngine;

namespace VXR.Story
{
    /// <summary>
    /// Shows a different humanoid model in place of a character without touching how it plays: the original rig keeps
    /// animating (its Animator, IK, the story scripts and their bone references are unchanged) with its own meshes hidden,
    /// and every frame, after everything else has moved it, each of its humanoid bones' turn away from its rest pose is
    /// copied onto the same bone of this model (in the character's own space, so the two rigs' bone axes needn't match),
    /// and the hips are put where the rig's hips are. Both models' rest poses should be the same (Mixamo: T-pose).
    /// Put on the replacement model's root, a child of the source rig, sized to it. Built by VXR > Story > Swap Robot Mesh.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class RetargetedMesh : MonoBehaviour
    {
        [Tooltip("The character's own Animator (keeps playing everything).")]
        public Animator source;
        [Tooltip("This model's humanoid avatar (from its import): which of its bones is which.")]
        public Avatar avatar;
        [Tooltip("The source's own renderers: kept hidden (scripts that show and hide the character switch them back on).")]
        public List<Renderer> hidden = new List<Renderer>();

        struct Pair { public Transform src, dst; public Quaternion fix; public int depth; }
        readonly List<Pair> _pairs = new List<Pair>();
        Transform _srcHips, _dstHips;

        void OnEnable()
        {
            _pairs.Clear();
            if (source == null || source.avatar == null || avatar == null || !source.avatar.isHuman || !avatar.isHuman)
            {
                Debug.LogWarning($"[RetargetedMesh] {name}: needs a humanoid source Animator and avatar", this);
                enabled = false;
                return;
            }
            var srcBones = Bones(source.avatar, source.transform);
            var dstBones = Bones(avatar, transform);
            var srcRest = RestLocals(source.avatar);
            var dstRest = RestLocals(avatar);
            foreach (var kv in dstBones)
            {
                if (!srcBones.TryGetValue(kv.Key, out var s)) continue;
                var d = kv.Value;
                // rest rotations in each character's own space; the copy keeps (dst rest) relative to (src rest)
                var sr = RestInRoot(s, source.transform, srcRest);
                var dr = RestInRoot(d, transform, dstRest);
                _pairs.Add(new Pair { src = s, dst = d, fix = Quaternion.Inverse(sr) * dr, depth = Depth(d) });
                if (kv.Key == "Hips") { _srcHips = s; _dstHips = d; }
            }
            _pairs.Sort((a, b) => a.depth.CompareTo(b.depth));   // parents before children
        }

        void LateUpdate()
        {
            foreach (var r in hidden) if (r != null && r.enabled) r.enabled = false;
            if (_pairs.Count == 0) return;
            Quaternion srcRoot = source.transform.rotation, dstRoot = transform.rotation, toSrc = Quaternion.Inverse(srcRoot);
            foreach (var p in _pairs)
                p.dst.rotation = dstRoot * (toSrc * p.src.rotation) * p.fix;
            if (_srcHips != null && _dstHips != null) _dstHips.position = _srcHips.position;
        }

        // humanName ("Hips", "LeftUpperArm"...) -> the bone's transform under root
        static Dictionary<string, Transform> Bones(Avatar a, Transform root)
        {
            var byName = new Dictionary<string, Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            var map = new Dictionary<string, Transform>();
            foreach (var h in a.humanDescription.human)
                if (byName.TryGetValue(h.boneName, out var t)) map[h.humanName] = t;
            return map;
        }

        static Dictionary<string, Quaternion> RestLocals(Avatar a)
        {
            var d = new Dictionary<string, Quaternion>();
            foreach (var b in a.humanDescription.skeleton) if (!d.ContainsKey(b.name)) d[b.name] = b.rotation;
            return d;
        }

        // the bone's rest rotation relative to the character root (walking up its parents, using each one's rest rotation)
        static Quaternion RestInRoot(Transform bone, Transform root, Dictionary<string, Quaternion> rest)
        {
            var q = Quaternion.identity;
            for (var t = bone; t != null && t != root; t = t.parent)
                q = (rest.TryGetValue(t.name, out var r) ? r : t.localRotation) * q;
            return q;
        }

        static int Depth(Transform t) { int n = 0; for (; t != null; t = t.parent) n++; return n; }
    }
}
