using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace VXR
{
    /// <summary>
    /// Runtime Quest performance settings: fixed foveated rendering level and frame rate target.
    /// </summary>
    public class QuestPerformance : MonoBehaviour
    {
        [Range(0f, 1f)]
        [Tooltip("0 = off, 1 = strongest foveation. ~0.6 is hard to notice and saves a lot of GPU.")]
        public float foveationLevel = 0.6f;
        public int targetFrameRate = 72;

        readonly List<XRDisplaySubsystem> _displays = new List<XRDisplaySubsystem>();
        bool _applied;

        void Start()
        {
            Application.targetFrameRate = targetFrameRate;
            QualitySettings.vSyncCount = 0;
        }

        void Update()
        {
            if (_applied) return;
            SubsystemManager.GetSubsystems(_displays);
            foreach (var d in _displays)
            {
                if (!d.running) continue;
                d.foveatedRenderingLevel = foveationLevel;
                d.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.None;
                _applied = true;
            }
        }
    }
}
