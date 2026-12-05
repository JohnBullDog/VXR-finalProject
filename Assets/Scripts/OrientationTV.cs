using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace VXR
{
    /// <summary>
    /// The cell TV (first scene): plays the AAD orientation, one clip per section, then offers Continue (to the hallway)
    /// and Replay. After the movement section it stops until the player picks Teleport or Smooth on the panel under the
    /// screen (with the comfort vignette switch), which sets <see cref="GameSettings"/>; the pause menu can change both
    /// later. Point a controller at a button and pull the trigger.
    /// Built by VXR > Cell > Build Cell Scene; the clips come from Tools/MakeCellOrientation.py.
    /// </summary>
    public class OrientationTV : MonoBehaviour
    {
        public VideoScreen screen;
        [Tooltip("The orientation, in order.")]
        public VideoClip[] clips;
        [Tooltip("After this clip (0-based) the briefing waits for the movement choice.")]
        public int choiceAfterClip = 1;
        public float startDelay = 2.5f;

        [Header("Panels (world-space UI under the screen)")]
        public Canvas canvas;
        public GameObject choicePanel;
        public Button teleportButton, smoothButton, vignetteButton;
        public TMP_Text teleportLabel, smoothLabel, vignetteLabel;
        public GameObject endPanel;
        public Button continueButton, replayButton;
        [Tooltip("Shown once the player has finished the briefing before: jumps to Continue.")]
        public Button skipButton;

        [Header("Continue")]
        public string nextScene = "Hallway";
        public Story.ScreenFader fader;
        public float fadeSeconds = 1.2f;

        const string SeenKey = "vxr.orientation.completed";
        static readonly Color Picked = new Color(0.3f, 0.55f, 0.35f), Idle = new Color(0.16f, 0.18f, 0.18f);

        VideoPlayer _vp;
        bool _clipDone, _chosen, _leaving;
        Coroutine _run;

        void Start()
        {
            _vp = screen != null ? screen.GetComponent<VideoPlayer>() : null;
            if (_vp != null) _vp.loopPointReached += _ => _clipDone = true;
            EnsureUiInput();
            if (teleportButton) teleportButton.onClick.AddListener(() => Choose(false));
            if (smoothButton) smoothButton.onClick.AddListener(() => Choose(true));
            if (vignetteButton) vignetteButton.onClick.AddListener(() => { GameSettings.ComfortVignette = !GameSettings.ComfortVignette; RefreshChoice(); });
            if (continueButton) continueButton.onClick.AddListener(Continue);
            if (replayButton) replayButton.onClick.AddListener(Replay);
            if (skipButton) skipButton.onClick.AddListener(Skip);
            Replay();
        }

        public void Replay()
        {
            if (_leaving) return;
            if (_run != null) StopCoroutine(_run);
            _run = StartCoroutine(Run(0));
        }

        public void Skip()
        {
            if (_leaving) return;
            if (_run != null) StopCoroutine(_run);
            if (screen != null) screen.TurnOff();
            ShowEnd();
        }

        IEnumerator Run(int from)
        {
            Show(choicePanel, false); Show(endPanel, false);
            if (skipButton) skipButton.gameObject.SetActive(PlayerPrefs.GetInt(SeenKey, 0) == 1);
            if (from == 0 && startDelay > 0f) yield return new WaitForSeconds(startDelay);
            for (int i = from; clips != null && i < clips.Length; i++)
            {
                if (clips[i] == null) continue;
                _clipDone = false;
                screen.PlayVideo(clips[i], false);
                float guard = (float)clips[i].length + 3f;   // in case the end event is missed
                while (!_clipDone && guard > 0f) { guard -= Time.deltaTime; yield return null; }
                if (i == choiceAfterClip)
                {
                    _chosen = false;
                    RefreshChoice();
                    Show(choicePanel, true);
                    while (!_chosen) yield return null;
                    Show(choicePanel, false);
                }
            }
            ShowEnd();
        }

        void ShowEnd()
        {
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
            Show(choicePanel, false);
            if (skipButton) skipButton.gameObject.SetActive(false);
            Show(endPanel, true);
        }

        void Choose(bool smooth)
        {
            GameSettings.SmoothMotion = smooth;
            RefreshChoice();
            _chosen = true;
        }

        void RefreshChoice()
        {
            bool smooth = GameSettings.SmoothMotion;
            Tint(teleportButton, !smooth); Tint(smoothButton, smooth);
            if (vignetteLabel) vignetteLabel.text = "Comfort vignette: " + (GameSettings.ComfortVignette ? "ON" : "OFF");
        }

        static void Tint(Button b, bool on)
        {
            if (b != null && b.targetGraphic != null) b.targetGraphic.color = on ? Picked : Idle;
        }

        public void Continue()
        {
            if (_leaving) return;
            _leaving = true;
            StartCoroutine(Leave());
        }

        IEnumerator Leave()
        {
            Show(endPanel, false);
            if (screen != null) screen.TurnOff();
            if (fader != null) yield return fader.FadeOut(fadeSeconds);
            SceneManager.LoadScene(nextScene);
        }

        static void Show(GameObject go, bool on) { if (go != null) go.SetActive(on); }

        // world-space UI: an EventSystem with the XR UI input module, a tracked-device raycaster, and rays that may press UI
        void EnsureUiInput()
        {
            if (canvas != null)
            {
                if (canvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null) canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
                if (Camera.main != null) canvas.worldCamera = Camera.main;
            }
            var es = FindFirstObjectByType<EventSystem>();
            if (es == null) { es = new GameObject("EventSystem").AddComponent<EventSystem>(); es.gameObject.AddComponent<XRUIInputModule>(); }
            else if (es.GetComponent<XRUIInputModule>() == null)
            {
                foreach (var m in es.GetComponents<BaseInputModule>()) m.enabled = false;
                es.gameObject.AddComponent<XRUIInputModule>();
            }
            foreach (var ray in FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) ray.enableUIInteraction = true;
            foreach (var nf in FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) nf.enableUIInteraction = true;
        }

        // ---------------------------------------------------------------- default look (used by the setup menu)

        /// <summary>Builds the panel under the screen: the movement choice and the Continue / Replay / Skip buttons.</summary>
        public static void CreatePanels(OrientationTV tv, Transform parent, float width)
        {
            var cgo = new GameObject("TV Panel", typeof(RectTransform));
            cgo.transform.SetParent(parent, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            cgo.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)cgo.transform;
            rt.sizeDelta = new Vector2(1000, 420);
            rt.localScale = Vector3.one * (width / 1000f);
            tv.canvas = canvas;

            // movement choice
            var choice = Child(rt, "Movement Choice"); Stretch(choice);
            choice.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.04f, 0.9f);
            Label(choice, "Prompt", "CHOOSE MOVEMENT", 46, new Vector2(0, 0.76f), new Vector2(1, 0.97f));
            tv.teleportButton = MakeButton(choice, "Teleport", new Vector2(0.04f, 0.38f), new Vector2(0.49f, 0.72f), out tv.teleportLabel);
            tv.smoothButton = MakeButton(choice, "Smooth", new Vector2(0.51f, 0.38f), new Vector2(0.96f, 0.72f), out tv.smoothLabel);
            tv.vignetteButton = MakeButton(choice, "Comfort vignette: ON", new Vector2(0.18f, 0.06f), new Vector2(0.82f, 0.31f), out tv.vignetteLabel);
            tv.vignetteLabel.fontSize = 46;
            tv.choicePanel = choice.gameObject;

            // end
            var end = Child(rt, "End"); Stretch(end);
            end.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.04f, 0.9f);
            Label(end, "Prompt", "ORIENTATION COMPLETE", 46, new Vector2(0, 0.66f), new Vector2(1, 0.94f));
            tv.continueButton = MakeButton(end, "Continue", new Vector2(0.04f, 0.14f), new Vector2(0.62f, 0.58f), out _);
            tv.replayButton = MakeButton(end, "Replay", new Vector2(0.66f, 0.14f), new Vector2(0.96f, 0.58f), out _);
            tv.endPanel = end.gameObject;

            // skip (repeat plays): a small button in the corner while the briefing plays
            tv.skipButton = MakeButton(rt, "Skip briefing", new Vector2(0.62f, 0.0f), new Vector2(1f, 0.2f), out var st);
            st.fontSize = 40;

            foreach (var t in cgo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;   // UI
            choice.gameObject.SetActive(false);
            end.gameObject.SetActive(false);
            tv.skipButton.gameObject.SetActive(false);
        }

        static void Label(RectTransform parent, string name, string text, float size, Vector2 min, Vector2 max)
        {
            var r = Child(parent, name);
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
            var t = r.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.36f, 1f, 0.48f);
        }

        static Button MakeButton(Transform parent, string label, Vector2 min, Vector2 max, out TMP_Text text)
        {
            var rt = Child(parent, label + " Button");
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Idle;
            var b = rt.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.75f, 1f, 0.8f);
            colors.pressedColor = new Color(0.6f, 0.85f, 0.65f);
            b.colors = colors;
            b.targetGraphic = img;
            var l = Child(rt, "Label"); Stretch(l);
            var t = l.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = label; t.fontSize = 60; t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.88f, 0.92f, 0.88f);
            text = t;
            return b;
        }

        static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
