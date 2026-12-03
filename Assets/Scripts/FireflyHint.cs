using UnityEngine;
using UnityEngine.Rendering;

namespace VXR
{
    /// <summary>
    /// A swarm of fireflies that drift in from the dark and gather around something, as a quiet hint
    /// ("over here"). <see cref="Show"/> sends them to a target, <see cref="Hide"/> scatters them and fades them out.
    /// The Story Director uses it to point at the next record after the player has gone a while without playing one.
    /// The flies are made at runtime: small camera-facing quads with the VXR/Firefly glow material.
    /// </summary>
    public class FireflyHint : MonoBehaviour
    {
        [Tooltip("VXR/Firefly material (additive glow).")]
        public Material material;
        [Tooltip("This swarm's glow colour (e.g. a slight tint per story track). Its light takes the same colour.")]
        public Color color = new Color(0.85f, 1f, 0.35f, 1f);
        [Range(1, 40)] public int count = 14;
        [Tooltip("Size of one fly's glow quad, in metres (each fly gets a random size in this range).")]
        public Vector2 size = new Vector2(0.035f, 0.055f);

        [Header("Movement")]
        [Tooltip("How far around the target they hover.")]
        public float gatherRadius = 0.3f;
        [Tooltip("Height band above / below the target's centre they keep to.")]
        public float gatherHeight = 0.18f;
        [Tooltip("Where they come from: this far out from the target, in random directions.")]
        public float spawnDistance = 3.5f;
        [Tooltip("Roughly how many seconds the swarm takes to arrive.")]
        public float arriveSeconds = 5f;
        [Tooltip("How fast they wander around once there.")]
        public float wanderSpeed = 0.35f;

        [Header("Fade")]
        public float fadeInSeconds = 2.5f;
        public float fadeOutSeconds = 1.8f;

        [Header("Light (optional)")]
        [Tooltip("A faint point light that follows the swarm so the record catches some of the glow. Empty = none.")]
        public Light glowLight;
        public float lightIntensity = 0.25f;

        public bool IsShowing => _showing;
        public Transform Target => _target;

        struct Fly { public Transform t; public Vector3 pos, vel, scatter; public float seed, scale; }

        Fly[] _flies;
        Transform _target;
        Vector3 _targetPoint;
        bool _showing;
        float _fade;
        Material _mat;
        static readonly int FadeId = Shader.PropertyToID("_Fade");

        void Awake()
        {
            if (material == null)
            {
                var sh = Shader.Find("VXR/Firefly");
                if (sh != null) material = new Material(sh);
            }
            _mat = material != null ? new Material(material) : null;
            if (_mat != null) { _mat.SetFloat(FadeId, 0f); _mat.SetColor("_Color", color); }
            if (glowLight != null) { glowLight.color = color; glowLight.intensity = 0f; glowLight.shadows = LightShadows.None; glowLight.enabled = false; }
            Build();
            SetVisible(false);
        }

        void OnDestroy() { if (_mat != null) Destroy(_mat); }

        void Build()
        {
            var mesh = Quad();
            _flies = new Fly[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Firefly " + (i + 1));
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                // each fly's size is a little different; the shader also reads it as the fly's blink seed
                float s = Random.Range(size.x, size.y);
                _flies[i] = new Fly { t = go.transform, seed = Random.value * 100f, scale = s };
                go.transform.localScale = Vector3.one * s;
            }
        }

        static Mesh Quad()
        {
            var m = new Mesh { name = "Firefly Quad" };
            m.vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.bounds = new Bounds(Vector3.zero, Vector3.one);
            return m;
        }

        /// <summary>Sends the fireflies to <paramref name="target"/> (they fly in from around it).</summary>
        public void Show(Transform target)
        {
            if (target == null || _flies == null) return;
            bool wasHidden = !_showing && _fade <= 0.001f;
            _target = target;
            _showing = true;
            _targetPoint = Centre(target);
            if (wasHidden)
            {
                for (int i = 0; i < _flies.Length; i++)
                {
                    var dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y) * 0.5f + 0.1f;
                    _flies[i].pos = _targetPoint + dir.normalized * spawnDistance * Random.Range(0.6f, 1.1f);
                    _flies[i].vel = Vector3.zero;
                }
                SetVisible(true);
            }
        }

        /// <summary>Scatters the fireflies and fades them out.</summary>
        public void Hide()
        {
            if (!_showing) return;
            _showing = false;
            for (int i = 0; i < _flies.Length; i++)
            {
                var dir = Random.onUnitSphere; dir.y = Mathf.Abs(dir.y);
                _flies[i].scatter = _flies[i].pos + dir * spawnDistance;
            }
        }

        static Vector3 Centre(Transform t)
        {
            var r = t.GetComponentInChildren<Renderer>();
            return r != null ? r.bounds.center : t.position;
        }

        void SetVisible(bool on)
        {
            foreach (var f in _flies) if (f.t != null) f.t.gameObject.SetActive(on);
            if (glowLight != null) glowLight.enabled = on;
        }

        void Update()
        {
            if (_flies == null) return;
            float dt = Time.deltaTime;
            _fade = Mathf.MoveTowards(_fade, _showing ? 1f : 0f, dt / Mathf.Max(0.01f, _showing ? fadeInSeconds : fadeOutSeconds));
            if (!_showing && _fade <= 0f)
            {
                if (_flies.Length > 0 && _flies[0].t.gameObject.activeSelf) SetVisible(false);
                return;
            }
            if (_mat != null) _mat.SetFloat(FadeId, _fade);
            if (_target != null && _showing) _targetPoint = Centre(_target);   // follows a record that's picked up

            var cam = Camera.main != null ? Camera.main.transform : null;
            float time = Time.time;
            float pull = 2.5f / Mathf.Max(0.5f, arriveSeconds);   // spring strength toward the goal
            Vector3 mid = Vector3.zero;
            for (int i = 0; i < _flies.Length; i++)
            {
                ref var f = ref _flies[i];
                Vector3 goal;
                if (_showing)
                {
                    // a slow orbit around the target, each on its own radius, height and speed, plus a little noise
                    float a = f.seed * 6.283f + time * wanderSpeed * (0.6f + 0.8f * Mathf.PerlinNoise(f.seed, 0.3f));
                    float r = gatherRadius * (0.45f + 0.55f * Mathf.PerlinNoise(f.seed * 1.7f, time * 0.15f));
                    float h = gatherHeight * (Mathf.PerlinNoise(f.seed * 2.3f, time * 0.2f) * 2f - 1f);
                    goal = _targetPoint + new Vector3(Mathf.Cos(a) * r, h + gatherHeight * 0.4f, Mathf.Sin(a) * r);
                }
                else goal = f.scatter;

                Vector3 jitter = new Vector3(Mathf.PerlinNoise(f.seed, time * 0.9f) - 0.5f,
                                             Mathf.PerlinNoise(f.seed + 7f, time * 0.9f) - 0.5f,
                                             Mathf.PerlinNoise(f.seed + 13f, time * 0.9f) - 0.5f) * 0.12f;
                f.vel += ((goal - f.pos) * pull * pull + jitter - f.vel * pull * 1.4f) * dt;
                f.pos += f.vel * dt;
                f.t.position = f.pos;
                if (cam != null) f.t.rotation = Quaternion.LookRotation(f.pos - cam.position, cam.up);
                mid += f.pos;
            }
            if (glowLight != null && _flies.Length > 0)
            {
                glowLight.transform.position = mid / _flies.Length;
                glowLight.intensity = lightIntensity * _fade * (0.85f + 0.15f * Mathf.Sin(time * 2.1f));
            }
        }
    }
}
