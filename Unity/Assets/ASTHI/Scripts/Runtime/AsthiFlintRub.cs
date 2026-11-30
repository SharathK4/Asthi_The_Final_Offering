using UnityEngine;

namespace Asthi
{
    /// The awakening gesture: bring both controllers together and rub them up and down like striking flint.
    /// Every stroke reversal while the hands are close is a "strike"; friction speed feeds the flame's energy.
    public class AsthiFlintRub
    {
        public float Energy { get; private set; }
        public float Closeness { get; private set; }
        public float RubSpeed { get; private set; }
        public int Strikes { get; private set; }
        public System.Action<float, Vector3> OnStrike;   // (strength 0..1, midpoint in tracking space)

        public float closeDist = 0.16f, releaseDist = 0.22f, gain = 0.16f, decay = 0.015f;
        Vector3 pL, pR; bool init, close; float lastSign; float cooldown; float smoothRel;

        public void Reset() { Energy = 0f; Strikes = 0; init = false; }

        public void Tick(float dt, bool valid, Vector3 l, Vector3 r)
        {
            cooldown -= dt;
            if (!valid || dt <= 0f) { Closeness = 0f; RubSpeed = 0f; return; }
            if (!init) { pL = l; pR = r; init = true; return; }
            Vector3 vL = (l - pL) / dt, vR = (r - pR) / dt;
            pL = l; pR = r;
            float d = Vector3.Distance(l, r);
            close = close ? d < releaseDist : d < closeDist;
            Closeness = Mathf.Clamp01(1f - (d - 0.05f) / (releaseDist - 0.05f));
            Vector3 rel = vL - vR;
            float relSpeed = rel.magnitude;
            smoothRel = Mathf.Lerp(smoothRel, relSpeed, 1f - Mathf.Exp(-dt * 12f));
            RubSpeed = close ? smoothRel : 0f;
            if (close)
            {
                Energy = Mathf.Clamp01(Energy + Mathf.Min(RubSpeed, 2.5f) * gain * dt);
                // stroke reversal along the dominant axis of the relative motion = a strike
                float axis = Mathf.Abs(rel.y) > Mathf.Abs(rel.x) ? rel.y : rel.x;
                float sign = Mathf.Sign(axis);
                if (relSpeed > 0.45f && sign != lastSign && cooldown <= 0f)
                {
                    lastSign = sign; cooldown = 0.09f; Strikes++;
                    OnStrike?.Invoke(Mathf.Clamp01(relSpeed / 2.0f), (l + r) * 0.5f);
                }
            }
            else
            {
                Energy = Mathf.Max(0f, Energy - decay * dt);
            }
        }

        /// Lets a director force the flame to full (e.g. accessibility skip).
        public void Force(float e) => Energy = Mathf.Clamp01(e);
    }
}
