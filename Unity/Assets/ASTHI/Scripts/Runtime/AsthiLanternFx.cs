using UnityEngine;

namespace Asthi
{
    /// The ember lantern — the only true light. Ignition (from the flint gesture) sets how alive it is; raising it
    /// (left trigger held) throws the light wide. Breathing flicker, strike flashes, ember sparks, a humming core.
    public class AsthiLanternFx : MonoBehaviour
    {
        public AsthiWorldLighting world;
        public Renderer glow, core;
        public ParticleSystem embers;
        [Range(0, 1)] public float ignition;
        [Range(0, 1)] public float raise;
        public float lowRadius = 2.8f, highRadius = 7.5f, maxIntensity = 2.4f;
        public float flash;
        public float dimFactor = 1f;            // directors can choke the light (fail state)
        public float Light01 { get; private set; }
        AsthiSfx.LoopHandle hum, fire;
        float t;
        static MaterialPropertyBlock mpb;

        public void StartAudio()
        {
            if (hum != null) return;
            hum = AsthiSfx.Loop("loop_lantern_hum", transform.position, 0f, true, 1.5f);
            fire = AsthiSfx.Loop("loop_fire_small", transform.position, 0f, true, 1.5f);
        }

        public void StopAudio() { hum?.Stop(); fire?.Stop(); hum = fire = null; }

        public void Tick(float dt)
        {
            t += dt;
            flash = Mathf.MoveTowards(flash, 0f, dt * 3.5f);
            float flick = 0.86f + 0.10f * Mathf.PerlinNoise(t * 7.3f, 0.3f) + 0.06f * Mathf.Sin(t * 23f) * Mathf.PerlinNoise(t * 2f, 4f);
            float ig = Mathf.SmoothStep(0f, 1f, ignition);
            float baseI = Mathf.Lerp(0.035f, 1f, ig) * Mathf.Lerp(0.6f, 1f, raise);
            float intensity = (baseI * flick * maxIntensity + flash * 2.2f) * dimFactor;
            float radius = Mathf.Lerp(lowRadius, highRadius, raise) * Mathf.Lerp(0.35f, 1f, ig) * (0.97f + 0.03f * flick) + flash * 1.5f;
            Light01 = Mathf.Clamp01(intensity / maxIntensity);
            if (world)
            {
                world.lanternIntensity = intensity;
                world.lanternRadius = radius;
            }
            mpb ??= new MaterialPropertyBlock();
            if (glow)
            {
                glow.GetPropertyBlock(mpb); mpb.SetFloat("_Intensity", (0.15f + 0.8f * ig) * flick * dimFactor + flash * 1.0f); glow.SetPropertyBlock(mpb);
                glow.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 0.55f, ig) * Mathf.Lerp(0.85f, 1.15f, raise);
            }
            if (core)
            {
                core.GetPropertyBlock(mpb); mpb.SetFloat("_Intensity", (0.5f + 2.5f * ig) * flick * dimFactor + flash * 3f); core.SetPropertyBlock(mpb);
            }
            if (embers) { var em = embers.emission; em.rateOverTime = 1f + 10f * ig * dimFactor; }
            if (hum != null) { hum.SetPosition(transform.position); hum.SetVolume(0.55f * ig * dimFactor); }
            if (fire != null) { fire.SetPosition(transform.position); fire.SetVolume(Mathf.Clamp01(ig * 1.4f) * 0.7f * dimFactor); }
        }
    }
}
