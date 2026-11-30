using UnityEngine;

namespace Asthi
{
    /// Keeps a quad facing the player's head (hand embers, floating glows).
    public class AsthiBillboard : MonoBehaviour
    {
        Transform cam;
        void LateUpdate()
        {
            if (cam == null) { var c = Camera.main; if (c == null) return; cam = c.transform; }
            Face(cam);
        }

        public void Face(Transform c)
        {
            if (c) transform.rotation = Quaternion.LookRotation(transform.position - c.position, Vector3.up);
        }
    }
}
