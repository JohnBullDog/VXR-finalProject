using UnityEngine;

namespace VXR
{
    /// <summary>Keeps this transform pointed at a target (used for the animated passing-light spot).</summary>
    public class AimAt : MonoBehaviour
    {
        public Transform target;

        void LateUpdate()
        {
            if (target != null)
                transform.LookAt(target, Vector3.up);
        }
    }
}
