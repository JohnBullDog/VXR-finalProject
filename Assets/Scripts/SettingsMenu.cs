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
    ///
    /// Its look is worn-down tech (<see cref="WornUI"/>): a scratched steel plate with screws and rust, chipped
    /// push-button plates, a hazard stripe, a blinking amber lamp and grime over everything.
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
            if (fireflyLabel != null) fireflyLabel.text = Switch("FIREFLY HINTS", GameSettings.FireflyHints ? "ON" : "OFF");
            if (movementLabel != null) movementLabel.text = Switch("MOVEMENT", GameSettings.SmoothMotion ? "SMOOTH" : "TELEPORT");
            if (vignetteLabel != null) vignetteLabel.text = Switch("COMFORT VIGNETTE", GameSettings.ComfortVignette ? "ON" : "OFF");
            if (gunsLabel != null) gunsLabel.text = Switch("LEAVE OUT GUNS", GameSettings.AvoidGuns ? "ON" : "OFF");
            if (effectsSlider != null) effectsSlider.SetValueWithoutNotify(GameSettings.Level(SoundKind.Effects));
            if (voicesSlider != null) voicesSlider.SetValueWithoutNotify(GameSettings.Level(SoundKind.Voices));
            if (musicSlider != null) musicSlider.SetValueWithoutNotify(GameSettings.Level(SoundKind.Music));
        }

        /// <summary>"MOVEMENT       TELEPORT": a switch's name, and its state in amber further along the plate.</summary>
        public static string Switch(string name, string state) =>
            $"{name}<pos=64%><color=#FFA638>{state}</color>";

        Image _lamp;
        void Update()
        {
            if (!_open) return;
            if (_lamp == null && canvas != null) { var l = canvas.transform.Find("Panel/Lamp"); if (l) _lamp = l.GetComponent<Image>(); }
            if (_lamp != null)   // the game is paused (timeScale 0): blink on real time, with the odd stutter of a bad contact
            {
                float t = Time.unscaledTime;
                bool on = (int)(t * 1.6f) % 2 == 0 && Mathf.PerlinNoise(t * 9f, 0.3f) > 0.18f;
                var c = WornUI.Amber; c.a = on ? 1f : 0.18f;
                _lamp.color = c;
            }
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

        // ---------------------------------------------------------------- the look (used by the setup menu)

        const string FireflyNote = "Stuck? Switch this on while the story is waiting for a record and fireflies gather at the " +
                                   "next record of each story path. They leave once you play one: switch it off and on again for another hint.";

        /// <summary>
        /// Builds the menu: a worn steel panel with a hazard stripe, PAUSED and a lamp, the volume sliders, the switches
        /// (movement, vignette, firefly hints, guns) and Resume. Starts closed.
        /// </summary>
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
            rt.sizeDelta = new Vector2(800, 1100);
            rt.localScale = Vector3.one * 0.001f;   // 0.8 m x 1.1 m

            var panel = Child(rt, "Panel");
            Stretch(panel);
            WornUI.Panel(panel);

            WornUI.Hazard(panel, new Vector2(0.095f, 0.925f), new Vector2(0.905f, 0.95f));
            WornUI.Lamp(panel, "Lamp", 0.135f, 0.873f, 46, WornUI.Amber);
            WornUI.Text(panel, "Title", "PAUSED", 62, WornUI.OffWhite, TextAlignmentOptions.MidlineLeft, new Vector2(0.19f, 0.835f), new Vector2(0.64f, 0.912f), 12f);
            WornUI.Text(panel, "Subtitle", "SYSTEM HALTED", 20, WornUI.Faded, TextAlignmentOptions.BottomRight, new Vector2(0.62f, 0.845f), new Vector2(0.9f, 0.88f), 3f);
            WornUI.Rule(panel, "Title Rule", 0.825f);

            menu.canvas = canvas;
            WornUI.Text(panel, "Audio Heading", "AUDIO", 24, WornUI.Stencil, TextAlignmentOptions.MidlineLeft, new Vector2(0.1f, 0.775f), new Vector2(0.9f, 0.805f), 8f);
            menu.effectsSlider = MakeSlider(panel, "SOUND EFFECTS", 0.715f, 0.055f);
            menu.voicesSlider = MakeSlider(panel, "VOICES", 0.655f, 0.055f);
            menu.musicSlider = MakeSlider(panel, "MUSIC", 0.595f, 0.055f);

            WornUI.Text(panel, "Options Heading", "OPTIONS", 24, WornUI.Stencil, TextAlignmentOptions.MidlineLeft, new Vector2(0.1f, 0.545f), new Vector2(0.9f, 0.575f), 8f);
            menu.movementButton = MakeButton(panel, "Movement", new Vector2(0.1f, 0.48f), new Vector2(0.9f, 0.536f), out menu.movementLabel);
            menu.movementLabel.text = Switch("MOVEMENT", "TELEPORT");
            menu.vignetteButton = MakeButton(panel, "Comfort Vignette", new Vector2(0.1f, 0.414f), new Vector2(0.9f, 0.47f), out menu.vignetteLabel);
            menu.vignetteLabel.text = Switch("COMFORT VIGNETTE", "ON");
            menu.fireflyButton = MakeButton(panel, "Firefly Hints", new Vector2(0.1f, 0.348f), new Vector2(0.9f, 0.404f), out menu.fireflyLabel);
            menu.fireflyLabel.text = Switch("FIREFLY HINTS", "OFF");
            var note = WornUI.Text(panel, "Firefly Hints Note", FireflyNote, 21, WornUI.Faded, TextAlignmentOptions.TopLeft, new Vector2(0.11f, 0.25f), new Vector2(0.89f, 0.34f), 0f);
            note.fontStyle = FontStyles.Normal;
            menu.gunsButton = MakeButton(panel, "Leave Out Guns", new Vector2(0.1f, 0.185f), new Vector2(0.9f, 0.241f), out menu.gunsLabel);
            menu.gunsLabel.text = Switch("LEAVE OUT GUNS", "OFF");

            menu.closeButton = MakeButton(panel, "Resume", new Vector2(0.24f, 0.085f), new Vector2(0.76f, 0.155f), out var resume, true);
            resume.text = "RESUME";
            resume.alignment = TextAlignmentOptions.Center;
            resume.fontSize = 36; resume.characterSpacing = 12f;
            resume.color = new Color(0.12f, 0.08f, 0.04f);   // dark stencil on the amber plate

            WornUI.Text(panel, "Footer", "AAD PROPERTY  //  SITE 11  //  DO NOT TAMPER", 16, new Color(0.45f, 0.43f, 0.38f), TextAlignmentOptions.Center, new Vector2(0.1f, 0.035f), new Vector2(0.9f, 0.065f), 5f);

            WornUI.Wear(panel);

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;   // UI
            cgo.SetActive(false);
            return menu;
        }

        /// <summary>True if the menu was built with the current (worn) look; the setup rebuilds older ones.</summary>
        public static bool HasCurrentLook(SettingsMenu menu) =>
            menu != null && menu.transform.Find("Settings Canvas/Panel/Wear") != null;

        /// <summary>
        /// The "Leave out guns" switch for menus built before it existed (between the firefly note and Resume).
        /// </summary>
        public static void AddGunsButton(SettingsMenu menu)
        {
            var panel = menu.canvas != null ? menu.canvas.transform.Find("Panel") as RectTransform : null;
            if (panel == null) return;
            var note = panel.Find("Firefly Hints Note") as RectTransform;
            if (note != null) { note.anchorMin = new Vector2(0.08f, 0.225f); note.anchorMax = new Vector2(0.92f, 0.315f); }
            menu.gunsButton = MakeButton(panel, "Leave Out Guns", new Vector2(0.08f, 0.145f), new Vector2(0.92f, 0.215f), out menu.gunsLabel);
            menu.gunsLabel.text = Switch("LEAVE OUT GUNS", "OFF");
            foreach (var t in menu.gunsButton.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;   // UI
        }

        /// <summary>A chipped steel push-button plate with a stencilled label.</summary>
        static Button MakeButton(Transform parent, string label, Vector2 min, Vector2 max, out TMP_Text text, bool primary = false)
        {
            var rt = Child(parent, label + " Button");
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var b = WornUI.Button(rt.gameObject.AddComponent<Image>(), primary);

            var l = Child(rt, "Label");
            Stretch(l);
            l.offsetMin = new Vector2(26, 0); l.offsetMax = new Vector2(-26, 0);
            var t = l.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = label;
            t.fontSize = 27; t.fontStyle = FontStyles.Bold; t.characterSpacing = 5f;
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.color = WornUI.OffWhite;
            t.raycastTarget = false;
            WornUI.Shadow(t);
            text = t;
            return b;
        }

        // a labelled 0..1 slider row (yMin: the row's bottom, height: its height, 0..1 of the panel): a recessed slot
        // with an amber fill and a knurled steel knob
        static Slider MakeSlider(Transform parent, string label, float yMin, float height = 0.1f)
        {
            var row = Child(parent, label + " Row");
            row.anchorMin = new Vector2(0.1f, yMin); row.anchorMax = new Vector2(0.9f, yMin + height);
            row.offsetMin = row.offsetMax = Vector2.zero;

            var lt = Child(row, "Label");
            lt.anchorMin = Vector2.zero; lt.anchorMax = new Vector2(0.42f, 1f); lt.offsetMin = lt.offsetMax = Vector2.zero;
            var t = lt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = label; t.fontSize = 25; t.fontStyle = FontStyles.Bold; t.characterSpacing = 4f;
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.color = WornUI.OffWhite;
            WornUI.Shadow(t);

            var sr = Child(row, "Slider");
            sr.anchorMin = new Vector2(0.44f, 0.22f); sr.anchorMax = new Vector2(1f, 0.78f); sr.offsetMin = sr.offsetMax = Vector2.zero;
            var bg = Child(sr, "Background"); Stretch(bg);
            var bgi = bg.gameObject.AddComponent<Image>();
            bgi.sprite = WornUI.Sprite("Track"); bgi.type = Image.Type.Sliced; bgi.pixelsPerUnitMultiplier = 1.4f;
            var fillArea = Child(sr, "Fill Area"); Stretch(fillArea);
            fillArea.offsetMin = new Vector2(6, 6); fillArea.offsetMax = new Vector2(-6, -6);
            var fill = Child(fillArea, "Fill"); Stretch(fill);
            var fi = fill.gameObject.AddComponent<Image>();
            fi.sprite = WornUI.Sprite("Fill"); fi.type = Image.Type.Sliced; fi.color = WornUI.Amber;
            var handleArea = Child(sr, "Handle Slide Area"); Stretch(handleArea);
            handleArea.offsetMin = new Vector2(8, 0); handleArea.offsetMax = new Vector2(-8, 0);
            var handle = Child(handleArea, "Handle");
            handle.anchorMin = new Vector2(0, 0); handle.anchorMax = new Vector2(0, 1); handle.sizeDelta = new Vector2(22, 18);
            var hi = handle.gameObject.AddComponent<Image>(); hi.sprite = WornUI.Sprite("Knob"); hi.color = new Color(0.85f, 0.85f, 0.82f);

            var s = sr.gameObject.AddComponent<Slider>();
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = hi;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f; s.maxValue = 1f; s.value = 0.5f;
            var colors = s.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.8f, 0.5f);
            colors.pressedColor = new Color(0.8f, 0.55f, 0.3f);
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
