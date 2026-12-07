using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// Plays the Hallway and checks the back-room mannequin: seen through the glass door, and not moved by looking away
    /// from the hall; walking in knocks it over toward the player; it stays down while looked at and stands again once
    /// they look away; from inside, each look and look away puts it in a random unseen spot (move chance set to 1 for
    /// the test) at least keepAway from them; it doesn't fall a second time.
    /// Logs [MannequinCheck] lines, pictures Logs/vxr_mannequin_*.png.
    /// Unity.exe -projectPath . -executeMethod VXR.EditorTools.MannequinCheck.Batch (GUI: play mode)
    /// </summary>
    [InitializeOnLoad]
    public static class MannequinCheck
    {
        const string PendingKey = "vxr.mannequin.pending", ActiveKey = "vxr.mannequin.active", ExitKey = "vxr.mannequin.exit";
        static double _readyAt;
        static int _frame, _step, _last = -1, _looks;
        static float _t;
        static Vector3 _pos;

        static MannequinCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(PendingKey, false)) Arm();
        }

        [MenuItem("VXR/Story/Check Back Room Mannequin", false, 33)]
        public static void Menu() { SessionState.SetBool(PendingKey, true); Arm(); }
        public static void Batch() { SessionState.SetBool(PendingKey, true); SessionState.SetBool(ExitKey, true); Arm(); }

        static void Arm() { _readyAt = EditorApplication.timeSinceStartup + 5.0; EditorApplication.update -= Later; EditorApplication.update += Later; }

        static void Later()
        {
            if (EditorApplication.timeSinceStartup < _readyAt || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= Later;
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            if (EditorSceneManager.GetActiveScene().path != "Assets/Scenes/Hallway.unity")
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            }
            SessionState.SetBool(ActiveKey, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Hallway.unity");
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (s == PlayModeStateChange.EnteredPlayMode) { _frame = 0; _step = 0; _looks = 0; EditorApplication.update += Tick; }
            if (s == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(ActiveKey);
                EditorSceneManager.playModeStartScene = null;
                Debug.Log("[MannequinCheck] finished");
                if (SessionState.GetBool(ExitKey, false)) { SessionState.EraseBool(ExitKey); EditorApplication.Exit(0); }
            }
        }

        static void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying || Time.frameCount == _last) return;
                _last = Time.frameCount; _frame++;
                if (_frame < 10) return;
                var m = Object.FindFirstObjectByType<CreepyMannequin>(FindObjectsInactive.Include);
                if (m == null) { if (_frame > 300) throw new System.Exception("no CreepyMannequin in the Hallway"); return; }
                var head = Camera.main.transform;
                var mp = m.transform.position;
                switch (_step)
                {
                    case 0:   // in the hall, looking at it through the glass door
                        m.moveChance = 1f;
                        Stand(head, new Vector3(-1.0f, 0f, 25.9f), mp);
                        Log($"player in the hall outside the glass door, {Flat(head.position - mp):F1} m from it");
                        _t = Time.time; _step++; break;
                    case 1:
                        if (Time.time - _t < 0.8f) break;
                        Log($"  through the glass: seen {m.Seen} (want True)");
                        Shot("vxr_mannequin_door", head.position, mp + Vector3.up * 1.0f);
                        Turn(head, mp, 180f);
                        _t = Time.time; _step++; break;
                    case 2:
                        if (Time.time - _t < 0.8f) break;
                        Log($"  looked away from the hall: moves {m.Moves} (want 0: it stays by the door until you're inside)");
                        _pos = mp;
                        Stand(head, new Vector3(-1.0f, 0f, 27.3f), new Vector3(-1.0f, 0f, 31f));   // walk in, looking ahead
                        Log($"walked in through the door: {Flat(head.position - mp):F2} m from it");
                        _t = Time.time; _step++; break;
                    case 3:
                        if (Time.time - _t < 1.3f) break;
                        var lay = Bounds(m.gameObject).center - _pos; lay.y = 0f;
                        var toP = head.position - _pos; toP.y = 0f;
                        Log($"  fell: down {m.IsDown} (want True), toward the player: {Vector3.Angle(lay, toP):F0} deg off (want small)");
                        var headEnd = m.transform.TransformPoint(Vector3.up * 1.6f);   // its head (the model stands on its origin)
                        Log($"  its head is {Flat(headEnd - head.position):F2} m from the player, its feet {Flat(m.transform.position - head.position):F2} m (want head nearer), head height {headEnd.y - mp.y:F2} m");
                        Shot("vxr_mannequin_fallen", head.position + Vector3.up * 0.3f - toP.normalized * 0.4f, Bounds(m.gameObject).center);
                        // it lies at the player's feet; the test camera can't look down, so step back and look at it
                        var lying = Bounds(m.gameObject).center;
                        var back = head.position - lying; back.y = 0f;
                        Stand(head, lying + back.normalized * 2.2f, lying);
                        _t = Time.time; _step++; break;
                    case 4:
                        if (Time.time - _t < 2f) break;
                        Log($"  looked at for 2 s: still down {m.IsDown} (want True)");
                        Turn(head, mp, 180f);
                        _t = Time.time; _step++; break;
                    case 5:
                        if (Time.time - _t < 1f) break;
                        Log($"  looked away: standing again {!m.IsDown} (want True)");
                        Stand(head, new Vector3(-0.7f, 0f, 28.3f), m.transform.position);
                        _t = Time.time; _step++; break;
                    case 6:   // inside: look at it, then away
                        if (Time.time - _t < 0.8f) break;
                        Log($"look {_looks + 1} from inside: seen {m.Seen}");
                        _pos = m.transform.position;
                        Turn(head, m.transform.position, 180f);
                        _t = Time.time; _step++; break;
                    case 7:
                        if (Time.time - _t < 0.8f) break;
                        var np = m.transform.position;
                        Log($"  looked away: moves {m.Moves}, now at ({np.x:F2}, {np.z:F2}), {Flat(np - _pos):F1} m from before, " +
                            $"{Flat(np - head.position):F1} m from the player (want >= {m.keepAway}), seen {m.Seen} (want False)");
                        Turn(head, np, 0f);
                        if (_looks == 3) Shot("vxr_mannequin_moved", head.position, np + Vector3.up * 1.0f);
                        _looks++; _t = Time.time; _step = _looks < 4 ? 6 : 8; break;
                    case 8:   // walk right up to it again
                        if (Time.time - _t < 0.8f) break;
                        var away = (new Vector3(head.position.x, mp.y, head.position.z) - mp).normalized;
                        Stand(head, mp + away * 0.7f, mp);
                        _t = Time.time; _step++; break;
                    case 9:
                        if (Time.time - _t < 1.5f) break;
                        Log($"walked up again ({Flat(head.position - mp):F2} m): down {m.IsDown} (want False, it only falls once)");
                        _step = 99; break;
                    case 99:
                        EditorApplication.update -= Tick; EditorApplication.ExitPlaymode(); _step = 100; break;
                }
            }
            catch (System.Exception e) { Debug.LogError("[MannequinCheck] " + e); EditorApplication.update -= Tick; EditorApplication.ExitPlaymode(); }
        }

        /// <summary>Moves the rig so the head stands at <paramref name="at"/> (x, z), looking at <paramref name="look"/>.</summary>
        static void Stand(Transform head, Vector3 at, Vector3 look)
        {
            var rig = head.root;
            rig.position += new Vector3(at.x - head.position.x, 0f, at.z - head.position.z);
            Turn(head, look, 0f);
        }

        /// <summary>Turns the rig about the head so it looks at <paramref name="look"/>, plus <paramref name="extra"/> degrees.</summary>
        static void Turn(Transform head, Vector3 look, float extra)
        {
            var rig = head.root;
            var want = new Vector3(look.x - head.position.x, 0f, look.z - head.position.z);
            var fwd = new Vector3(head.forward.x, 0f, head.forward.z);
            float a = Vector3.SignedAngle(fwd, want, Vector3.up) + extra;
            rig.RotateAround(head.position, Vector3.up, a);
            Physics.SyncTransforms();
        }

        static void Shot(string name, Vector3 pos, Vector3 look)
        {
            var lightGo = new GameObject("Check Light"); var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.range = 6f; l.intensity = 2f; lightGo.transform.position = pos + Vector3.up * 0.3f;
            BackRoomSurvey.Shot(name, pos, look);
            Object.DestroyImmediate(lightGo);
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
        static void Log(string m) => Debug.Log("[MannequinCheck] " + m);
    }
}
