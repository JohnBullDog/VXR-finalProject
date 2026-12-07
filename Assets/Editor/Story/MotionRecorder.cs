using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// VXR > Story > Record Character Moves: plays the Hallway and records each ending's moving character
    /// (the Escape walk, the Rampage run, the agent's walk) at a steady 30 fps from the player's seat and from a
    /// camera following alongside, to Logs/vxr_rec_&lt;name&gt;/ (frames plus a track.csv of where the body and hips were
    /// each frame). Tools/make_rec_videos.ps1 (or ffmpeg) turns the frames into videos.
    /// Batch (editor window, no -batchmode): -executeMethod VXR.EditorTools.Story.MotionRecorder.Batch
    /// </summary>
    [InitializeOnLoad]
    public static class MotionRecorder
    {
        const string QueueKey = "vxr.motionrec.queue", ExitKey = "vxr.motionrec.exit", PendingKey = "vxr.motionrec.pending";
        static readonly string[] All = { "escape", "rampage", "agent" };
        const int W = 640, H = 400, Fps = 30;

        static string _name;
        static int _frame;
        static bool _running, _done;
        static Transform _subject, _eye;
        static Animator _anim;
        static Camera _eyeCam, _sideCam;
        static RenderTexture _rt;
        static Texture2D _img;
        static StringBuilder _csv;
        static Vector3 _sidePos;
        static string _dir;
        static float _maxSeconds;

        static MotionRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(PendingKey, false)) WaitThenStart();
        }

        [MenuItem("VXR/Story/Record Character Moves", false, 27)]
        public static void Menu() { SessionState.SetString(QueueKey, string.Join(",", All)); Next(); }

        public static void Batch()
        {
            var only = System.Environment.GetEnvironmentVariable("VXR_REC");
            SessionState.SetString(QueueKey, string.IsNullOrEmpty(only) ? string.Join(",", All) : only);
            SessionState.SetBool(ExitKey, true);
            SessionState.SetBool(PendingKey, true);
            WaitThenStart();
        }

        static int _wait;
        static void WaitThenStart() { _wait = 0; EditorApplication.update -= Later; EditorApplication.update += Later; }
        static void Later()
        {
            if (++_wait < 300 || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= Later;
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            Next();
        }

        static void Next()
        {
            var q = SessionState.GetString(QueueKey, "");
            if (string.IsNullOrEmpty(q))
            {
                if (SessionState.GetBool(ExitKey, false)) { SessionState.EraseBool(ExitKey); EditorApplication.Exit(0); }
                return;
            }
            EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode && !string.IsNullOrEmpty(SessionState.GetString(QueueKey, "")))
            {
                var q = new List<string>(SessionState.GetString(QueueKey, "").Split(','));
                _name = q[0]; q.RemoveAt(0);
                SessionState.SetString(QueueKey, string.Join(",", q));
                _frame = 0; _running = false; _done = false;
                EditorApplication.update += Tick;
            }
            if (s == PlayModeStateChange.EnteredEditMode && _name != null)
            {
                _name = null;
                Time.captureFramerate = 0;
                EditorApplication.delayCall += Next;
            }
        }

        static void Tick()
        {
            try { Step(); }
            catch (System.Exception e) { Debug.LogError("[MotionRecorder] " + e); Finish(); }
        }

        static int _lastFrame = -1;
        static void Step()
        {
            if (!EditorApplication.isPlaying) return;
            if (Time.frameCount == _lastFrame) return;   // once per game frame
            _lastFrame = Time.frameCount;
            _frame++;
            if (_frame == 10) Setup();
            if (!_running) return;
            Capture();
            if (_done || Time.timeSinceLevelLoad > _maxSeconds) Finish();
        }

        static void Setup()
        {
            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            director.StopAllCoroutines();
            var seat = Object.FindFirstObjectByType<Seat>(FindObjectsInactive.Include);
            _eye = seat != null && seat.eyePoint != null ? seat.eyePoint : Camera.main.transform;

            IEnumerator run;
            switch (_name)
            {
                case "escape":
                    var e = director.escapeWay; e.startSeconds = Mathf.Min(e.startSeconds, 8f);
                    e.robot.Trigger("Stand");   // as in the ending: it stands up at the start of its line
                    _subject = e.robot.transform; _anim = e.robot.animator;
                    run = Wrap(e.ClearTheWay(), () => !e.IsBusy, 2f); _maxSeconds = 60f; break;
                case "rampage":
                    var r = director.rampage;
                    _subject = r.robot.transform; _anim = r.robot.animator;
                    run = Wrap(r.Rampage(director), null, 0.5f); _maxSeconds = 40f; break;
                default:
                    var a = director.agent; a.firstBlinkAt = 0.5f;
                    a.aimTarget = _eye;   // the player is in the seat in the ending (the rig here is at the hall's start)
                    _subject = a.transform; _anim = a.animator;
                    run = Wrap(a.Silence(director), null, 0.5f); _maxSeconds = 50f; break;
            }

            _dir = $"Logs/vxr_rec_{_name}";
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
            Directory.CreateDirectory(_dir);
            _csv = new StringBuilder("frame,t,x,y,z,yaw,hipsX,hipsY,hipsZ,state\n");

            _eyeCam = MakeCam("Rec Eye", 80f);
            _sideCam = MakeCam("Rec Side", 55f);
            _rt = new RenderTexture(W, H, 24);
            _img = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            _sidePos = Vector3.zero;

            // light it for the recording (the hallway is dark on purpose)
            var l = new GameObject("Rec Light").AddComponent<Light>();
            l.type = LightType.Directional; l.intensity = 0.6f; l.transform.rotation = Quaternion.Euler(60, 30, 0);
            RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.38f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;

            Time.captureFramerate = Fps;
            director.StartCoroutine(run);
            _running = true;
            Debug.Log($"[MotionRecorder] recording {_name}: {_subject.name} from {_subject.position}");
        }

        static IEnumerator Wrap(IEnumerator inner, System.Func<bool> doneWhen, float tail)
        {
            yield return inner;
            if (doneWhen != null) for (float w = 0; !doneWhen() && w < 30f; w += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(tail);
            _done = true;
        }

        static Camera MakeCam(string n, float fov)
        {
            var c = new GameObject(n).AddComponent<Camera>();
            c.fieldOfView = fov; c.nearClipPlane = 0.05f; c.farClipPlane = 80f; c.enabled = false;
            return c;
        }

        static void Capture()
        {
            Vector3 body = _subject.position;
            Transform hipsT = _anim != null && _anim.isHuman ? _anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            Vector3 hips = hipsT != null ? hipsT.position : body;
            Vector3 focus = new Vector3(hips.x, body.y + 1.1f, hips.z);

            // from the player's seat, turned to the character
            _eyeCam.transform.SetPositionAndRotation(_eye.position, Quaternion.LookRotation(focus - _eye.position, Vector3.up));
            // alongside: 3.5 m off to its right, smoothed so the camera doesn't hide snaps
            Vector3 right = Vector3.Cross(Vector3.up, _subject.forward).normalized;
            Vector3 want = body + right * 3.5f + Vector3.up * 1.4f;
            _sidePos = _sidePos == Vector3.zero ? want : Vector3.Lerp(_sidePos, want, 0.08f);
            _sideCam.transform.SetPositionAndRotation(_sidePos, Quaternion.LookRotation(focus - _sidePos, Vector3.up));

            Grab(_eyeCam, 0); Grab(_sideCam, W);
            File.WriteAllBytes($"{_dir}/f_{_frame:D5}.jpg", _img.EncodeToJPG(80));

            string state = "";
            if (_anim != null && _anim.runtimeAnimatorController != null)
            {
                var ci = _anim.GetCurrentAnimatorClipInfo(0);
                state = ci.Length > 0 && ci[0].clip != null ? ci[0].clip.name : "";
            }
            _csv.AppendLine(string.Join(",", _frame, Time.timeSinceLevelLoad.ToString("F3"),
                body.x.ToString("F3"), body.y.ToString("F3"), body.z.ToString("F3"), _subject.eulerAngles.y.ToString("F1"),
                hips.x.ToString("F3"), hips.y.ToString("F3"), hips.z.ToString("F3"), state));
        }

        static void Grab(Camera c, int x)
        {
            c.targetTexture = _rt; c.Render(); c.targetTexture = null;
            RenderTexture.active = _rt;
            _img.ReadPixels(new Rect(0, 0, W, H), x, 0);
            _img.Apply();
            RenderTexture.active = null;
        }

        static void Finish()
        {
            EditorApplication.update -= Tick;
            if (_csv != null && _dir != null) File.WriteAllText($"{_dir}/track.csv", _csv.ToString());
            Debug.Log($"[MotionRecorder] {_name} done: {_frame} frames -> {_dir}");
            _running = false; _csv = null;
            Time.captureFramerate = 0;
            if (_rt != null) Object.DestroyImmediate(_rt);
            EditorApplication.ExitPlaymode();
        }
    }
}
