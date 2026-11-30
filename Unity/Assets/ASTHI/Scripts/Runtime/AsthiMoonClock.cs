using UnityEngine;

namespace Asthi
{
    /// The ember moon is the only clock. It sinks from high in the sky toward the horizon as the chapter's time runs out;
    /// near the end it swells and reddens. No UI anywhere — the player has to look up.
    public class AsthiMoonClock : MonoBehaviour
    {
        public Camera head;
        public Transform sceneRoot;
        public Renderer disc, glow;
        public float az = 28f, elStart = 40f, elEnd = 2f;
        public float duration = 240f;
        public float distance = 420f;
        public float sizeDeg = 9f;
        public bool running;
        public float elapsed;
        public float pulse;          // directors pulse it when drawing attention
        public float Progress => Mathf.Clamp01(elapsed / Mathf.Max(1f, duration));
        public float Remaining01 => 1f - Progress;
        static MaterialPropertyBlock mpb;

        public Vector3 Direction
        {
            get
            {
                float el = Mathf.Lerp(elStart, elEnd, Progress * Progress * 0.35f + Progress * 0.65f);
                var root = sceneRoot ? sceneRoot.rotation : Quaternion.identity;
                return root * Sph.Dir(az, el);
            }
        }

        public bool IsLookedAt(float maxAngle)
        {
            if (!head) return false;
            return Vector3.Angle(head.transform.forward, Direction) < maxAngle;
        }

        public void Tick(float dt)
        {
            if (running) elapsed += dt;
            pulse = Mathf.MoveTowards(pulse, 0f, dt * 0.6f);
            Vector3 c = head ? head.transform.position : Vector3.zero;
            Vector3 d = Direction;
            float late = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, Progress));
            float size = Mathf.Tan(sizeDeg * (1f + 0.35f * late) * 0.5f * Mathf.Deg2Rad) * 2f * distance;
            transform.position = c + d * distance;
            transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            if (disc) disc.transform.localScale = Vector3.one * size;
            if (glow) glow.transform.localScale = Vector3.one * size * 1.0f;
            mpb ??= new MaterialPropertyBlock();
            if (glow)
            {
                glow.GetPropertyBlock(mpb);
                mpb.SetFloat("_Intensity", 1.1f + 0.9f * late + pulse * 1.5f);
                glow.SetPropertyBlock(mpb);
            }
        }
    }
}
