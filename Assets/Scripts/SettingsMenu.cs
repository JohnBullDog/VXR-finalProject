using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace VXR
{
    /// <summary>
    /// The pause / settings menu. Press the Menu button on the left controller (Escape on the keyboard) to open or
    /// close it; it appears in front of the player and the game pauses. Point a controller at an option and pull the
    /// trigger (drag the sliders).
    ///
    /// It's a normal world-space Canvas ("Settings Menu" in the scene, made by VXR > Settings > Add Settings Menu), so
    /// it can be restyled freely. Options are stored in <see cref="GameSettings"/>.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        public Canvas canvas;
        [Tooltip("Turns the firefly hint on / off (its label shows the current state).")]
        public Button fireflyButton;
        public TMP_Text fireflyLabel;
        [Tooltip("Switches between teleport and smooth movement (its label shows the current one).")]
        public Button movementButton;
        public TMP_Text movementLabel;
        [Tooltip("Turns the comfort vignette (narrows the view while moving) on / off.")]
        public Button vignetteButton;
        public TMP_Text vignetteLabel;
        [Tooltip("Content option: leave out guns (GameSettings.AvoidGuns). Added to the panel at runtime if empty.")]
        public Button gunsButton;
        public TMP_Text gunsLabel;
        [Tooltip("Volume sliders (0..1; the middle is normal volume, right of it louder).")]
        public Slider effectsSlider, voicesSlider, musicSlider;
        public Button closeButton;
        [Tooltip("Freeze the game (time, sound, videos) while the menu is open.")]
        public bool pauseGame = true;
        [Tooltip("Show only the menu and the player's hands on black while it's open (so nothing in the room can cover it).")]
        public bool blackBackground = true;

        [Header("Opening")]
        [Tooltip("Input bindings that open / close the menu.")]
        public string[] toggleBindings = { "<XRController>{LeftHand}/menuButton", "<XRController>{LeftHand}/menu", "<Keyboard>/escape" };

        [Header("Placement")]
        public float distance = 0.9f;
        public float heightOffset = -0.15f;

        public bool IsOpen => _open;

        InputAction _toggle;
        bool _open, _wired;
        readonly List<XRRayInteractor> _rays = new List<XRRayInteractor>();
        readonly List<NearFarInteractor> _nearFars = new List<NearFarInteractor>();
        readonly List<bool> _rayUi = new List<bool>(), _nearFarUi = new List<bool>();
        readonly List<UnityEngine.Video.VideoPlayer> _pausedVideos = new List<UnityEngine.Video.VideoPlayer>();
        bool _paused;
        Camera _cam;
        int _oldMask;
        CameraClearFlags _oldClear;
        Color _oldBackground;
        readonly List<(Renderer renderer, int layer)> _rigRenderers = new List<(Renderer, int)>();
        float _oldTimeScale = 1f;

        void Awake()
        {
            _toggle = new InputAction("Settings Menu", InputActionType.Button);
            foreach (var b in toggleBindings) if (!string.IsNullOrEmpty(b)) _toggle.AddBinding(b);
            _toggle.performed += _ => { if (_open) Close(); else Open(); };
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        void OnEnable() { _toggle?.Enable(); }
        void OnDisable() { _toggle?.Disable(); if (_open) Close(); }
        void OnDestroy() { _toggle?.Dispose(); }

        void Wire()
        {
            if (_wired) return;
            _wired = true;
            if (fireflyButton != null) fireflyButton.onClick.AddListener(() => { GameSettings.FireflyHints = !GameSettings.FireflyHints; Refresh(); });
            if (movementButton != null) movementButton.onClick.AddListener(() => { GameSettings.SmoothMotion = !GameSettings.SmoothMotion; Refresh(); });
            if (vignetteButton != null) vignetteButton.onClick.AddListener(() => { GameSettings.ComfortVignette = !GameSettings.ComfortVignette; Refresh(); });
            if (gunsButton == null && canvas != null) AddGunsButton(this);
            var note = canvas != null ? canvas.transform.Find("Panel/Firefly Hints Note") : null;   // menus built with the old wording
            if (note != null && note.TryGetComponent<TMP_Text>(out var noteText)) noteText.text = FireflyNote;
            if (gunsButton != null) gunsButton.onClick.AddListener(() => { GameSettings.AvoidGuns = !GameSettings.AvoidGuns; Refresh(); });
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            WireSlider(effectsSlider, SoundKind.Effects);
            WireSlider(voicesSlider, SoundKind.Voices);
            WireSlider(musicSlider, SoundKind.Music);
        }

        static void WireSlider(Slider s, SoundKind kind)
        {
            if (s == null) return;
            s.minValue = 0f; s.maxValue = 1f;
            s.onValueChanged.AddListener(v => GameSettings.SetLevel(kind, v));
        }

        void Refresh()
        {
            if (fireflyLabel != null) fireflyLabel.text = "Firefly hints: " + (GameSettings.FireflyHints ? "ON" : "OFF");
            if (movementLabel != null) movementLabel.text = "Movement: " + (GameSettings.SmoothMotion ? "SMOOTH" : "TELEPORT");
            if (vignetteLabel != null) vignetteLabel.text = "Comfort vignette: " + (GameSettings.ComfortVignette ? "ON" : "OFF");
            if (gunsLabel != null) gunsLabel.text = "Leave out guns: " + (GameSettings.AvoidGuns ? "ON" : "OFF");
            if (effectsSlider != null) effectsSlider.SetValueWithoutNotify(GameSettings.Level(SoundKind.Effects));
            if (voicesSlider != null) voicesSlider.SetValueWithoutNotify(GameSettings.Level(SoundKind.Voices));
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(GameSettings.Level(SoundKind.Music));
        }

        public void Open()
        {
            Wire();
            Refresh();
            EnsureUiInput();
            var cam = Camera.main;
            if (cam != null && canvas != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
                fwd.Normalize();
                canvas.transform.SetPositionAndRotation(cam.transform.position + fwd * distance + Vector3.up * heightOffset,
                                                        Quaternion.LookRotation(fwd, Vector3.up));
                canvas.worldCamera = cam;
                // rays may click UI only while the menu is open
                _rays.Clear(); _rayUi.Clear(); _nearFars.Clear(); _nearFarUi.Clear();
                foreach (var ray in cam.transform.root.GetComponentsInChildren<XRRayInteractor>(true))
                { _rays.Add(ray); _rayUi.Add(ray.enableUIInteraction); ray.enableUIInteraction = true; }
                foreach (var nf in cam.transform.root.GetComponentsInChildren<NearFarInteractor>(true))
                { _nearFars.Add(nf); _nearFarUi.Add(nf.enableUIInteraction); nf.enableUIInteraction = true; }
            }
            if (canvas != null) canvas.gameObject.SetActive(true);
            _open = true;
            if (pauseGame) Pause(true);
            if (blackBackground && cam != null) Isolate(cam, true);
        }

        // camera draws only the UI layer on black; the player's controllers / hands move to that layer meanwhile
        void Isolate(Camera cam, bool on)
        {
            const int ui = 5;
            if (on)
            {
                _cam = cam;
                _oldMask = cam.cullingMask; _oldClear = cam.clearFlags; _oldBackground = cam.backgroundColor;
                cam.cullingMask = 1 << ui;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                _rigRenderers.Clear();
                foreach (var r in cam.transform.root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name == "Screen Fade") continue;
                    _rigRenderers.Add((r, r.gameObject.layer));
                    r.gameObject.layer = ui;
                }
            }
            else if (_cam != null)
            {
                _cam.cullingMask = _oldMask; _cam.clearFlags = _oldClear; _cam.backgroundColor = _oldBackground;
                foreach (var (r, layer) in _rigRenderers) if (r != null) r.gameObject.layer = layer;
                _rigRenderers.Clear();
                _cam = null;
            }
        }

        void Pause(bool on)
        {
            if (on == _paused) return;
            _paused = on;
            if (on)
            {
                _oldTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                AudioListener.pause = true;
                _pausedVideos.Clear();
                foreach (var v in FindObjectsByType<UnityEngine.Video.VideoPlayer>(FindObjectsSortMode.None))
                    if (v.isPlaying) { v.Pause(); _pausedVideos.Add(v); }
            }
            else
            {
                Time.timeScale = _oldTimeScale;
                AudioListener.pause = false;
                foreach (var v in _pausedVideos) if (v != null) v.Play();
                _pausedVideos.Clear();
            }
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            Pause(false);
            Isolate(null, false);
            if (canvas != null) canvas.gameObject.SetActive(false);
            for (int i = 0; i < _rays.Count; i++) if (_rays[i] != null) _rays[i].enableUIInteraction = _rayUi[i];
            for (int i = 0; i < _nearFars.Count; i++) if (_nearFars[i] != null) _nearFars[i].enableUIInteraction = _nearFarUi[i];
            _rays.Clear(); _nearFars.Clear();
        }

        void EnsureUiInput()
        {
            if (canvas != null && canvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            var es = FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                es = new GameObject("EventSystem").AddComponent<EventSystem>();
                es.gameObject.AddComponent<XRUIInputModule>();
            }
            else if (es.GetComponent<XRUIInputModule>() == null)
            {
                foreach (var m in es.GetComponents<BaseInputModule>()) m.enabled = false;
                es.gameObject.AddComponent<XRUIInputModule>();
            }
        }

        // ---------------------------------------------------------------- default look (used by the setup menu)

        /// <summary>Builds the default menu: a dark panel with a title, volume sliders, movement / vignette / firefly switches and Resume. Starts closed.</summary>
        const string FireflyNote = "Stuck? Switch this on while the story is waiting for a record and fireflies gather at the " +
                                   "next record of each story path. They leave once you play one: switch it off and on again for another hint.";

        public static SettingsMenu CreateDefault()
        {
            var root = new GameObject("Settings Menu");
            var menu = root.AddComponent<SettingsMenu>();

            var cgo = new GameObject("Settings Canvas", typeof(RectTransform));
            cgo.transform.SetParent(root.transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            cgo.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)cgo.transform;
            rt.sizeDelta = new Vector2(760, 1060);
            rt.localScale = Vector3.one * 0.001f;   // 0.76 m x 1.06 m

            var panel = Child(rt, "Panel");
            Stretch(panel);
            panel.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.05f, 0.05f, 0.92f);

            var title = Child(panel, "Title");
            title.anchorMin = new Vector2(0, 0.895f); title.anchorMax = new Vector2(1, 0.985f);
            title.offsetMin = title.offsetMax = Vector2.zero;
            var tt = title.gameObject.AddComponent<TextMeshProUGUI>();
            tt.text = "PAUSED";
            tt.fontSize = 64;
            tt.alignment = TextAlignmentOptions.Center;
            tt.color = new Color(0.88f, 0.92f, 0.88f);

            menu.canvas = canvas;
            menu.effectsSlider = MakeSlider(panel, "Sound Effects", 0.80f, 0.08f);
            menu.voicesSlider = MakeSlider(panel, "Voices", 0.72f, 0.08f);
            menu.musicSlider = MakeSlider(panel, "Music", 0.64f, 0.08f);
            menu.movementButton = MakeButton(panel, "Movement", new Vector2(0.08f, 0.535f), new Vector2(0.92f, 0.62f), out menu.movementLabel);
            menu.movementLabel.text = "Movement: TELEPORT";
            menu.vignetteButton = MakeButton(panel, "Comfort Vignette", new Vector2(0.08f, 0.435f), new Vector2(0.92f, 0.52f), out menu.vignetteLabel);
            menu.vignetteLabel.text = "Comfort vignette: ON";
            menu.fireflyButton = MakeButton(panel, "Firefly Hints", new Vector2(0.08f, 0.32f), new Vector2(0.92f, 0.405f), out menu.fireflyLabel);
            menu.fireflyLabel.text = "Firefly hints: OFF";
            // under the switch: what it's for
            var note = Child(panel, "Firefly Hints Note");
            note.anchorMin = new Vector2(0.08f, 0.2f); note.anchorMax = new Vector2(0.92f, 0.31f);
            note.offsetMin = note.offsetMax = Vector2.zero;
            var nt = note.gameObject.AddComponent<TextMeshProUGUI>();
            nt.text = FireflyNote;
            nt.fontSize = 24;
            nt.fontStyle = FontStyles.Italic;
            nt.alignment = TextAlignmentOptions.Top;
            nt.textWrappingMode = TextWrappingModes.Normal;
            nt.color = new Color(0.62f, 0.66f, 0.62f);
            menu.closeButton = MakeButton(panel, "Resume", new Vector2(0.3f, 0.04f), new Vector2(0.7f, 0.13f), out _);
            AddGunsButton(menu);

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;   // UI
            cgo.SetActive(false);
            return menu;
        }

        /// <summary>
        /// The "Leave out guns" switch, between the firefly note and Resume (the note is pulled up a little to make room).
        /// Works on menus built before the switch existed.
        /// </summary>
        public static void AddGunsButton(SettingsMenu menu)
        {
            var panel = menu.canvas != null ? menu.canvas.transform.Find("Panel") as RectTransform : null;
            if (panel == null) return;
            var note = panel.Find("Firefly Hints Note") as RectTransform;
            if (note != null) { note.anchorMin = new Vector2(0.08f, 0.225f); note.anchorMax = new Vector2(0.92f, 0.315f); }
            menu.gunsButton = MakeButton(panel, "Leave Out Guns", new Vector2(0.08f, 0.145f), new Vector2(0.92f, 0.215f), out menu.gunsLabel);
            menu.gunsLabel.text = "Leave out guns: OFF";
            menu.gunsLabel.fontSize = Mathf.Min(menu.gunsLabel.fontSize, 40);
            foreach (var t in menu.gunsButton.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;   // UI
        }

        static Button MakeButton(Transform parent, string label, Vector2 min, Vector2 max, out TMP_Text text)
        {
            var rt = Child(parent, label + " Button");
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.16f, 0.18f, 0.18f, 1f);
            var b = rt.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(0.45f, 0.75f, 0.5f);
            colors.pressedColor = new Color(0.3f, 0.55f, 0.35f);
            b.colors = colors;
            b.targetGraphic = img;

            var l = Child(rt, "Label");
            Stretch(l);
            var t = l.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = label;
            t.fontSize = 46;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.88f, 0.92f, 0.88f);
            text = t;
            return b;
        }

        // a labelled 0..1 slider row; yMin is the row's bottom and height its height (0..1 of the panel)
        static Slider MakeSlider(Transform parent, string label, float yMin, float height = 0.1f)
        {
            var row = Child(parent, label + " Row");
            row.anchorMin = new Vector2(0.08f, yMin); row.anchorMax = new Vector2(0.92f, yMin + height);
            row.offsetMin = row.offsetMax = Vector2.zero;

            var lt = Child(row, "Label");
            lt.anchorMin = Vector2.zero; lt.anchorMax = new Vector2(0.42f, 1f); lt.offsetMin = lt.offsetMax = Vector2.zero;
            var t = lt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = label; t.fontSize = 38; t.alignment = TextAlignmentOptions.MidlineLeft;
            t.color = new Color(0.88f, 0.92f, 0.88f);

            var sr = Child(row, "Slider");
            sr.anchorMin = new Vector2(0.45f, 0.2f); sr.anchorMax = new Vector2(1f, 0.8f); sr.offsetMin = sr.offsetMax = Vector2.zero;
            var bg = Child(sr, "Background"); Stretch(bg);
            bg.anchorMin = new Vector2(0, 0.35f); bg.anchorMax = new Vector2(1, 0.65f);
            bg.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.18f, 0.18f, 1f);
            var fillArea = Child(sr, "Fill Area"); Stretch(fillArea);
            fillArea.anchorMin = new Vector2(0, 0.35f); fillArea.anchorMax = new Vector2(1, 0.65f);
            fillArea.offsetMin = new Vector2(5, 0); fillArea.offsetMax = new Vector2(-15, 0);
            var fill = Child(fillArea, "Fill"); Stretch(fill); fill.offsetMax = new Vector2(10, 0);
            fill.gameObject.AddComponent<Image>().color = new Color(0.45f, 0.75f, 0.5f);
            var handleArea = Child(sr, "Handle Slide Area"); Stretch(handleArea);
            handleArea.offsetMin = new Vector2(10, 0); handleArea.offsetMax = new Vector2(-10, 0);
            var handle = Child(handleArea, "Handle");
            handle.anchorMin = new Vector2(0, 0); handle.anchorMax = new Vector2(0, 1); handle.sizeDelta = new Vector2(34, 0);
            var hi = handle.gameObject.AddComponent<Image>(); hi.color = new Color(0.88f, 0.92f, 0.88f);

            var s = sr.gameObject.AddComponent<Slider>();
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = hi;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f; s.maxValue = 1f; s.value = 0.5f;
            var colors = s.colors;
            colors.highlightedColor = new Color(0.45f, 0.75f, 0.5f);
            colors.pressedColor = new Color(0.3f, 0.55f, 0.35f);
            s.colors = colors;
            return s;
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
