using UnityEngine;

namespace Asthi
{
    /// Keeps the sky dome centred on the viewer.
    [ExecuteAlways]
    public class FollowCamera : MonoBehaviour
    {
        void LateUpdate() { Snap(); }
        public void Snap()
        {
            var c = Camera.main;
            if (c) transform.position = c.transform.position;
        }
    }
}
