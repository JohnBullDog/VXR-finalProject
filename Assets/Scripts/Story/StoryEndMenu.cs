using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace VXR.Story
{
    /// <summary>
    /// The menu that appears on black after the screen fades out: Restart (and Continue after a game over).
    /// Point a controller at a button and pull the trigger.
    ///
    /// It's a normal world-space Canvas ("Story End Menu" in the scene, made by VXR > Story > Set Up Story In Open Scene),
    /// so it can be restyled freely: keep the two Buttons assigned below. While it shows, the camera draws only the
    /// menu and the player's hands/controllers on black.
    /// </summary>
    public class StoryEndMenu : MonoBehaviour
    {
        public Canvas canvas;
        public TMP_Text titleText;
        public Button restartButton;
        [Tooltip("Retries the prompt the player got wrong. Only shown after a game over.")]
        public Button continueButton;

        [Header("Text")]
        public string gameOverTitle = "GAME OVER";
        public string endingTitle = "THE END";

        [Header("Placement")]
        [Tooltip("How far in front of the player the menu appears (metres).")]
        public float distance = 1.2f;
        [Tooltip("Up/down offset from eye height (metres).")]
        public float heightOffset = -0.1f;

        public const int MenuLayer = 5;   // Unity's built-in "UI" layer

        Action _onRestart, _onContinue;
        Camera _cam;
        int _oldMask;
        CameraClearFlags _oldClear;
        Color _oldBackground;
        readonly List<(Renderer renderer, int layer)> _rigRenderers = new List<(Renderer, int)>();
        readonly List<XRRayInteractor> _rays = new List<XRRayInteractor>();
        readonly List<NearFarInteractor> _nearFars = new List<NearFarInteractor>();
        readonly List<bool> _rayUi = new List<bool>(), _nearFarUi = new List<bool>();
        bool _showing, _wired;

        public bool IsShowing => _showing;

        /// <param name="label">Small line above the title (ENDING 1 / 3); empty = none.</param>
        /// <param name="title">The ending's title; empty = GAME OVER / THE END.</param>
        /// <param name="text">The closing passage under the title; empty = just the title and buttons.</param>
        public void Show(bool gameOver, Action onRestart, Action onContinue, string label = null, string title = null, string text = null)
        {
            if (!_wired)
            {
                _wired = true;
                if (restartButton != null) restartButton.onClick.AddListener(() => _onRestart?.Invoke());
                if (continueButton != null) continueButton.onClick.AddListener(() => _onContinue?.Invoke());
            }
            _onRestart = onRestart;
            _onContinue = onContinue;
            _cam = Camera.main;
            if (titleText != null) titleText.text = !string.IsNullOrEmpty(title) ? title : gameOver ? gameOverTitle : endingTitle;
            LayOut(label, text);
            if (titleText != null)
            {
                if (!_colored) { _colored = true; _deathColor = titleText.color; }
                titleText.color = gameOver ? _deathColor : escapedColor;
            }
            if (continueButton != null) continueButton.gameObject.SetActive(gameOver && onContinue != null);

            EnsureUiInput();
            SetLayerRecursively(gameObject, MenuLayer);
            if (_cam != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(_cam.transform.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(_cam.transform.up, Vector3.up);
                fwd.Normalize();
                Vector3 pos = _cam.transform.position + fwd * distance + Vector3.up * heightOffset;
                transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up));
                if (canvas != null) canvas.worldCamera = _cam;
                Isolate(true);
            }
            _showing = true;
            gameObject.SetActive(true);
        }

        // ---------------------------------------------------------------- the ending card (label + title + passage)

        [Header("Ending card (made at runtime if empty)")]
        public TMP_Text labelText;
        public TMP_Text bodyText;
        [Tooltip("Size of the menu while it shows an ending's passage (canvas units).")]
        public Vector2 cardSize = new Vector2(1000, 800);

        [Tooltip("Title colour for an ending you survive (game overs keep the title's own red).")]
        public Color escapedColor = new Color(0.93f, 0.82f, 0.55f);
        bool _colored;
        Color _deathColor;

        Vector2 _plainSize;
        bool _measured;
        (Vector2 min, Vector2 max) _titleAnchors, _buttonAnchors;
        float _titleFont;

        /// <summary>Plain (title + buttons) or the ending card (label, title, passage, buttons): a bigger panel, big type.</summary>
        void LayOut(string label, string text)
        {
            var rt = canvas != null ? (RectTransform)canvas.transform : null;
            var title = titleText != null ? titleText.rectTransform : null;
            var buttons = restartButton != null ? restartButton.transform.parent as RectTransform : null;
            if (rt == null || title == null) return;
            if (!_measured)
            {
                _measured = true;
                _plainSize = rt.sizeDelta;
                _titleAnchors = (title.anchorMin, title.anchorMax);
                if (buttons != null) _buttonAnchors = (buttons.anchorMin, buttons.anchorMax);
                _titleFont = titleText.fontSize;
            }
            bool card = !string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(label);
            if (card)
            {
                if (labelText == null) labelText = MakeText(title.parent, "Ending Label", 34, new Color(0.62f, 0.64f, 0.66f), FontStyles.Bold);
                if (bodyText == null) bodyText = MakeText(title.parent, "Ending Text", 40, new Color(0.88f, 0.88f, 0.86f), FontStyles.Italic);
            }
            rt.sizeDelta = card ? cardSize : _plainSize;
            if (labelText != null) { labelText.gameObject.SetActive(card && !string.IsNullOrEmpty(label)); labelText.text = label ?? ""; }
            if (bodyText != null) { bodyText.gameObject.SetActive(card && !string.IsNullOrEmpty(text)); bodyText.text = text ?? ""; }
            if (card)
            {
                Place(labelText != null ? labelText.rectTransform : null, 0.06f, 0.89f, 0.94f, 0.96f);
                Place(title, 0.04f, 0.74f, 0.96f, 0.89f);
                Place(bodyText != null ? bodyText.rectTransform : null, 0.09f, 0.27f, 0.91f, 0.72f);
                Place(buttons, 0.12f, 0.05f, 0.88f, 0.22f);
                titleText.enableAutoSizing = true; titleText.fontSizeMin = 40; titleText.fontSizeMax = 96;
            }
            else
            {
                title.anchorMin = _titleAnchors.min; title.anchorMax = _titleAnchors.max;
                if (buttons != null) { buttons.anchorMin = _buttonAnchors.min; buttons.anchorMax = _buttonAnchors.max; }
                titleText.enableAutoSizing = false; titleText.fontSize = _titleFont;
            }
        }

        static void Place(RectTransform r, float x0, float y0, float x1, float y1)
        {
            if (r == null) return;
            r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        TMP_Text MakeText(Transform parent, string name, float size, Color color, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.layer = MenuLayer;
            var t = go.AddComponent<TextMeshProUGUI>();
            if (titleText != null) t.font = titleText.font;
            t.fontSize = size; t.color = color; t.fontStyle = style;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.enableAutoSizing = true; t.fontSizeMin = 26; t.fontSizeMax = size;
            t.lineSpacing = 8f;
            t.raycastTarget = false;
            return t;
        }

        public void Hide()
        {
            if (!_showing) return;
            _showing = false;
            gameObject.SetActive(false);
            Isolate(false);
        }

        void OnDestroy() { if (_showing) Isolate(false); }

        // camera shows only the menu layer on black; the player's controllers/hands/rays move to that layer meanwhile
        void Isolate(bool on)
        {
            if (_cam == null) return;
            if (on)
            {
                _oldMask = _cam.cullingMask;
                _oldClear = _cam.clearFlags;
                _oldBackground = _cam.backgroundColor;
                _cam.cullingMask = 1 << MenuLayer;
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = Color.black;

                _rigRenderers.Clear();
                foreach (var r in _cam.transform.root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name == "Screen Fade") continue;
                    _rigRenderers.Add((r, r.gameObject.layer));
                    r.gameObject.layer = MenuLayer;
                }
                // rays must be allowed to click UI while the menu is up
                _rays.Clear(); _rayUi.Clear(); _nearFars.Clear(); _nearFarUi.Clear();
                foreach (var ray in _cam.transform.root.GetComponentsInChildren<XRRayInteractor>(true))
                { _rays.Add(ray); _rayUi.Add(ray.enableUIInteraction); ray.enableUIInteraction = true; }
                foreach (var nf in _cam.transform.root.GetComponentsInChildren<NearFarInteractor>(true))
                { _nearFars.Add(nf); _nearFarUi.Add(nf.enableUIInteraction); nf.enableUIInteraction = true; }
            }
            else
            {
                _cam.cullingMask = _oldMask;
                _cam.clearFlags = _oldClear;
                _cam.backgroundColor = _oldBackground;
                foreach (var (r, layer) in _rigRenderers) if (r != null) r.gameObject.layer = layer;
                _rigRenderers.Clear();
                for (int i = 0; i < _rays.Count; i++) if (_rays[i] != null) _rays[i].enableUIInteraction = _rayUi[i];
                for (int i = 0; i < _nearFars.Count; i++) if (_nearFars[i] != null) _nearFars[i].enableUIInteraction = _nearFarUi[i];
            }
        }

        // world-space UI needs an EventSystem with the XR UI input module and a tracked-device raycaster on the canvas
        void EnsureUiInput()
        {
            if (canvas != null && canvas.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            var es = FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                es = new GameObject("EventSystem").AddComponent<EventSystem>();
                es.gameObject.AddComponent<XRUIInputModule>();
                return;
            }
            if (es.GetComponent<XRUIInputModule>() == null)
            {
                Debug.LogWarning("[Story] The EventSystem had no XR UI Input Module; adding one so controllers can press the menu buttons.", es);
                foreach (var m in es.GetComponents<BaseInputModule>()) m.enabled = false;
                es.gameObject.AddComponent<XRUIInputModule>();
            }
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        // ---------------------------------------------------------------- default look (used by the setup menu)

        /// <summary>Builds the default menu: a dark panel with a title and two buttons. Starts hidden.</summary>
        public static StoryEndMenu CreateDefault()
        {
            var root = new GameObject("Story End Menu", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            root.AddComponent<TrackedDeviceGraphicRaycaster>();
            var rt = (RectTransform)root.transform;
            rt.sizeDelta = new Vector2(800, 460);
            rt.localScale = Vector3.one * 0.0012f;   // about 1 m x 0.55 m

            var panel = Child(root.transform, "Panel");
            Stretch(panel);
            panel.gameObject.AddComponent<Image>().color = new Color(0.04f, 0.05f, 0.05f, 0.92f);

            var title = Child(panel, "Title");
            title.anchorMin = new Vector2(0, 0.55f); title.anchorMax = new Vector2(1, 0.95f);
            title.offsetMin = title.offsetMax = Vector2.zero;
            var titleText = title.gameObject.AddComponent<TextMeshProUGUI>();
            titleText.text = "GAME OVER";
            titleText.fontSize = 84;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.color = new Color(0.85f, 0.2f, 0.18f);

            var row = Child(panel, "Buttons");
            row.anchorMin = new Vector2(0.06f, 0.1f); row.anchorMax = new Vector2(0.94f, 0.45f);
            row.offsetMin = row.offsetMax = Vector2.zero;
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 40;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;

            var menu = root.AddComponent<StoryEndMenu>();
            menu.canvas = canvas;
            menu.titleText = titleText;
            menu.restartButton = MakeButton(row, "Restart");
            menu.continueButton = MakeButton(row, "Continue");
            SetLayerRecursively(root, MenuLayer);
            root.SetActive(false);
            return menu;
        }

        static Button MakeButton(Transform parent, string label)
        {
            var rt = Child(parent, label + " Button");
            rt.gameObject.AddComponent<LayoutElement>().preferredWidth = 320;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.16f, 0.18f, 0.18f, 1f);
            var b = rt.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.highlightedColor = new Color(0.45f, 0.75f, 0.5f);
            colors.pressedColor = new Color(0.3f, 0.55f, 0.35f);
            b.colors = colors;
            b.targetGraphic = img;

            var text = Child(rt, "Label");
            Stretch(text);
            var t = text.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = label;
            t.fontSize = 52;
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.88f, 0.92f, 0.88f);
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
