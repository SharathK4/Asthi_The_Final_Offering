using UnityEngine;

namespace Asthi
{
    /// Turns a vertical light shape (the red pillar) around its own axis to face the viewer.
    public class MeadowYawFace : MonoBehaviour
    {
        void LateUpdate() { if (Camera.main) Face(Camera.main.transform); }
        public void Face(Transform cam)
        {
            var d = cam.position - transform.position; d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(-d.normalized, Vector3.up);
        }
    }
}
