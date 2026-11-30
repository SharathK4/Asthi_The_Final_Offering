using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asthi
{
    public static class AsthiTextFx
    {
        static MaterialPropertyBlock mpb;
        public static void Apply(Renderer r, float alpha, float reveal = 1f, float glow = 0.35f, float sweep = -1f, float ignite = 0f)
        {
            if (!r) return;
            r.enabled = alpha > 0.002f;
            if (!r.enabled) return;
            mpb ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetFloat("_Alpha", Mathf.Clamp01(alpha));
            mpb.SetFloat("_Reveal", Mathf.Clamp01(reveal));
            mpb.SetFloat("_GlowStrength", glow);
            mpb.SetFloat("_SweepPos", sweep);
            mpb.SetFloat("_Ignite", ignite);
            r.SetPropertyBlock(mpb);
        }
        public static void Colors(Renderer r, Color top, Color bottom, Color glow)
        {
            if (!r) return;
            mpb ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_ColorTop", top); mpb.SetColor("_ColorBottom", bottom); mpb.SetColor("_GlowColor", glow);
            r.SetPropertyBlock(mpb);
        }
    }

    /// Shared plumbing for interactive chapters: clock, fade sphere, music beds that duck under the narrator,
    /// world-locked cards, preview hooks.
    public abstract class AsthiChapter : MonoBehaviour
    {
        public AsthiRig rig;
        public Camera head;
        public AsthiWorldLighting world;
        public AsthiPilgrim pilgrim;
        public AsthiLanternFx lantern;
        public AsthiMoonClock moon;
        public AsthiNarrator narrator;
        public Renderer fadeSphere;
        public bool preview;

        protected float T, stateT;
        protected float fade = 1f, fadeTarget = 0f, fadeSpeed = 0.6f;
        string pendingScene; float sceneDelay = -1f;
        AsthiSfx.LoopHandle musA, musB; float musAVol, musBVol, musAT, musBT;

        public float Time01 => T;
        public abstract Vector3 PreviewLookTarget();

        protected virtual void Start()
        {
            if (preview) return;
            AsthiSfx.PreviewMode = false;
            if (rig && rig.head) head = rig.head;
            Begin();
        }

        public abstract void Begin();
        protected abstract void Step(float dt);

        void Update()
        {
            if (preview) return;
            Tick(Mathf.Min(Time.deltaTime, 0.05f));
        }

        public void Tick(float dt)
        {
            T += dt; stateT += dt;
            AsthiSfx.Clock = T;
            if (world && preview) world.timeOverride = T;
            Step(dt);
            fade = Mathf.MoveTowards(fade, fadeTarget, dt * fadeSpeed);
            AsthiTextFx.Apply(fadeSphere, fade, 1f, 0f);
            if (fadeSphere && head) fadeSphere.transform.position = head.transform.position;
            float duck = narrator ? narrator.Duck : 1f;
            if (musA != null) musA.SetVolume(musAVol * duck);
            if (musB != null) musB.SetVolume(musBVol * duck);
            musAVol = Mathf.MoveTowards(musAVol, musAT, dt * 0.25f);
            musBVol = Mathf.MoveTowards(musBVol, musBT, dt * 0.25f);
            if (sceneDelay > 0f)
            {
                sceneDelay -= dt;
                if (sceneDelay <= 0f && !preview && pendingScene != null) SceneManager.LoadScene(pendingScene);
            }
            if (world) world.Push();
        }

        protected void SetState(ref int state, int s) { state = s; stateT = 0f; }

        protected void Music(string clip, float vol)
        {
            // crossfade: the current bed slides to slot B and fades out, the new one fades in on slot A
            musB?.Stop();
            musB = musA; musBVol = musAVol; musBT = 0f;
            musA = AsthiSfx.Loop(clip, Vector3.zero, 0f, false); musAVol = 0f; musAT = vol;
        }

        protected void MusicOff() { musAT = 0f; musBT = 0f; }

        protected void LoadScene(string name, float fadeTime)
        {
            fadeTarget = 1f; fadeSpeed = 1f / Mathf.Max(0.1f, fadeTime);
            pendingScene = name; sceneDelay = fadeTime + 0.2f;
        }

        protected Vector3 Ahead(float az, float el, float dist)
        {
            float yaw = pilgrim ? pilgrim.rigYaw : 0f;
            Vector3 from = head ? head.transform.position : Vector3.zero;
            return from + Quaternion.Euler(0, yaw, 0) * Sph.Dir(az, el) * dist;
        }

        protected static void Place(Renderer r, Vector3 pos, Vector3 lookFrom)
        {
            if (!r) return;
            r.transform.position = pos;
            r.transform.rotation = Quaternion.LookRotation(pos - lookFrom);
        }
    }
}
