using System;
using UnityEngine;

namespace Asthi
{
    [Serializable]
    public class TextFx
    {
        public Renderer r;
        public float on = 9999f, revealDur = 1.2f, alphaDur = 0.8f, off = 9999f, offDur = 1f;
        public float sweepAt = -1f, sweepDur = 1.6f;
        public float glow = 0.5f;
        public float alphaMax = 1f;
    }

    [Serializable]
    public class HaloFx
    {
        public Renderer r;
        public float on = 9999f, peak = 2f, settle = 0.8f, attack = 0.2f, decay = 1.6f, flicker = 0.1f, off = 9999f, offDur = 1f;
    }

    /// Shared clock + helpers. Visual time follows the DSP clock (smoothed) so light lands exactly on the music.
    public abstract class AsthiSequence : MonoBehaviour
    {
        public Transform sceneRoot;
        public AsthiAudioDirector audioDirector;
        public AsthiHaptics haptics;
        [Tooltip("Preview/offline rendering drives time from outside.")]
        public bool externalClock;

        protected float fade = 0f;          // global exit fade 0..1
        double vis; bool visInit;
        static MaterialPropertyBlock mpb;
        protected static MaterialPropertyBlock MPB => mpb ??= new MaterialPropertyBlock();

        public abstract void Evaluate(float t);
        /// Where a preview camera should look at time t (az, el in degrees, around the scene root).
        public abstract Vector2 PreviewLook(float t);

        protected float Clock()
        {
            if (audioDirector == null || !audioDirector.Started) return -1f;
            double target = audioDirector.Elapsed;
            if (!visInit) { vis = target; visInit = true; }
            vis += Time.unscaledDeltaTime;
            double err = target - vis;
            if (Math.Abs(err) > 0.12) vis = target; else vis += err * 0.08;
            return (float)vis;
        }

        protected static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        protected void ApplyText(TextFx f, float t, float extraAlpha = 1f, float ignite = 0f, float melt = 0f)
        {
            if (f == null || f.r == null) return;
            float reveal = Mathf.Clamp01((t - f.on) / Mathf.Max(0.01f, f.revealDur));
            float a = Smooth(f.on, f.on + f.alphaDur, t) * (1f - Smooth(f.off, f.off + f.offDur, t)) * extraAlpha * (1f - fade) * f.alphaMax;
            float sweep = f.sweepAt >= 0f ? Mathf.Lerp(-0.3f, 1.4f, Mathf.Clamp01((t - f.sweepAt) / f.sweepDur)) : -1f;
            f.r.enabled = a > 0.001f;
            if (!f.r.enabled) return;
            f.r.GetPropertyBlock(MPB);
            MPB.SetFloat("_Reveal", reveal);
            MPB.SetFloat("_Alpha", a);
            MPB.SetFloat("_SweepPos", sweep);
            MPB.SetFloat("_GlowStrength", f.glow);
            MPB.SetFloat("_Ignite", ignite);
            MPB.SetFloat("_Melt", melt);
            f.r.SetPropertyBlock(MPB);
        }

        protected float HaloLevel(HaloFx h, float t)
        {
            if (t < h.on) return 0f;
            float x = t - h.on;
            float v = x < h.attack ? Mathf.Lerp(0f, h.peak, x / h.attack)
                                   : Mathf.Lerp(h.settle, h.peak, Mathf.Exp(-(x - h.attack) * (3f / Mathf.Max(0.05f, h.decay))));
            v *= 1f + h.flicker * (Mathf.PerlinNoise(t * 3.1f, h.on * 7.7f) - 0.5f) * 2f;
            v *= 1f - Smooth(h.off, h.off + h.offDur, t);
            return v * (1f - fade);
        }

        protected void ApplyHalo(HaloFx h, float t, float mul = 1f)
        {
            if (h == null || h.r == null) return;
            float v = HaloLevel(h, t) * mul;
            h.r.enabled = v > 0.001f;
            if (!h.r.enabled) return;
            h.r.GetPropertyBlock(MPB);
            MPB.SetFloat("_Intensity", v);
            h.r.SetPropertyBlock(MPB);
        }

        protected static void SetEmission(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var e = ps.emission; e.rateOverTime = rate;
        }
    }
}
