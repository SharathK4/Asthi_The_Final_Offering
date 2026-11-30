using UnityEngine;

namespace Asthi
{
    /// The cross-staff carried upright like a pilgrim's crook (image 20): it follows the right hand, but its swing is damped toward a
    /// point in front of his hip and it always stands near-vertical, leaning a few degrees into his motion. When planted it stays put.
    public class AsthiStaffHold : MonoBehaviour
    {
        public Transform hand, pilgrim;
        public float gripHeight = 1.0f;                       // grip point above the staff's foot
        public Vector3 restLocal = new Vector3(0.30f, 0.98f, 0.26f);   // where the grip rests in the pilgrim's frame
        [Range(0, 1)] public float follow = 0.45f;
        public bool planted; public Vector3 plantPos;
        public Renderer glow; public float glowHeight = 2.05f;      // the golden cross halo, lit when planted (image 20)
        Vector3 lastGrip, lean; bool init;

        void LateUpdate() { if (Application.isPlaying) Tick(Mathf.Min(Time.deltaTime, 1f / 30f)); }

        public void Plant(Vector3 groundPoint) { planted = true; plantPos = groundPoint; }
        public void Lift() { planted = false; init = false; }

        public void Tick(float dt)
        {
            if (dt <= 0f || !pilgrim) return;
            var sr = GetComponentInChildren<Renderer>();
            if (sr && sr != glow) { var mpb = new MaterialPropertyBlock(); sr.GetPropertyBlock(mpb); mpb.SetColor("_EmisColor", new Color(1f, 0.66f, 0.3f)); mpb.SetFloat("_EmisLevel", planted ? 2.2f : 0f); sr.SetPropertyBlock(mpb); }
            if (glow) { glow.enabled = planted; if (planted) glow.transform.position = plantPos + Vector3.up * (glowHeight - 0.18f) - Vector3.up * 0.8f; }
            if (planted)
            {
                transform.position = plantPos + Vector3.down * 0.18f;      // the iron foot sinks into the turf
                transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(pilgrim.forward, Vector3.up).normalized, Vector3.up);
                return;
            }
            Vector3 rest = pilgrim.TransformPoint(restLocal);
            Vector3 grip = hand ? Vector3.Lerp(rest, hand.position, follow) : rest;
            if (!init) { lastGrip = grip; lean = Vector3.zero; init = true; }
            Vector3 vel = (grip - lastGrip) / dt; lastGrip = grip;
            lean = Vector3.Lerp(lean, Vector3.ClampMagnitude(new Vector3(vel.x, 0f, vel.z) * 0.035f, 0.12f), 1f - Mathf.Exp(-dt * 6f));
            Vector3 up = (Vector3.up + lean).normalized;
            transform.position = grip - up * gripHeight;
            Vector3 fwd = Vector3.ProjectOnPlane(pilgrim.forward, up).normalized;
            transform.rotation = Quaternion.LookRotation(fwd, up);
        }
    }
}
