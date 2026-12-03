using UnityEngine;

namespace VXR
{
    /// <summary>
    /// A window that can be smashed: <see cref="Break"/> swaps the intact window for its damaged version (a copy of the
    /// window mesh with one column's glass and bars knocked out and jagged shards left in the frame), bursts the glass
    /// particles, plays the smash and lets the outside in (the rain gets louder).
    /// Made by VXR > Story > Set Up Robot Rampage (the Rampage ending's robot breaks out through it).
    /// </summary>
    public class WindowBreak : MonoBehaviour
    {
        [Tooltip("The intact window (hidden when it breaks).")]
        public MeshRenderer intact;
        [Tooltip("The damaged window (shown when it breaks). Lightmapped like the intact one.")]
        public MeshRenderer broken;
        [Tooltip("Played together when it breaks (glass shards, floor shards, dust).")]
        public ParticleSystem[] bursts;
        public AudioSource smashSource;
        public AudioClip smash;
        [Tooltip("Sounds from outside that get louder through the hole (e.g. the rain at this window).")]
        public SoundVolume[] louderOutside;
        public float louderBy = 1.8f;

        public bool IsBroken { get; private set; }
        /// <summary>Middle of the hole, where whatever breaks it goes through.</summary>
        public Vector3 HoleCentre => broken != null ? broken.transform.TransformPoint(holeCentreLocal) : transform.position;
        [HideInInspector] public Vector3 holeCentreLocal;

        void Awake()
        {
            if (broken != null) broken.gameObject.SetActive(false);
        }

        public void Break()
        {
            if (IsBroken) return;
            IsBroken = true;
            if (broken != null)
            {
                if (intact != null)
                {
                    broken.lightmapIndex = intact.lightmapIndex;
                    broken.lightmapScaleOffset = intact.lightmapScaleOffset;
                }
                broken.gameObject.SetActive(true);
            }
            if (intact != null) intact.enabled = false;
            if (bursts != null) foreach (var p in bursts) if (p != null) p.Play(true);
            if (smashSource != null && smash != null) smashSource.PlayOneShot(smash);
            if (louderOutside != null)
                foreach (var s in louderOutside) if (s != null) { s.volume = Mathf.Clamp01(s.volume * louderBy); s.Apply(); }
        }

        /// <summary>Puts the window back (for testing).</summary>
        public void Restore()
        {
            if (!IsBroken) return;
            IsBroken = false;
            if (broken != null) broken.gameObject.SetActive(false);
            if (intact != null) intact.enabled = true;
            if (bursts != null) foreach (var p in bursts) if (p != null) p.Clear(true);
            if (louderOutside != null)
                foreach (var s in louderOutside) if (s != null) { s.volume /= louderBy; s.Apply(); }
        }
    }
}
