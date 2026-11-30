using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asthi
{
    /// TITLE SCREEN — darkness, five moons ring out, the eclipse wakes, the celestial linework draws itself,
    /// the world condenses far-to-near, the vajra ignites and ASTHI is struck in gold on the score's hit.
    public class TitleSequence : AsthiSequence
    {
        public string timelineResource = "Data/title_timeline";
        public string nextScene = "Story";
        public Renderer diorama;
        public HaloFx[] moons;
        public HaloFx eclipse, sun, vajra;
        public TextFx asthi, deva, subtitle, prompt, lotus, ornTop, ornBottom;
        public ParticleSystem embers, dust;
        public float autoAdvanceAt = 48f;

        TitleTimeline tl;
        bool exiting; float exitT; AsyncOperation preload;
        float lastT = -1f;

        void Start()
        {
            tl = JsonUtility.FromJson<TitleTimeline>(Resources.Load<TextAsset>(timelineResource).text);
            Configure();
            if (externalClock) return;
            if (AsthiRig.Instance) AsthiRig.Instance.AlignRoot(sceneRoot);
            if (haptics) haptics.Load(tl.haptics);
            audioDirector.sceneRoot = sceneRoot;
            audioDirector.Begin(tl.music, tl.cues, tl.loops, 0.6);
        }

        public void Configure()
        {
            if (tl == null) tl = JsonUtility.FromJson<TitleTimeline>(Resources.Load<TextAsset>(timelineResource).text);
            var m = tl.marks;
            for (int i = 0; i < moons.Length && i < m.moons.Length; i++)
            {
                moons[i].on = m.moons[i]; moons[i].peak = 2.4f; moons[i].settle = 0.55f; moons[i].decay = 1.4f; moons[i].flicker = 0.06f;
            }
            eclipse.on = m.eclipse - 0.8f; eclipse.attack = 0.9f; eclipse.peak = 2.6f; eclipse.settle = 0.9f; eclipse.decay = 2.5f;
            sun.on = m.sun; sun.attack = 1.0f; sun.peak = 1.0f; sun.settle = 0.45f; sun.decay = 3f; sun.flicker = 0.08f;
            vajra.on = m.vajra; vajra.attack = 0.06f; vajra.peak = 4f; vajra.settle = 1.1f; vajra.decay = 0.8f; vajra.flicker = 0.35f;
            lotus.on = m.titleHit - 0.6f; lotus.revealDur = 0.6f; lotus.alphaDur = 0.6f; lotus.glow = 0.6f;
            ornTop.on = m.titleHit - 0.3f; ornTop.revealDur = 1.6f; ornTop.alphaDur = 0.8f; ornTop.glow = 0.4f;
            asthi.on = m.titleHit; asthi.revealDur = 0.75f; asthi.alphaDur = 0.25f; asthi.glow = 0.45f; asthi.sweepAt = m.sweep; asthi.sweepDur = 2.2f;
            deva.on = m.deva; deva.revealDur = 1.0f; deva.alphaDur = 1.2f; deva.glow = 0.45f; deva.sweepAt = m.sweep + 0.5f;
            ornBottom.on = m.deva - 0.2f; ornBottom.revealDur = 1.4f; ornBottom.alphaDur = 1.0f; ornBottom.glow = 0.35f;
            subtitle.on = m.subtitle; subtitle.revealDur = 1.6f; subtitle.alphaDur = 1.4f; subtitle.glow = 0.35f; subtitle.sweepAt = m.sweep + 0.9f;
            prompt.on = m.prompt; prompt.revealDur = 1.5f; prompt.alphaDur = 1.5f; prompt.glow = 0.3f; prompt.alphaMax = 0.75f;
        }

        void Update()
        {
            if (externalClock) return;
            float t = Clock();
            if (t < 0f) return;
            if (!exiting && AsthiRig.Instance && t > tl.marks.titleHit + 0.5f && AsthiRig.Instance.AnyTriggerDown()) BeginExit();
            if (!exiting && t > autoAdvanceAt) BeginExit();
            if (exiting)
            {
                exitT += Time.unscaledDeltaTime;
                fade = Mathf.SmoothStep(0f, 1f, exitT / tl.exit.fade);
                if (exitT > tl.exit.fade + 0.4f && preload != null) preload.allowSceneActivation = true;
            }
            Evaluate(t);
            if (haptics) haptics.Tick(exiting ? -1f : t);
        }

        void BeginExit()
        {
            exiting = true; exitT = 0f;
            audioDirector.FadeAll(tl.exit.fade);
            audioDirector.PlayOneShot2D(tl.exit.clip, tl.exit.vol);
            if (haptics) haptics.Pulse(0.6f);
            preload = SceneManager.LoadSceneAsync(nextScene);
            if (preload != null) preload.allowSceneActivation = false;
        }

        public override void Evaluate(float t)
        {
            var m = tl.marks;
            float mapT = tl.Warp(t);
            if (diorama)
            {
                diorama.GetPropertyBlock(MPB);
                MPB.SetFloat("_SeqTime", mapT);
                MPB.SetFloat("_AnimTime", t);
                MPB.SetFloat("_FadeOut", fade);
                MPB.SetFloat("_FrontIntensity", Mathf.Lerp(0.9f, 0.25f, Smooth(m.titleHit, m.titleHit + 6f, t)));
                diorama.SetPropertyBlock(MPB);
            }
            foreach (var h in moons) ApplyHalo(h, t);
            ApplyHalo(eclipse, t);
            ApplyHalo(sun, t, 0.8f + 0.2f * Mathf.Sin(t * 0.9f));
            ApplyHalo(vajra, t);

            float hitFlash = t >= m.titleHit ? Mathf.Exp(-(t - m.titleHit) * 2.5f) * 1.5f : 0f;
            float breath = t > m.titleHit + 3f ? 0.06f * Mathf.Sin((t - m.titleHit) * 0.8f) : 0f;
            ApplyText(lotus, t);
            ApplyText(ornTop, t);
            ApplyText(asthi, t, 1f, hitFlash + breath);
            ApplyText(ornBottom, t);
            ApplyText(deva, t);
            ApplyText(subtitle, t);
            float pulse = 0.65f + 0.35f * Mathf.Sin((t - m.prompt) * 2.2f);
            ApplyText(prompt, t, pulse);

            SetEmission(embers, Mathf.Lerp(0f, 14f, Smooth(m.sun - 2f, m.titleHit, t)) * (1f - fade));
            SetEmission(dust, Mathf.Lerp(2f, 7f, Smooth(0f, m.eclipse, t)) * (1f - fade));
            if (embers && lastT < m.titleHit && t >= m.titleHit) embers.Emit(90);
            lastT = t;
        }

        public override Vector2 PreviewLook(float t)
        {
            var m = tl.marks;
            // gaze path a first-time player naturally follows: up to the moons, down the axis, to the hero, to the title
            float el = Mathf.Lerp(30f, 38f, Smooth(0f, m.moons[0], t));
            el = Mathf.Lerp(el, 26f, Smooth(m.eclipse, m.eclipse + 3f, t));
            el = Mathf.Lerp(el, 6f, Smooth(m.eclipse + 3f, m.sun, t));
            el = Mathf.Lerp(el, -8f, Smooth(m.vajra, m.titleHit + 1f, t));
            float az = 10f * Mathf.Sin(Smooth(m.dadhichi, m.waves + 3f, t) * Mathf.PI) * (t < m.waves ? -1f : 1f);
            return new Vector2(az, el);
        }
    }
}
