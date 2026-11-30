using System.Collections;
using UnityEngine;

namespace VXR.Story
{
    /// <summary>Fades the player's view to a colour (works in VR: a quad just in front of the camera).</summary>
    public class ScreenFader : MonoBehaviour
    {
        public Color color = Color.black;
        [Tooltip("VXR/ScreenFade (set by VXR > Story > Set Up Story In Open Scene, so it's included in builds).")]
        public Shader fadeShader;

        Material _mat;
        Transform _quad;

        bool Ensure()
        {
            var cam = Camera.main;
            if (cam == null) return false;
            if (_quad != null && _quad.parent == cam.transform) return true;
            if (_quad != null) Destroy(_quad.gameObject);

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Screen Fade";
            Destroy(go.GetComponent<Collider>());
            _quad = go.transform;
            _quad.SetParent(cam.transform, false);
            _quad.localPosition = new Vector3(0, 0, cam.nearClipPlane + 0.02f);
            _quad.localRotation = Quaternion.identity;
            _quad.localScale = Vector3.one * 2f;
            var shader = fadeShader != null ? fadeShader : Shader.Find("VXR/ScreenFade");
            _mat = new Material(shader);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            SetAlpha(0);
            return true;
        }

        void SetAlpha(float a)
        {
            var c = color; c.a = a;
            _mat.SetColor("_Color", c);
            _quad.gameObject.SetActive(a > 0.001f);
        }

        public IEnumerator FadeOut(float seconds) => Fade(1f, seconds);
        public IEnumerator FadeIn(float seconds) => Fade(0f, seconds);

        IEnumerator Fade(float to, float seconds)
        {
            if (!Ensure()) yield break;
            float from = _mat.GetColor("_Color").a;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                SetAlpha(Mathf.Lerp(from, to, t / seconds));
                yield return null;
            }
            SetAlpha(to);
        }
    }
}
