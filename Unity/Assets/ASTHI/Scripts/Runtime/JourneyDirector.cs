using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// THE AWAKENING → THE PATH → THE SHRINE → THE OVERLOOK.
    /// A kneeling pilgrim in a fog meadow. Strike stone on stone (rub the controllers) until the ember lantern catches,
    /// raise it with the left trigger, find the moon, walk the path to the shrine of the old ones, and look down on the maze.
    public class JourneyDirector : AsthiChapter
    {
        const int Intro = 0, Rub = 1, Trigger = 2, Rise = 3, MoonState = 4, Walk = 5, Shrine = 6, Overlook = 7, Exit = 8;
        public int state;
        public ParticleSystem handSparks, lanternSparks;
        public Renderer hintRub, hintTrigger, hintMove, card;
        public Transform shrineMarker;
        public Renderer shrineMarkerGlow;
        public Renderer mazeBeam;
        public Transform mazeLookAt;
        public float shrineZ = AsthiTerrain.ShrineZ, ridgeZ = AsthiTerrain.RidgeZ;

        readonly AsthiFlintRub rub = new AsthiFlintRub();
        bool saidJ3, caught, saidJ9, overlookOn;
        float hintRubA, hintTrigA, hintMoveA, cardA, holdT, lowT, moonLookT, owlT = 12f, gustT = 9f, beamA;
        Vector3 cardPos, hintPos;
        readonly List<AsthiSfx.LoopHandle> amb = new List<AsthiSfx.LoopHandle>();
        AsthiSfx.LoopHandle shrineWind;
        static MaterialPropertyBlock mpb;
        Renderer skyR;

        public override void Begin()
        {
            state = Intro; stateT = 0f; T = 0f;
            fade = 1f; fadeTarget = 0f; fadeSpeed = 0.45f;
            rub.Reset();
            rub.OnStrike = OnStrike;
            if (narrator) narrator.Load();
            pilgrim.stand = 0f; pilgrim.canMove = false; pilgrim.lanternInput = false;
            pilgrim.SnapRig();
            lantern.ignition = 0f; lantern.raise = 0f;
            lantern.StartAudio();
            moon.running = false; moon.elapsed = 0f;
            Vector3 c = pilgrim.transform.position;
            foreach (var a in new[] { 40f, 140f, 220f, 320f })
                amb.Add(AsthiSfx.Loop("loop_amb_meadow", c + Sph.Dir(a, 5f) * 9f, 0.55f, true, 4f, a * 0.05f));
            shrineWind = AsthiSfx.Loop("loop_shrine_wind", shrineMarker ? shrineMarker.position : new Vector3(0, 4.5f, shrineZ), 0.6f, true, 3f);
            cardPos = Ahead(0f, 6f, 4.5f);
            var fc = FindObjectOfType<FollowCamera>(); if (fc) skyR = fc.GetComponent<Renderer>();
            if (world) { world.fogDensity = 0.075f; world.beamIntensity = 0f; }
        }

        void OnStrike(float strength, Vector3 _)
        {
            Vector3 hands = HandMid();
            float e = rub.Energy;
            string[] f = { "sfx_flint_1", "sfx_flint_2", "sfx_flint_3", "sfx_flint_4" };
            AsthiSfx.Play(f[rub.Strikes % 4], hands, 0.75f + 0.25f * strength, Random.Range(0.9f, 1.12f), true, 0.6f);
            AsthiSfx.Play("sfx_ember_whoosh", lantern.transform.position, 0.25f * e, Random.Range(0.9f, 1.2f));
            if (handSparks) handSparks.Emit(new ParticleSystem.EmitParams { position = hands, applyShapeToPosition = true }, 6 + (int)(10 * strength));
            if (lanternSparks) lanternSparks.Emit(new ParticleSystem.EmitParams { position = lantern.transform.position, applyShapeToPosition = true }, 4 + (int)(18 * e));
            lantern.flash = Mathf.Max(lantern.flash, 0.25f + 0.55f * strength * (0.4f + e));
            AsthiHaptic.Pulse(0.3f + 0.7f * Mathf.Max(strength, e), 0.045f);
        }

        Vector3 HandMid()
        {
            if (rig && rig.leftHand && rig.rightHand && !preview) return (rig.leftHand.position + rig.rightHand.position) * 0.5f;
            if (head) return head.transform.position + head.transform.forward * 0.38f - head.transform.up * 0.28f;
            return Vector3.zero;
        }

        void PreviewInput()
        {
            AsthiInput.PreviewOverride = true;
            float k = stateT;
            AsthiInput.PreviewHandsValid = state == Rub && k > 1.0f;
            float ph = T * 14f;
            AsthiInput.PreviewHandL = new Vector3(-0.025f, Mathf.Sin(ph) * 0.075f, 0.35f);
            AsthiInput.PreviewHandR = new Vector3(0.025f, -Mathf.Sin(ph) * 0.075f, 0.35f);
            AsthiInput.PreviewLeftTrigger = (state == Trigger && k > 2.2f) || state >= Rise ? 1f : 0f;
            if (state == Walk && k > 18f && k < 25f) AsthiInput.PreviewLeftTrigger = 0f;   // shows the dark creeping in
            pilgrim.autopilot = state >= Walk;
            if (pilgrim.autopath == null || pilgrim.autopath.Count == 0)
            {
                pilgrim.autopath = new List<Vector3>();
                foreach (var p in AsthiTerrain.Dense()) if (p.y > pilgrim.transform.position.z + 0.5f) pilgrim.autopath.Add(new Vector3(p.x, 0f, p.y));
            }
        }

        protected override void Step(float dt)
        {
            if (preview) PreviewInput();
            bool valid = AsthiInput.Hands(out var l, out var r);
            if (state == Rub) rub.Tick(dt, valid, l, r);

            switch (state)
            {
                case Intro:
                    if (stateT > 1.5f && stateT - dt <= 1.5f) { narrator.Say("vo_j1"); narrator.Say("vo_j2"); Music("mus_awaken", 0.55f); }
                    if (stateT > 1.5f + narrator.Duration("vo_j1") + 1.5f) SetState(ref state, Rub);
                    break;
                case Rub:
                    hintRubA = Mathf.MoveTowards(hintRubA, stateT > 1f ? 1f : 0f, dt);
                    lantern.ignition = rub.Energy * 0.82f;
                    AsthiHaptic.Rumble(rub.RubSpeed * 0.12f, rub.RubSpeed * 0.12f);
                    if (!saidJ3 && rub.Energy > 0.32f) { saidJ3 = true; narrator.Say("vo_j3"); }
                    if (!caught && rub.Energy > 0.62f) { caught = true; AsthiSfx.Play("sfx_spark_catch", lantern.transform.position, 0.8f); }
                    if (rub.Energy >= 0.999f) Ignite();
                    break;
                case Trigger:
                    hintRubA = Mathf.MoveTowards(hintRubA, 0f, dt * 2f);
                    hintTrigA = Mathf.MoveTowards(hintTrigA, stateT > narrator.Duration("vo_j4") ? 1f : 0f, dt);
                    lantern.ignition = Mathf.MoveTowards(lantern.ignition, 1f, dt * 0.8f);
                    holdT = AsthiInput.LeftTrigger > 0.4f ? holdT + dt : 0f;
                    if (holdT > 0.5f)
                    {
                        SetState(ref state, Rise);
                        pilgrim.lanternInput = true;
                        AsthiSfx.Play("sfx_cloak_rise", pilgrim.transform.position + Vector3.up, 0.9f);
                        AsthiHaptic.Pulse(0.25f, 0.2f, true, false);
                    }
                    break;
                case Rise:
                    hintTrigA = Mathf.MoveTowards(hintTrigA, 0f, dt * 2f);
                    pilgrim.stand = Mathf.SmoothStep(0f, 1f, stateT / 2.6f);
                    if (stateT > 2.8f) { SetState(ref state, MoonState); narrator.Say("vo_j6"); moon.pulse = 1f; }
                    break;
                case MoonState:
                    moonLookT = moon.IsLookedAt(16f) ? moonLookT + dt : moonLookT;
                    if ((moonLookT > 0.6f || stateT > 9f) && !narrator.Speaking && stateT > narrator.Duration("vo_j6"))
                    {
                        narrator.Say("vo_j7"); moon.pulse = 1.2f;
                        AsthiSfx.Play("sfx_moon_toll", head.transform.position + moon.Direction * 40f, 0.55f, 1f, true, 30f);
                        AsthiHaptic.Pulse(0.45f, 0.35f);
                        SetState(ref state, Walk);
                        walkIntro = true;
                    }
                    break;
                case Walk:
                    if (walkIntro && stateT > narrator.Duration("vo_j7") + 0.3f)
                    {
                        walkIntro = false; narrator.Say("vo_j8"); pilgrim.canMove = true; Music("mus_pilgrim", 0.6f);
                    }
                    hintMoveA = Mathf.MoveTowards(hintMoveA, (!walkIntro && pilgrim.Moved < 6f) ? 1f : 0f, dt);
                    lowT = pilgrim.LanternRaise < 0.2f ? lowT + dt : 0f;
                    if (!saidJ9 && lowT > 5f) { saidJ9 = true; narrator.Say("vo_j9"); }
                    if (Vector3.Distance(Flat(pilgrim.transform.position), new Vector3(0, 0, shrineZ)) < 7.5f)
                    {
                        SetState(ref state, Shrine);
                        AsthiSfx.Play("sfx_bell_checkpoint", shrineMarker ? shrineMarker.position : pilgrim.transform.position, 1f, 1f, true, 4f);
                        AsthiHaptic.Pulse(0.55f, 0.5f);
                        narrator.Say("vo_j10");
                        PlayerPrefs.SetInt("asthi_checkpoint", 1);
                    }
                    break;
                case Shrine:
                    if (pilgrim.transform.position.z > shrineZ + 2.5f)
                    {
                        SetState(ref state, Overlook);
                        narrator.Say("vo_j11");
                        AsthiSfx.Play("sfx_maze_reveal", head.transform.position + Vector3.forward * 20f, 1f, 1f, true, 15f);
                        AsthiHaptic.Pulse(0.7f, 0.9f);
                        overlookOn = true;
                        pilgrim.camOffset = new Vector3(0f, 3.4f, -1.4f);
                    }
                    break;
                case Overlook:
                    if ((stateT > narrator.Duration("vo_j11") + 3.5f) || pilgrim.transform.position.z > ridgeZ + 0.3f && stateT > 4f)
                    {
                        SetState(ref state, Exit);
                        MusicOff();
                        LoadScene("Maze", 2.5f);
                    }
                    break;
            }

            // keep the pilgrim on the land
            var pp = pilgrim.transform.position;
            pp.z = Mathf.Min(pp.z, ridgeZ + 0.8f); pp.x = Mathf.Clamp(pp.x, -30f, 30f); pp.z = Mathf.Max(pp.z, -18f);
            if (Mathf.Abs(pp.z - shrineZ) < 1.2f) pp.x = Mathf.Clamp(pp.x, -0.9f, 0.9f);    // through the gap between the pillars
            pilgrim.transform.position = pp;

            pilgrim.Tick(dt);
            lantern.raise = state >= Rise ? pilgrim.LanternRaise : 0f;
            lantern.Tick(dt);
            moon.Tick(dt);
            narrator.Tick(dt);
            Ambience(dt);

            // cards / hints
            cardA = Mathf.Clamp01(Mathf.Min(T - 2f, 7.5f - T));
            if (head)
            {
                Place(card, cardPos, head.transform.position);
                AsthiTextFx.Apply(card, cardA * 0.9f, Mathf.Clamp01((T - 2f) / 1.8f), 0.4f);
                hintPos = Vector3.Lerp(hintPos == Vector3.zero ? Ahead(0, -14f, 2.6f) : hintPos, Ahead(0f, -14f, 2.6f), 1f - Mathf.Exp(-dt * 2f));
                Place(hintRub, hintPos, head.transform.position); Place(hintTrigger, hintPos, head.transform.position); Place(hintMove, hintPos, head.transform.position);
            }
            float pulse = 0.75f + 0.25f * Mathf.Sin(T * 2.4f);
            AsthiTextFx.Apply(hintRub, hintRubA * 0.8f * pulse);
            AsthiTextFx.Apply(hintTrigger, hintTrigA * 0.8f * pulse);
            AsthiTextFx.Apply(hintMove, hintMoveA * 0.8f * pulse);

            // shrine marker + overlook beam
            float near = state >= Shrine ? 1f : Mathf.Clamp01(1f - (Vector3.Distance(Flat(pilgrim.transform.position), new Vector3(0, 0, shrineZ)) - 6f) / 20f);
            if (world && shrineMarker && state <= Shrine)
            {
                world.light2Pos = shrineMarker.position + Vector3.up * 1.2f;
                world.light2Color = new Color(1f, 0.68f, 0.3f);
                world.light2Intensity = (0.25f + 1.2f * near) * (0.9f + 0.1f * Mathf.Sin(T * 3f));
                world.light2Radius = 5f;
            }
            if (shrineMarkerGlow)
            {
                mpb ??= new MaterialPropertyBlock();
                shrineMarkerGlow.GetPropertyBlock(mpb); mpb.SetFloat("_Intensity", 0.6f + 1.6f * near + (state == Shrine ? 1.2f * Mathf.Exp(-stateT) : 0f)); shrineMarkerGlow.SetPropertyBlock(mpb);
            }
            if (skyR)
            {
                float red = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(38f, 66f, pilgrim.transform.position.z)) * 0.85f;
                skyR.GetPropertyBlock(mpb ??= new MaterialPropertyBlock()); mpb.SetVector("_RedDir", new Vector4(0.45f, 0.18f, 1f, red)); skyR.SetPropertyBlock(mpb);
            }
            beamA = Mathf.MoveTowards(beamA, overlookOn ? 1f : 0f, dt * 0.35f);
            if (world)
            {
                world.fogDensity = Mathf.Lerp(0.075f, 0.022f, beamA);
                world.beamIntensity = beamA * 1.4f;
                if (mazeLookAt) world.beamPos = mazeBeam ? mazeBeam.transform.position : mazeLookAt.position;
            }
            if (mazeBeam)
            {
                mazeBeam.enabled = beamA > 0.01f;
                mazeBeam.GetPropertyBlock(mpb ??= new MaterialPropertyBlock()); mpb.SetFloat("_Intensity", beamA * 1.6f); mazeBeam.SetPropertyBlock(mpb);
            }
            if (state != Rub) AsthiHaptic.Rumble(lantern.Light01 * 0.03f * (state >= Rise ? 1f : 0f), lantern.Light01 * 0.03f * (state >= Rise ? 1f : 0f));
        }

        bool walkIntro;

        void Ignite()
        {
            SetState(ref state, Trigger);
            AsthiSfx.Play("sfx_lantern_ignite", lantern.transform.position, 1f, 1f, true, 2f);
            lantern.flash = 1.6f;
            if (lanternSparks) lanternSparks.Emit(new ParticleSystem.EmitParams { position = lantern.transform.position, applyShapeToPosition = true }, 70);
            AsthiHaptic.Pulse(1f, 0.4f);
            narrator.Say("vo_j4"); narrator.Say("vo_j5");
        }

        void Ambience(float dt)
        {
            owlT -= dt; gustT -= dt;
            Vector3 c = head ? head.transform.position : Vector3.zero;
            if (owlT <= 0f) { owlT = Random.Range(22f, 38f); AsthiSfx.Play("sfx_owl_far", c + Sph.Dir(Random.Range(0f, 360f), 8f) * 30f, 0.6f, 1f, true, 10f); }
            if (gustT <= 0f)
            {
                gustT = Random.Range(13f, 22f);
                float a = Random.Range(0f, 360f);
                AsthiSfx.Play("sfx_gust_grass", c + Sph.Dir(a, 0f) * 12f, 0.7f, Random.Range(0.9f, 1.1f), true, 6f);
                gustBoost = 1f;
            }
            gustBoost = Mathf.MoveTowards(gustBoost, 0f, dt * 0.18f);
            if (world) world.windStrength = 0.8f + 1.2f * Mathf.Sin(gustBoost * Mathf.PI);
            for (int i = 0; i < amb.Count; i++)
                amb[i].SetPosition(c + Sph.Dir(40f + i * 90f, 5f) * 9f);
        }
        float gustBoost;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        public override Vector3 PreviewLookTarget()
        {
            Vector3 p = pilgrim.transform.position + Vector3.up * 0.9f;
            if (state == MoonState || (state == Walk && walkIntro)) return head.transform.position + moon.Direction * 50f;
            if (state >= Overlook && mazeLookAt) return Vector3.Lerp(p + pilgrim.transform.forward * 6f, mazeLookAt.position, Mathf.Clamp01(stateT / 4f));
            return p + pilgrim.transform.forward * 1.5f;
        }
    }
}
