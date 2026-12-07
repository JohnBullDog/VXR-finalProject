using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VXR
{
    /// <summary>
    /// The worn-down tech look of the pause menu and the game over / ending screens: a scratched, rusting steel plate
    /// with screws in its corners, chipped push-button plates, a hazard stripe, amber lamps, stencilled labels and a
    /// layer of grime over everything. Textures: Assets/Resources/WornUI (Tools/MakeWornUI.py). The in-world terminals
    /// keep their own green screen look.
    /// </summary>
    public static class WornUI
    {
        public static readonly Color OffWhite = new Color(0.87f, 0.84f, 0.76f),
                                     Amber = new Color(1f, 0.64f, 0.2f),
                                     Stencil = new Color(0.82f, 0.68f, 0.3f),
                                     Faded = new Color(0.58f, 0.56f, 0.5f),
                                     Red = new Color(0.88f, 0.22f, 0.15f);

        public static Sprite Sprite(string name) => Resources.Load<Sprite>("WornUI/" + name);

        /// <summary>The steel plate behind everything (9-sliced: the frame and screws keep their size).</summary>
        public static Image Panel(RectTransform rt)
        {
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = Sprite("Panel"); i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 1.5f;
            i.color = Color.white;
            return i;
        }

        /// <summary>A strip of worn yellow/black hazard stripes.</summary>
        public static Image Hazard(RectTransform parent, Vector2 min, Vector2 max)
        {
            var rt = Child(parent, "Hazard");
            Anchor(rt, min, max);
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = Sprite("Hazard"); i.type = Image.Type.Tiled; i.pixelsPerUnitMultiplier = 1.4f;
            i.raycastTarget = false;
            return i;
        }

        /// <summary>Grime and scratches over the whole panel, text included. Doesn't block the pointer.</summary>
        public static void Wear(RectTransform parent, float alpha = 0.75f)
        {
            var rt = Child(parent, "Wear");
            Anchor(rt, Vector2.zero, Vector2.one);
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = Sprite("Wear"); i.color = new Color(1f, 1f, 1f, alpha);
            i.raycastTarget = false;
        }

        /// <summary>A round indicator lamp, square, centred on (x, y) of the parent (0..1), size in canvas units.</summary>
        public static Image Lamp(RectTransform parent, string name, float x, float y, float size, Color color)
        {
            var rt = Child(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(x, y);
            rt.sizeDelta = new Vector2(size, size); rt.anchoredPosition = Vector2.zero;
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = Sprite("Lamp"); i.color = color; i.raycastTarget = false;
            return i;
        }

        /// <summary>An etched line: a dark groove with a light edge under it.</summary>
        public static void Rule(RectTransform parent, string name, float y, float x0 = 0.07f, float x1 = 0.93f)
        {
            for (int k = 0; k < 2; k++)
            {
                var rt = Child(parent, name + (k == 0 ? "" : " Edge"));
                rt.anchorMin = new Vector2(x0, y); rt.anchorMax = new Vector2(x1, y);
                rt.sizeDelta = new Vector2(0, 2); rt.anchoredPosition = new Vector2(0, -2 * k);
                var i = rt.gameObject.AddComponent<Image>();
                i.color = k == 0 ? new Color(0f, 0f, 0f, 0.7f) : new Color(1f, 1f, 1f, 0.12f);
                i.raycastTarget = false;
            }
        }

        /// <summary>
        /// A chipped steel push-button plate. Pointing at it warms it to amber; primary buttons (Resume, Restart) are
        /// amber already.
        /// </summary>
        public static Button Button(Image img, bool primary = false)
        {
            img.sprite = Sprite("Button"); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1.6f;
            img.color = Color.white;
            var b = img.gameObject.AddComponent<Button>();
            var c = b.colors;
            c.normalColor = primary ? new Color(0.85f, 0.6f, 0.3f) : new Color(0.5f, 0.5f, 0.48f);
            c.highlightedColor = primary ? new Color(1f, 0.78f, 0.45f) : new Color(1f, 0.72f, 0.38f);
            c.selectedColor = c.normalColor;
            c.pressedColor = new Color(0.55f, 0.36f, 0.16f);
            c.colorMultiplier = 1f; c.fadeDuration = 0.06f;
            b.colors = c;
            b.targetGraphic = img;
            return b;
        }

        /// <summary>Stencilled text: bold capitals, spaced out, with a dark drop shadow pressed into the plate.</summary>
        public static TMP_Text Text(RectTransform parent, string name, string text, float size, Color color, TextAlignmentOptions align,
                                    Vector2 min, Vector2 max, float spacing = 6f)
        {
            var rt = Child(parent, name);
            Anchor(rt, min, max);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
            t.fontStyle = FontStyles.Bold; t.characterSpacing = spacing;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            Shadow(t);
            return t;
        }

        /// <summary>A soft dark underlay so the text looks pressed into the metal (TMP's own underlay).</summary>
        public static void Shadow(TMP_Text t)
        {
            if (t.fontSharedMaterial == null) return;
            // a material instance per text is fine for a handful of menu labels
            var m = new Material(t.fontSharedMaterial) { name = t.fontSharedMaterial.name + " (Worn)" };
            m.EnableKeyword("UNDERLAY_ON");
            m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.8f));
            m.SetFloat("_UnderlayOffsetX", 0.6f); m.SetFloat("_UnderlayOffsetY", -0.6f);
            m.SetFloat("_UnderlaySoftness", 0.35f);
            t.fontSharedMaterial = m;
        }

        public static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Anchor(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
