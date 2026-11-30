using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asthi
{
    [Serializable]
    public class StoryPanel
    {
        public string name;
        public Renderer r;
        public TextFx label, lore, underline;
        public ParticleSystem particles;
        [NonSerialized] public StoryPanelDef def;
    }

    /// STORY LINE — six panels in darkness, uncovered only by light, each where it means the most:
    /// the drought on the horizon, the sage face to face, the hands offered at your chest, the forge sparking toward you,
    /// the serpent coiled overhead, the first river at your feet.
    public class StorySequence : AsthiSequence
    {
        public string timelineResource = "Data/story_timeline";
        public string nextScene = "StartMenu";
        public StoryPanel[] panels;
        public TextFx epigraph, title, subtitle, tagline, prompt;
        public ParticleSystem titleEmbers;
        [Tooltip("A small ember that drifts to the next panel so the player always knows where to turn.")]
        public Renderer guide;
        public AudioSource guideAudio;

        struct Leg { public float t0, t1; public Vector3 a, b; }
        Leg[] legs;
        static Vector3 Near(StoryPanelDef d) => new Vector3(d.az, d.el, 2.6f);

        StoryTimeline tl;
        float lastT = -1f;
        bool ending; float endT; AsyncOperation preload;

        void Start()
        {
            Load();
            if (externalClock) return;
            if (AsthiRig.Instance) AsthiRig.Instance.AlignRoot(sceneRoot);
            if (haptics) haptics.Load(tl.haptics);
            audioDirector.sceneRoot = sceneRoot;
            audioDirector.Begin(tl.music, tl.cues, tl.loops, 0.5);
        }

        public void Load()
        {
            if (tl != null) return;
            tl = JsonUtility.FromJson<StoryTimeline>(Resources.Load<TextAsset>(timelineResource).text);
            foreach (var p in panels)
            {
                p.def = Array.Find(tl.panels, d => d.name == p.name);
                if (p.def == null) continue;
                float s = p.def.start;
                p.label.on = s + 2.2f; p.label.revealDur = 1.1f; p.label.alphaDur = 0.9f; p.label.off = p.def.end - 1.0f; p.label.offDur = 0.8f; p.label.glow = 0.35f;
                p.underline.on = s + 2.6f; p.underline.revealDur = 0.6f; p.underline.alphaDur = 0.6f; p.underline.off = p.def.end - 1.0f; p.underline.offDur = 0.8f; p.underline.glow = 0.6f;
                p.lore.on = s + 3.0f; p.lore.revealDur = 1.8f; p.lore.alphaDur = 1.4f; p.lore.off = p.def.end - 1.1f; p.lore.offDur = 0.9f; p.lore.glow = 0.25f; p.lore.alphaMax = 0.9f;
            }
            var m = tl.marks;
            epigraph.on = m.epigraph[0]; epigraph.revealDur = 2.0f; epigraph.alphaDur = 1.2f; epigraph.off = m.epigraph[1]; epigraph.offDur = 1.0f; epigraph.glow = 0.25f;
            title.on = m.titleIn; title.revealDur = 1.8f; title.alphaDur = 0.6f; title.glow = 0.5f; title.sweepAt = m.titleIn + 1.2f; title.sweepDur = 2.0f;
            subtitle.on = m.titleIn + 1.0f; subtitle.revealDur = 1.5f; subtitle.alphaDur = 1.0f; subtitle.glow = 0.35f; subtitle.off = m.titleHit + 0.9f; subtitle.offDur = 1.2f;
            tagline.on = m.tagline; tagline.revealDur = 2.2f; tagline.alphaDur = 1.6f; tagline.off = m.fadeOut; tagline.offDur = 2.0f; tagline.glow = 0.3f;
            prompt.on = m.end - 1.5f; prompt.revealDur = 1.5f; prompt.alphaDur = 1.5f; prompt.glow = 0.3f; prompt.alphaMax = 0.7f;

            var lg = new System.Collections.Generic.List<Leg>();
            var defs = Array.FindAll(panels, p => p.def != null);
            if (defs.Length > 0)
            {
                lg.Add(new Leg { t0 = m.epigraph[1] - 0.7f, t1 = defs[0].def.start - 0.15f, a = new Vector3(0f, -3f, 3.0f), b = Near(defs[0].def) });
                for (int i = 0; i < defs.Length - 1; i++)
                    lg.Add(new Leg { t0 = defs[i].def.end - 1.3f, t1 = defs[i + 1].def.start - 0.15f, a = Near(defs[i].def), b = Near(defs[i + 1].def) });
                lg.Add(new Leg { t0 = defs[defs.Length - 1].def.end - 1.2f, t1 = m.titleIn - 0.2f, a = Near(defs[defs.Length - 1].def), b = new Vector3(0f, 6.5f, 2.9f) });
            }
            legs = lg.ToArray();
        }

        void UpdateGuide(float t)
        {
            if (guide == null || legs == null) return;
            float alpha = 0f; Vector3 s = Vector3.zero;
            foreach (var l in legs)
            {
                if (t < l.t0 || t > l.t1) continue;
                float u = Mathf.InverseLerp(l.t0, l.t1, t);
                float e = Mathf.SmoothStep(0f, 1f, u);
                s = Vector3.Lerp(l.a, l.b, e);
                s.y += Mathf.Sin(u * Mathf.PI) * 7f + Mathf.Sin(t * 5.3f) * 0.4f;
                s.x += Mathf.Sin(t * 4.1f) * 0.4f;
                alpha = Smooth(0f, 0.12f, u) * (1f - Smooth(0.82f, 1f, u));
                break;
            }
            alpha *= 1f - fade;
            guide.enabled = alpha > 0.001f;
            if (guide.enabled)
            {
                guide.transform.position = (sceneRoot ? sceneRoot : transform).TransformPoint(Sph.Pos(s.x, s.y, s.z));
                guide.GetPropertyBlock(MPB);
                MPB.SetFloat("_Intensity", alpha * (1.4f + 0.3f * Mathf.PerlinNoise(t * 7f, 3f)));
                guide.SetPropertyBlock(MPB);
            }
            if (guideAudio && !externalClock)
            {
                if (!guideAudio.isPlaying && audioDirector.Started) guideAudio.Play();
                guideAudio.volume = alpha * 0.35f;
            }
        }

        void Update()
        {
            if (externalClock) return;
            float t = Clock();
            if (t < 0f) return;
            if (!ending && t > tl.marks.end && AsthiRig.Instance && AsthiRig.Instance.AnyTriggerDown()) BeginEnd();
            if (!ending && t > tl.marks.end + 3f) BeginEnd();                  // never wait in the dark: on to the menu
            if (ending)
            {
                endT += Time.unscaledDeltaTime;
                fade = Mathf.SmoothStep(0f, 1f, endT / 1.5f);
                if (endT > 1.9f && preload != null) preload.allowSceneActivation = true;
                if (endT > 6f) { endT = -999f; SceneManager.LoadScene(nextScene); }   // fallback if the async load stalls
            }
            Evaluate(t);
            if (haptics) haptics.Tick(t);
        }

        void BeginEnd()
        {
            ending = true; endT = 0f;
            audioDirector.FadeAll(1.5f);
            preload = SceneManager.LoadSceneAsync(nextScene);
            if (preload != null) preload.allowSceneActivation = false;
        }

        static float Flash(float tau, float at, float k, float amp) => tau >= at ? amp * Mathf.Exp(-(tau - at) * k) : 0f;

        public override void Evaluate(float t)
        {
            if (tl == null) Load();
            var m = tl.marks;
            for (int i = 0; i < panels.Length; i++)
            {
                var p = panels[i]; if (p.def == null || p.r == null) continue;
                float tau = t - p.def.start;
                float inten = (tau >= -0.05f ? 1f : 0f) * (1f - Smooth(p.def.end - 0.9f, p.def.end, t));
                float local = tau;
                // finale: the whole constellation glows faintly around you, then blacks out on the hit
                float fin = Smooth(m.finale + i * 0.22f, m.finale + i * 0.22f + 1.4f, t) * (1f - Smooth(m.titleHit, m.titleHit + 0.18f, t));
                if (fin > 0.001f) { local = 30f; inten = Mathf.Max(inten, 0.26f * fin * (0.9f + 0.1f * Mathf.Sin(t * 1.7f + i))); }
                inten *= 1f - fade;

                Vector4 s0 = Vector4.zero, s1 = Vector4.zero; float flash = 0f;
                switch (p.name)
                {
                    case "drought":
                        s0 = new Vector4(0.765f, 0.40f, 0.30f, tau > 0.2f ? 0.22f * (0.75f + 0.25f * Mathf.Sin(t * 1.1f)) : 0f);
                        break;
                    case "dadhichi":
                        s0 = new Vector4(0.545f, 0.17f, Mathf.Lerp(0.03f, 0.10f, Mathf.Clamp01(tau / 1.2f)), tau > 0f ? 0.25f + 1.1f * Mathf.Exp(-tau * 1.4f) : 0f);
                        float u = Mathf.Clamp01((tau - 1f) / 5f);
                        s1 = new Vector4(Mathf.Lerp(0.55f, 0.62f, u), Mathf.Lerp(0.33f, 0.72f, u), 0.24f, tau > 1f ? 0.3f : 0f);
                        break;
                    case "giving":
                        s0 = new Vector4(0.30f, 0.40f, 0.28f, tau > 0.7f ? 0.28f * Smooth(0.7f, 1.8f, tau) : 0f);
                        s1 = new Vector4(0.68f, 0.42f, 0.28f, tau > 2.3f ? 0.34f * Smooth(2.3f, 3.4f, tau) : 0f);
                        break;
                    case "forge":
                        flash = Flash(tau, 0f, 6f, 2.2f) + Flash(tau, 1.37f, 6f, 2.0f) + Flash(tau, 2.74f, 6f, 2.3f);
                        float glow = Flash(tau, 0f, 2f, 0.8f) + Flash(tau, 1.37f, 2f, 0.8f) + Flash(tau, 2.74f, 2f, 0.9f) + (tau > 4.09f ? 0.45f + 0.12f * Mathf.PerlinNoise(t * 6f, 1f) : 0f);
                        s0 = new Vector4(0.62f, 0.80f, 0.30f, glow);
                        if (p.particles && lastT >= 0f)
                            foreach (var st in new[] { 0f, 1.37f, 2.74f })
                                if (lastT - p.def.start < st && tau >= st) p.particles.Emit(70);
                        break;
                    case "vritra":
                        float k = Mathf.Clamp01(tau / 3.8f);
                        Vector2 a = Vector2.Lerp(new Vector2(0.02f, 0.34f), new Vector2(0.48f, 0.12f), Mathf.Clamp01(k * 2f));
                        Vector2 b = Vector2.Lerp(new Vector2(0.48f, 0.22f), new Vector2(0.75f, 0.8f), Mathf.Clamp01(k * 2f - 1f));
                        Vector2 sp = k < 0.5f ? a : b;
                        s0 = new Vector4(sp.x, sp.y, 0.2f, tau > 0f && tau < 4.4f ? 0.55f : 0f);
                        flash = Flash(tau, 4.09f, 5f, 3.0f) + Flash(tau, 4.28f, 9f, 1.2f);
                        s1 = new Vector4(0.405f, 0.48f, 0.22f, tau > 4.09f ? 0.35f + 0.6f * Mathf.Exp(-(tau - 4.09f) * 1.5f) : 0f);
                        if (p.particles && lastT - p.def.start < 4.09f && tau >= 4.09f) p.particles.Emit(120);
                        break;
                    case "river":
                        float w = Mathf.Clamp01((tau - 1.3f) / 5f);
                        Vector2 rp = w < 0.5f ? Vector2.Lerp(new Vector2(0.52f, 0.47f), new Vector2(0.2f, 0.62f), w * 2f)
                                              : Vector2.Lerp(new Vector2(0.2f, 0.62f), new Vector2(0.8f, 0.95f), w * 2f - 1f);
                        s0 = new Vector4(rp.x, rp.y, 0.22f, tau > 1.3f ? 0.3f : 0f);
                        break;
                }
                p.r.enabled = inten > 0.001f;
                if (p.r.enabled)
                {
                    p.r.GetPropertyBlock(MPB);
                    MPB.SetFloat("_LocalTime", Mathf.Clamp(local, -10f, 40f));
                    MPB.SetFloat("_AnimTime", t);
                    MPB.SetFloat("_Intensity", inten);
                    MPB.SetFloat("_Flash", flash * (fin > 0.001f ? 0f : 1f));
                    MPB.SetVector("_Spot0", fin > 0.001f ? Vector4.zero : s0);
                    MPB.SetVector("_Spot1", fin > 0.001f ? Vector4.zero : s1);
                    p.r.SetPropertyBlock(MPB);
                }
                ApplyText(p.label, t);
                ApplyText(p.underline, t);
                ApplyText(p.lore, t);
                if (p.particles && p.name != "forge" && p.name != "vritra")
                    SetEmission(p.particles, (tau > 0f && t < p.def.end) ? 10f : 0f);
            }

            UpdateGuide(t);
            ApplyText(epigraph, t);
            float hit = t >= m.titleHit ? Mathf.Exp(-(t - m.titleHit) * 2.2f) * 2.2f : 0f;
            float melt = Smooth(m.titleHit + 0.7f, m.titleHit + 3.2f, t);
            ApplyText(title, t, 1f, hit, melt);
            ApplyText(subtitle, t);
            ApplyText(tagline, t);
            ApplyText(prompt, t, 0.65f + 0.35f * Mathf.Sin(t * 2.2f));
            if (titleEmbers && lastT < m.titleHit + 0.7f && t >= m.titleHit + 0.7f) titleEmbers.Emit(160);
            lastT = t;
        }

        public override Vector2 PreviewLook(float t)
        {
            if (tl == null) Load();
            var m = tl.marks;
            Vector2 look = new Vector2(0f, 2f);
            for (int i = 0; i < panels.Length; i++)
            {
                var d = panels[i].def; if (d == null) continue;
                float w = Smooth(d.start - 1.0f, d.start + 0.3f, t);
                look = Vector2.Lerp(look, new Vector2(d.az, d.el - (d.el > 20f ? 6f : (d.el < -20f ? -4f : 4f))), w);
            }
            look = Vector2.Lerp(look, new Vector2(0f, 2f), Smooth(m.finale + 0.2f, m.titleIn, t));
            return look;
        }
    }
}
