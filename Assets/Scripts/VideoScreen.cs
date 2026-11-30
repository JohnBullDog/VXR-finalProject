using UnityEngine;
using UnityEngine.Video;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VXR
{
    /// <summary>
    /// The computer screen on the desk. Plays the clips in <see cref="clips"/> through a VideoPlayer into the screen's
    /// render texture, with the sound coming from the computer. Point at the screen and select (trigger) to step
    /// through: off -> clip 1 -> clip 2 -> ... -> off. Public methods can be called from records or other events.
    /// </summary>
    [RequireComponent(typeof(VideoPlayer))]
    public class VideoScreen : MonoBehaviour
    {
        public VideoClip[] clips;
        [Tooltip("Renderer showing the video (uses the VideoPlayer's render texture).")]
        public Renderer screen;
        public AudioSource audioOut;
        public bool loop = true;
        public bool playOnStart;
        public int startClip;
        [Tooltip("Screen colour while switched off (a dead CRT).")]
        public Color offColor = new Color(0.012f, 0.014f, 0.014f);

        VideoPlayer _vp;
        XRBaseInteractable _interactable;
        Material _mat;
        int _current = -1;

        public int CurrentClip => _current;
        public bool IsPlaying => _vp != null && _vp.isPlaying;

        void Awake()
        {
            _vp = GetComponent<VideoPlayer>();
            _vp.playOnAwake = false;
            _vp.isLooping = loop;
            if (screen != null) _mat = screen.material;      // instance, so the asset isn't modified
            _interactable = GetComponent<XRBaseInteractable>();
            if (_interactable != null) _interactable.selectEntered.AddListener(OnSelected);
            SetScreenOn(false);
        }

        void Start()
        {
            if (playOnStart) PlayClip(startClip);
        }

        void OnDestroy()
        {
            if (_interactable != null) _interactable.selectEntered.RemoveListener(OnSelected);
        }

        [Tooltip("Off: pointing at the screen and pressing does nothing (the Story Director controls the screen).")]
        public bool manualControl = true;

        void OnSelected(SelectEnterEventArgs args) { if (manualControl) Next(); }

        /// <summary>Plays any clip (not just the ones in <see cref="clips"/>); null switches the screen off.</summary>
        public void PlayVideo(VideoClip clip, bool loopClip)
        {
            if (_vp == null) return;
            if (clip == null) { TurnOff(); return; }
            _current = -1;
            _vp.clip = clip;
            _vp.isLooping = loopClip;
            _vp.Play();
            SetScreenOn(true);
        }

        /// <summary>Plays clip i (wraps around).</summary>
        public void PlayClip(int i)
        {
            if (clips == null || clips.Length == 0 || _vp == null) return;
            i = ((i % clips.Length) + clips.Length) % clips.Length;
            _current = i;
            _vp.clip = clips[i];
            _vp.isLooping = loop;
            _vp.Play();
            SetScreenOn(true);
        }

        /// <summary>Off -> first clip -> next clip ... -> off.</summary>
        public void Next()
        {
            if (clips == null || clips.Length == 0) return;
            if (_current < 0) PlayClip(0);
            else if (_current + 1 >= clips.Length) TurnOff();
            else PlayClip(_current + 1);
        }

        public void TogglePause()
        {
            if (_vp == null) return;
            if (_vp.isPlaying) _vp.Pause();
            else if (_current >= 0) _vp.Play();
            else PlayClip(0);
        }

        public void TurnOff()
        {
            if (_vp != null) _vp.Stop();
            _current = -1;
            SetScreenOn(false);
        }

        void SetScreenOn(bool on)
        {
            if (_mat == null) return;
            if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", on ? Color.white : offColor);
        }
    }
}
