using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asthi
{
    /// THE OPENING — black, a hoarse voice and an organ that grows out of nothing; on the orchestra's eruption the night meadow
    /// of the reference photograph appears around you. Then silence and only the land: wind, spruces, an old fence.
    /// Strike the stones (rub the controllers) until the lantern wakes, hold it, find the moon. No music, no sparks.
    public class OpeningDirector : MonoBehaviour
    {
        [Serializable] public class Sub { public string id; public Renderer r; }
        [Serializable] class Line { public string id; public string text; public float dur; }
        [Serializable] class Mix { public float[] starts; public float[] core; public float length; }
        [Serializable] class Mixes { public Mix david, cinematic, flint; }
        [Serializable] class AudioMeta { public Mixes mixes; public Line[] lines; }

        public AsthiRig rig;
        public Camera head;
        public Transform domeRoot;
        public Renderer dome;
        public Transform lanternPoint;          // where the figure's light lives (world)
        public Transform fencePoint;
        public AsthiMoonClock moon;
        public Sub[] subtitles;
        public Renderer hintRub, hintTrigger;
        public Transform subtitlePlate;
        public string voice = "david";
        public string nextScene = "StartMenu";
        public bool preview;
        public float previewTime;

        const float Offset = 0.5f, Climax = 38.0f, Drop = 47.3f;
        enum S { Prologue, Strike, Hold, Moon, Rise, End }
        S state = S.Prologue;
        float T, stateT, light, lightTarget, flash, fade = 1f, wind = 1f, gust, holdAcc, lookAcc, heartT, gustT = 14f, fenceT = 20f, owlT = 30f, cloakT = 30f;
        float hintRubA, hintTrigA, subYaw, subEl = -27f; bool subInit;
        // subtitle elevation as a function of gaze elevation: below the kneeling figure (el -12..-19) while looking at it or level,
        // 16 deg under the gaze when looking down or up at the moon
        static readonly float[] SubGaze = { -60f, -11f, 8f, 18f, 90f }, SubElev = { -76f, -27f, -27f, 2f, 74f };
        static float SubElFor(float g)
        {
            if (g <= SubGaze[0]) return SubElev[0];
            for (int i = 1; i < SubGaze.Length; i++)
                if (g <= SubGaze[i]) return Mathf.Lerp(SubElev[i - 1], SubElev[i], (g - SubGaze[i - 1]) / (SubGaze[i] - SubGaze[i - 1]));
            return SubElev[SubElev.Length - 1];
        }
        readonly AsthiFlintRub rub = new AsthiFlintRub();
        readonly Queue<(string id, float at)> lines = new Queue<(string, float)>();
        string curSub; float curSubEnd, subA;
        bool saidG3, saidG4, ember, ignited, saidG7, saidG8, saidG9;
        float saidAt, voiceFree;   // in-world voice lines never overlap: each waits for the previous one + a breath
        AsthiSfx.LoopHandle flameLoop, fogAir; readonly List<AsthiSfx.LoopHandle> amb = new List<AsthiSfx.LoopHandle>();
        AudioMeta meta;
        double dspStart = -1;
        Mix mix;
        static MaterialPropertyBlock mpb;

        void Start()
        {
            if (rig && rig.head) head = rig.head;
            if (preview) return;
            AsthiSfx.PreviewMode = false;
            if (rig) rig.AlignRoot(domeRoot);
            Begin();
        }

        public void Begin()
        {
            meta = JsonUtility.FromJson<AudioMeta>(Resources.Load<TextAsset>("Data/opening_audio").text);
            mix = voice == "flint" ? meta.mixes.flint : voice == "cinematic" ? meta.mixes.cinematic : meta.mixes.david;
            rub.Reset();
            rub.OnStrike = OnStrike;
            foreach (var s in subtitles) if (s.r) s.r.enabled = false;
            // the cinematic opening is one pre-mixed piece (score + voice): sample-tight, mixed like a film
            if (AsthiSfx.PreviewMode) AsthiSfx.Log.Add($"one|{Offset:F3}|opening_score_{voice}|0.950|0.0|1.00|1.000");
            else
            {
                var src = new GameObject("opening_score").AddComponent<AudioSource>();
                src.clip = AsthiAudioDirector.Clip("opening_score_" + voice);
                src.spatialBlend = 0f; src.spatialize = false; src.volume = 0.95f; src.playOnAwake = false;
                dspStart = AudioSettings.dspTime;
                src.PlayScheduled(dspStart + Offset);
            }
            for (int i = 0; i < mix.starts.Length; i++) lines.Enqueue(("om" + (i + 1), Offset + mix.starts[i]));
            if (moon) { moon.running = false; moon.elapsed = 0f; }
        }

        void OnStrike(float strength, Vector3 _)
        {
            float e = rub.Energy;
            string[] s = { "os_stone_a", "os_stone_b", "os_stone_c", "os_stone_d" };
            AsthiSfx.Play(s[rub.Strikes % 4], HandMid(), 0.8f + 0.2f * strength, UnityEngine.Random.Range(0.92f, 1.1f), true, 0.5f);
            flash = Mathf.Max(flash, 0.10f + 0.30f * e * (0.6f + 0.4f * strength));
            AsthiHaptic.Pulse(0.25f + 0.6f * Mathf.Max(strength, e), 0.04f);
        }

        Vector3 HandMid()
        {
            if (!preview && rig && rig.leftHand && rig.rightHand) return (rig.leftHand.position + rig.rightHand.position) * 0.5f;
            return head ? head.transform.position + head.transform.forward * 0.35f - Vector3.up * 0.3f : Vector3.zero;
        }

        void Say(string id) { lines.Enqueue((id, T + 0.05f)); saidAt = T; }

        void Update() { if (!preview) Tick(Mathf.Min(Time.deltaTime, 0.05f)); }

        public void Tick(float dt)
        {
            if (!preview && dspStart > 0 && state == S.Prologue) { float tt = (float)(AudioSettings.dspTime - dspStart); dt = Mathf.Max(0f, tt - T); }
            T += dt; stateT += dt;
            AsthiSfx.Clock = T;
            if (preview) PreviewInput();

            // ---- narration queue (monologue lines live inside the score mix; in-world lines are separate clips)
            while (lines.Count > 0 && lines.Peek().at <= T)
            {
                bool mono = lines.Peek().id.StartsWith("om");
                if (!mono && T < voiceFree) break;
                var (id, at) = lines.Dequeue();
                if (!mono) { AsthiSfx.Play2D("ov_" + id.Substring(1), 1f); saidAt = T; voiceFree = T + LineDur(id.Substring(1)) + 0.45f; }
                curSub = id;
                float dur = mono ? mix.core[int.Parse(id.Substring(2)) - 1] : LineDur(id.Substring(1));
                curSubEnd = T + dur + 0.6f;
            }

            switch (state)
            {
                case S.Prologue:
                    if (T > Offset + Climax) fade = Mathf.MoveTowards(fade, 0f, dt / 4.5f);
                    if (T > Offset + Climax - 2f && amb.Count == 0) StartAmbience();
                    if (T > Offset + 53f) { Next(S.Strike); Say("og1"); }
                    break;
                case S.Strike:
                    if (stateT > 4.0f && stateT - dt <= 4.0f) Say("og2");
                    hintRubA = Mathf.MoveTowards(hintRubA, stateT > 6f ? 1f : 0f, dt * 0.8f);
                    bool ok = AsthiInput.Hands(out var l, out var r);
                    if (stateT > 4f) rub.Tick(dt, ok, l, r);
                    float e = rub.Energy;
                    lightTarget = 0.02f + 0.55f * Mathf.Pow(e, 1.6f);
                    AsthiHaptic.Rumble(rub.RubSpeed * 0.10f, rub.RubSpeed * 0.10f);
                    if (!saidG3 && e > 0.30f) { saidG3 = true; Say("og3"); }
                    if (!ember && e > 0.55f) { ember = true; AsthiSfx.Play("os_ember_breath", lanternPoint.position, 0.8f, 1f, true, 2f); }
                    if (!saidG4 && e > 0.66f) { saidG4 = true; Say("og4"); }
                    if (e >= 0.999f) Ignite();
                    break;
                case S.Hold:
                    hintRubA = Mathf.MoveTowards(hintRubA, 0f, dt * 2f);
                    hintTrigA = Mathf.MoveTowards(hintTrigA, stateT > 4f && holdAcc < 1.5f ? 1f : 0f, dt);
                    bool held = AsthiInput.LeftTrigger > 0.4f;
                    lightTarget = stateT < 2.5f ? 1f : (held ? 1.22f : 0.82f);
                    if (held && stateT > 3f) holdAcc += dt;
                    Heartbeat(held, dt);
                    if (holdAcc > 1.5f && !saidG7) { saidG7 = true; Say("og7"); if (moon) moon.pulse = 1f; Next(S.Moon); }
                    break;
                case S.Moon:
                    hintTrigA = Mathf.MoveTowards(hintTrigA, 0f, dt);
                    held = AsthiInput.LeftTrigger > 0.4f;
                    lightTarget = held ? 1.22f : 0.82f;
                    Heartbeat(held, dt);
                    if (moon && moon.IsLookedAt(16f)) lookAcc += dt;
                    if (!saidG8 && (lookAcc > 0.8f || stateT > 12f) && stateT > 3.2f)
                    {
                        saidG8 = true; Say("og8");
                        if (moon) moon.pulse = 1.3f;
                        Vector3 mp = head.transform.position + (moon ? moon.Direction : Vector3.up) * 40f;
                        AsthiSfx.Play("sfx_moon_toll", mp, 0.7f, 1f, true, 30f);
                        AsthiSfx.Play2D("os_deep_pulse", 0.8f);
                        AsthiHaptic.Pulse(0.55f, 0.6f);
                    }
                    if (saidG8 && T - saidAt > LineDur("g8") + 1.6f) { Next(S.Rise); Say("og9"); }
                    break;
                case S.Rise:
                    held = AsthiInput.LeftTrigger > 0.4f;
                    lightTarget = held ? 1.22f : 0.82f;
                    if (stateT > 2.6f) fade = Mathf.MoveTowards(fade, 1f, dt / 4f);
                    if (stateT > 7.5f) { Next(S.End); foreach (var a in amb) a.SetVolume(0f); flameLoop?.SetVolume(0f); if (!preview) SceneManager.LoadScene(nextScene); }
                    break;
            }

            // ---- the light: never sparks, only the photograph's own light breathing in
            flash = Mathf.MoveTowards(flash, 0f, dt * 3.2f);
            float flick = ignited ? 1f + 0.035f * (Mathf.PerlinNoise(T * 5.1f, 0.7f) - 0.5f) * 2f + 0.015f * Mathf.Sin(T * 17f) : 1f;
            light = Mathf.MoveTowards(light, lightTarget, dt * (ignited ? 0.55f : 1.2f));
            if (flameLoop != null) flameLoop.SetVolume(Mathf.Clamp01(light) * 0.75f);

            // ---- wind gusts: sound and grass move together
            gustT -= dt;
            if (gustT <= 0f && fade < 0.5f)
            {
                gustT = UnityEngine.Random.Range(13f, 22f);
                string g = UnityEngine.Random.value < 0.5f ? "os_grass_gust_a" : "os_grass_gust_b";
                float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                AsthiSfx.Play(g, World(side * 70f, -8f, 9f), 0.85f, UnityEngine.Random.Range(0.92f, 1.06f), true, 5f);
                gust = 1f;
            }
            gust = Mathf.MoveTowards(gust, 0f, dt * 0.16f);
            float gustShape = Mathf.Sin(Mathf.Clamp01(gust) * Mathf.PI);
            AsthiHaptic.Rumble(state == S.Strike ? rub.RubSpeed * 0.10f : gustShape * 0.04f, state == S.Strike ? rub.RubSpeed * 0.10f : gustShape * 0.04f);
            Occasional(dt);

            // ---- dome
            mpb ??= new MaterialPropertyBlock();
            if (dome)
            {
                dome.GetPropertyBlock(mpb);
                mpb.SetFloat("_Light", light * flick);
                mpb.SetFloat("_Flash", flash);
                mpb.SetFloat("_Fade", fade);
                mpb.SetFloat("_AnimTime", T);
                mpb.SetFloat("_Wind", wind);
                mpb.SetFloat("_Gust", gustShape * 0.7f);
                mpb.SetFloat("_FogDrift", 1f);
                dome.SetPropertyBlock(mpb);
            }
            if (moon)
            {
                moon.Tick(dt);
                bool vis = fade < 0.95f;
                if (moon.disc) moon.disc.enabled = vis;
                if (moon.glow) moon.glow.enabled = vis;
            }

            // ---- subtitles + hints on a lazy plate under the gaze
            if (head && subtitlePlate)
            {
                AsthiInput.HeadYaw(head, out float yaw);
                float gazeEl = Mathf.Asin(Mathf.Clamp(head.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (!subInit) { subYaw = yaw; subEl = SubElFor(gazeEl); subInit = true; }
                if (Mathf.Abs(Mathf.DeltaAngle(subYaw, yaw)) > 20f) subYaw = Mathf.LerpAngle(subYaw, yaw, dt * 2.5f);
                subEl = Mathf.Lerp(subEl, SubElFor(gazeEl), 1f - Mathf.Exp(-dt * 2f));
                var rot = Quaternion.Euler(-subEl, subYaw, 0f);
                subtitlePlate.SetPositionAndRotation(head.transform.position + rot * Vector3.forward * 2.2f, rot);
            }
            subA = Mathf.MoveTowards(subA, curSub != null && T < curSubEnd ? 1f : 0f, dt * 2.5f);
            foreach (var s in subtitles)
                AsthiTextFx.Apply(s.r, s.id == "sub_" + curSub ? subA * 0.9f : 0f, 1f, 0.2f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(T * 2.2f);
            AsthiTextFx.Apply(hintRub, hintRubA * 0.6f * pulse, 1f, 0.2f);
            AsthiTextFx.Apply(hintTrigger, hintTrigA * 0.6f * pulse, 1f, 0.2f);
        }

        void Ignite()
        {
            ignited = true;
            Next(S.Hold);
            AsthiSfx.Play("os_lantern_bloom", lanternPoint.position, 1f, 1f, true, 2.5f);
            AsthiSfx.Play2D("os_deep_pulse", 0.6f);
            flameLoop = AsthiSfx.Loop("os_flame_steady", lanternPoint.position, 0f, true, 2.5f);
            AsthiHaptic.Pulse(0.9f, 0.45f);
            lines.Clear();
            Say("og5");
            lines.Enqueue(("og6", T + LineDur("g5") + 1.2f));
        }

        void Heartbeat(bool held, float dt)
        {
            if (!held) return;
            heartT -= dt;
            if (heartT <= 0f) { heartT = 1.15f; AsthiHaptic.Pulse(0.12f, 0.03f, true, false); pendingDub = 0.18f; }
            if (pendingDub > 0f) { pendingDub -= dt; if (pendingDub <= 0f) AsthiHaptic.Pulse(0.07f, 0.03f, true, false); }
        }
        float pendingDub;

        void StartAmbience()
        {
            foreach (var a in new[] { 50f, -50f, 140f, -140f })
                amb.Add(AsthiSfx.Loop("os_amb_grass_close", World(a, -25f, 3f), 0f, true, 2f, a * 0.04f));
            amb.Add(AsthiSfx.Loop("os_amb_spruce_far", World(-40f, 8f, 30f), 0f, true, 12f, 3f));
            amb.Add(AsthiSfx.Loop("os_amb_spruce_far", World(30f, 8f, 35f), 0f, true, 12f, 9f));
            amb.Add(AsthiSfx.Loop("os_amb_spruce_far", World(180f, 5f, 40f), 0f, true, 12f, 14f));
            fogAir = AsthiSfx.Loop("os_amb_fog_air", Vector3.zero, 0f, false);
            amb.Add(fogAir);
            ambStart = T;
        }
        float ambStart;

        void Occasional(float dt)
        {
            if (amb.Count > 0)
            {
                float a = Mathf.Clamp01((T - ambStart) / 8f);
                float[] vols = { 0.6f, 0.6f, 0.45f, 0.45f, 0.7f, 0.6f, 0.4f, 0.5f };
                for (int i = 0; i < amb.Count; i++) amb[i].SetVolume(vols[Mathf.Min(i, vols.Length - 1)] * a * (state == S.End ? 0f : 1f));
            }
            if (fade > 0.5f) return;
            fenceT -= dt; owlT -= dt; cloakT -= dt;
            if (fenceT <= 0f) { fenceT = UnityEngine.Random.Range(18f, 34f); AsthiSfx.Play(UnityEngine.Random.value < 0.5f ? "os_fence_creak_a" : "os_fence_creak_b", fencePoint.position, 0.7f, UnityEngine.Random.Range(0.94f, 1.05f), true, 6f); }
            if (owlT <= 0f) { owlT = UnityEngine.Random.Range(34f, 60f); AsthiSfx.Play("os_owl_far_b", World(UnityEngine.Random.Range(-150f, 150f), 10f, 60f), 0.6f, 1f, true, 20f); }
            if (cloakT <= 0f && ignited) { cloakT = UnityEngine.Random.Range(24f, 40f); AsthiSfx.Play("os_cloak_shift", lanternPoint.position + Vector3.up * 0.3f, 0.6f, 1f, true, 2f); }
        }

        Vector3 World(float az, float el, float dist) => (domeRoot ? domeRoot : transform).TransformPoint(Sph.Pos(az, el, dist));

        float LineDur(string g)
        {
            if (meta == null) return 3f;
            foreach (var l in meta.lines) if (l.id == g) return l.dur;
            return 3f;
        }

        void Next(S s) { state = s; stateT = 0f; }

        void PreviewInput()
        {
            AsthiInput.PreviewOverride = true;
            float ph = T * 13f;
            AsthiInput.PreviewHandsValid = state == S.Strike && stateT > 7f;
            AsthiInput.PreviewHandL = new Vector3(-0.025f, Mathf.Sin(ph) * 0.07f, 0.35f);
            AsthiInput.PreviewHandR = new Vector3(0.025f, -Mathf.Sin(ph) * 0.07f, 0.35f);
            AsthiInput.PreviewLeftTrigger = (state == S.Hold && stateT > 5f) || state == S.Moon || state == S.Rise ? 1f : 0f;
        }

        public Vector3 PreviewLook()
        {
            if (state == S.Moon && moon) return head.transform.position + moon.Direction * 50f;
            return lanternPoint ? lanternPoint.position + Vector3.up * 1.2f : Vector3.forward * 10f;
        }

        // exposed for the faithful 2D preview renderer (Python reproduces the same shader math)
        public float Light => light;
        public float FlashAmt => flash;
        public float FadeAmt => fade;
        public float GustAmt => Mathf.Sin(Mathf.Clamp01(gust) * Mathf.PI) * 0.7f;
        public string CurrentSub => (curSub != null && T < curSubEnd) ? curSub : null;
        public int StateIndex => (int)state;
    }

}
