using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asthi
{
    /// The boss fight on the frozen lake: Vritra, the serpent who swallowed the rivers.
    /// Loop: it circles the stone dais (the player must turn to follow it), breathes volleys of frost lances, rears and lunges, dives
    /// under the ice and bursts up behind you. Parry with the Ember Blade (a swing at the moment of contact) to throw lances back and
    /// bank embers; parried lunges and ember arrows break its posture; a broken serpent slumps close with its eyes exposed: shoot one.
    /// Two eyes, two arrows. Blind, it rises one last time: time all but stops, one swing of the blade ends it. Then the water comes home.
    public class BossDirector : MonoBehaviour
    {
        public enum S { Intro, Fight, Stagger, Finale, Finisher, Ending, Lost, Done }
        public enum A { Circle, Charge, Volley, LungeWind, Lunge, Recoil, Dive, Under, Surface, Thrash, Rise, FinalLunge, Hold }

        public MeadowWorld world; public BossSerpent serpent; public BossArsenal arsenal; public BossWarrior warrior;
        public AsthiRig rig; public Camera head;
        public Transform lanceProto, subtitlePlate, titleRoot, emberLight, frostLight;
        public Material lanceTrail, emberTrail, waterMat, snowMat, sprayMat;
        public Renderer fade, hitFlash;
        public Renderer titleVritra, titleVritraSub, titleAgain, titleRivers, titleCh1;
        public Renderer[] subtitles; public string[] subtitleIds;
        public BossSpray spray; public BossMirror mirror; public BossCard card;
        public DesertHero hero;                         // third-person desert fight (null = first-person frozen lake)
        public Material sandMat; public Color sandTint = new Color(0.8f, 0.62f, 0.42f);
        public bool preview;
        public string nextScene = "StartMenu";
        public float dais = 0.35f;

        public S state = S.Intro; public A act = A.Hold;
        public int phase = 1, hits, maxHits = 4;
        public float posture;
        public float T { get; private set; }
        public float StateTime => stateT;
        public float TimeScale { get; private set; } = 1f;
        public bool ThirdPerson { get; private set; } = true;
        public Vector3 CamEye { get; private set; } = new Vector3(2f, 1.2f, -5f);
        public Vector3 CamLook { get; private set; } = new Vector3(0, 6, 40);
        public float CamFov { get; private set; } = 46f;
        public float Shake { get; private set; }
        public Vector3 PlayerHead => hero && hero.active ? hero.Chest : head ? head.transform.position : new Vector3(0, dais + 1.6f, 0);
        public Vector3 Bearing(float a) => new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
        public float LungeEta { get; private set; } = 99f;        // seconds until a lunge arrives (preview bot)
        public Vector3 LungeSnout { get; private set; }
        public int lancesFired;

        public class Lance
        {
            public Transform t; public LineRenderer trail; public Vector3 pos, vel; public bool reflected, dead; public float life; public int serial;
            public readonly List<Vector3> hist = new List<Vector3>();
        }
        public readonly List<Lance> lances = new List<Lance>();

        float stateT, actT, actDur, slowT, slowK = 1f, holdSlow = 1f, hitA, fadeA = 1f, fadeTarget, flashA, subA, subEnd = -1f;
        string curSub; Color fadeColor = Color.black;
        int planIdx, volleyLeft, volleySize; float volleyCd, bearing, finisherT = -1f, finaleWait;
        bool resolved, inWater, swungFinal, staggeredOnce, eyeShotOnce, firstVolleyLine;
        Vector3 lungeTarget, prevSnout, lungeDir, lungeSnout;
        AsthiSfx.LoopHandle bedFull, bedLo, blizzard, heartbeat;
        float bedMix = 0f, bedKeyT, coilCd = 3f, hissCd = 6f;
        float dawn, thaw, snow = 0.75f;
        Color fog0, amb0; float fogD0;
        struct Step { public A a; public float p; public Step(A a, float p) { this.a = a; this.p = p; } }
        static readonly Step[] Plan1 = {
            new Step(A.Circle, 3.5f), new Step(A.Charge, 1), new Step(A.Circle, 2.5f), new Step(A.Charge, 3), new Step(A.Circle, 2f),
            new Step(A.LungeWind, 0), new Step(A.Circle, 4f), new Step(A.Dive, 0), new Step(A.Charge, 3), new Step(A.Circle, 3f), new Step(A.LungeWind, 0) };
        static readonly Step[] Plan2 = {
            new Step(A.Circle, 3f), new Step(A.Dive, 0), new Step(A.Charge, 5), new Step(A.Circle, 2.5f), new Step(A.LungeWind, 0),
            new Step(A.Circle, 2.5f), new Step(A.Charge, 5), new Step(A.Dive, 0), new Step(A.LungeWind, 0) };

        void Start() { if (!preview) Begin(); }
        void Update() { if (!preview) Tick(Mathf.Min(Time.unscaledDeltaTime, 0.05f)); }

        public void Begin()
        {
            fog0 = world.fogColor; amb0 = world.ambient; fogD0 = world.fogDensity;
            MeadowWorld.FlatY = 0f;
            arsenal.serpent = serpent;
            arsenal.OnEye = EyeHit; arsenal.OnBody = BodyHit; arsenal.OnWater = (a, p) => { serpent.AddRipple(p); AsthiSfx.Play("bx_ice_shatter", p, 0.25f, 1.5f); };
            arsenal.enabledInput = false;
            foreach (var r in subtitles) if (r) r.enabled = false;
            foreach (var r in new[] { titleVritra, titleVritraSub, titleAgain, titleRivers, titleCh1 }) if (r) r.enabled = false;
            // the reference composition: its back lies along the water across the whole frame; the neck will rise beside the moon
            serpent.Init(new Vector3(13f, -30f, 52f), Vector3.up);
            var seed = new List<Vector3>();
            for (float yy = -30f - serpent.neckDrop; yy > -42f; yy -= 0.5f) seed.Add(new Vector3(13f, yy, 52f));
            for (float x = 13f; x > -240f; x -= 0.5f) seed.Add(new Vector3(x, 0.3f + Mathf.Sin(x * 0.05f) * 0.4f, 50f + (13f - x) * 0.06f));
            serpent.SeedTrail(seed);
            serpent.Hold(new Vector3(0, 30f, -60f));
            serpent.eyeLOut = serpent.eyeROut = false;
            warrior.gameObject.SetActive(true); warrior.transform.SetPositionAndRotation(new Vector3(0, dais, 0), Quaternion.identity);
            warrior.bowInHand = false; warrior.swordInHand = true; warrior.Snap(); warrior.Play("Stand", 0f);
            blizzard = AsthiSfx.Loop(hero ? "dx_wind_storm" : "bx_blizzard", Vector3.zero, 0.5f, false);
            fadeA = 1f; fadeTarget = 0f; fadeColor = Color.black;
            Enter(S.Intro);
        }

        void L(string m) { if (preview) Debug.Log($"[ASTHI] boss T={T:F1} {m} (posture {posture:F0}, hits {hits}, embers {(arsenal ? arsenal.embers : 0)})"); }
        void Enter(S s) { state = s; stateT = 0f; }
        void Act(A a, float dur = 0f) { act = a; actT = 0f; actDur = dur; }

        public void Slow(float k, float dur) { if (k <= slowK || slowT <= 0f) { slowK = k; slowT = dur; } }

        // ------------------------------------------------------------------ the clock
        public void Tick(float realDt)
        {
            if (slowT > 0f) { slowT -= realDt; if (slowT <= 0f) slowK = 1f; }
            float focus = arsenal ? arsenal.Focus : 0f;
            float target = Mathf.Min(Mathf.Min(slowK, holdSlow), Mathf.Lerp(1f, 0.4f, focus));
            TimeScale = Mathf.MoveTowards(TimeScale, target, realDt * (target < TimeScale ? 12f : 3f));
            float dt = realDt * TimeScale;
            T += realDt; stateT += realDt; actT += dt;
            AsthiSfx.Clock = T;
            switch (state)
            {
                case S.Intro: Intro(realDt, dt); break;
                case S.Fight: case S.Stagger: case S.Finale: Fight(realDt, dt); break;
                case S.Finisher: Finisher(realDt, dt); break;
                case S.Ending: Ending(realDt, dt); break;
                case S.Lost: Lost(realDt, dt); break;
                case S.Done: break;
            }
            serpent.Tick(dt, PlayerHead);
            if (card) card.Tick(dt, head ? head.transform : null);
            if (hero) { if (arsenal && arsenal.gameObject.activeSelf) arsenal.gameObject.SetActive(false); hero.Tick(dt, realDt); }
            else if (arsenal) { if (arsenal.gameObject.activeSelf == ThirdPerson) arsenal.gameObject.SetActive(!ThirdPerson); if (!ThirdPerson) arsenal.Tick(dt, realDt); }
            warrior.ember = arsenal ? arsenal.embers + arsenal.flare : 0f;
            warrior.Tick(dt);
            Lances(dt, realDt);
            if (spray) spray.Tick(dt, head ? head.transform : null);
            Atmosphere(realDt, dt);
            if (mirror) mirror.Tick();
            Music(realDt);
            Overlay(realDt);
            AsthiSfx.Update(realDt);
            if (!preview) PlaceRigForCinematic();
        }

        // ------------------------------------------------------------------ intro: the warrior, the lake, the serpent rising
        void Intro(float realDt, float dt)
        {
            float t = stateT;
            ThirdPerson = true;
            if (t < 0.05f) AsthiSfx.PlayMusic(hero ? "jm_desert" : "jm_boss_intro", 0.95f);
            if (hero && t < 9f)
            {
                var wp = Vector3.Lerp(new Vector3(0.6f, dais, -4.5f), new Vector3(0.6f, dais, 5f), Mathf.Clamp01(t / 9f));      // he walks away from us, toward the storm
                warrior.transform.SetPositionAndRotation(wp, Quaternion.identity);
                if (warrior.animator) warrior.animator.SetFloat("Speed", t < 8.6f ? 1.35f : 0f);
                if (t < 0.05f) { warrior.Play("Move", 0f, 1f); warrior.swordInHand = true; }
                if (t > 0.6f && t - realDt <= 0.6f) AsthiSfx.Play("jv_d1", Vector3.zero, 1f, 1f, false);
                if (t > 5.2f && t - realDt <= 5.2f) AsthiSfx.Play("jv_d2", Vector3.zero, 1f, 1f, false);
                if (t > 8.4f && t - realDt <= 8.4f) AsthiSfx.Play("jv_d3", Vector3.zero, 1f, 1f, false);
            }
            // the lake is still; the long spined back breaks it; then the neck rises beside the moon
            if (t > 1.2f && t - realDt <= 1.2f) { AsthiSfx.Play("bx_water_surge", new Vector3(13, 0, 52), 1f, 0.8f, true, 30f); serpent.AddRipple(new Vector3(13, 0, 52)); }
            if (t > 1.6f && t - realDt <= 1.6f) serpent.Glide(new Vector3(13f, 22f, 52f), new Vector3(0, 30f, -60f), 6.5f);
            if (t > 3.4f && t - realDt <= 3.4f) { serpent.AddRipple(new Vector3(12, 0, 51)); if (spray) spray.Burst(new Vector3(13, 0.2f, 52), 40, 7f, new Color(0.5f, 0.38f, 0.36f), 5f); }
            if (t > 6.8f && t - realDt <= 6.8f) serpent.Glide(new Vector3(12f, 23f, 51f), new Vector3(0, 2, 0), 3f);
            if (t > 7.4f && t - realDt <= 7.4f) { AsthiSfx.Play(hero ? "dx_dragon_roar" : "bx_roar_rise", serpent.Snout, hero ? 1.3f : 1f, 0.92f, true, 30f); if (hero) { AsthiSfx.Play("dx_braam", Vector3.zero, 1f, 1f, false); AsthiSfx.Play("dx_dragon_wings", serpent.Snout, 1f, 1f, true, 30f); } AsthiHaptic.Pulse(0.8f, 0.6f); Shake = 0.35f; }
            Vector3 eye, look;
            if (t < 6.2f) { float k = Mathf.SmoothStep(0, 1, t / 6.2f); eye = Vector3.Lerp(new Vector3(0.35f, 1.95f, -9.6f), new Vector3(0.3f, 1.85f, -8.6f), k); look = new Vector3(2.6f, 7.8f, 60f); CamFov = 41f; }
            else if (t < 10.4f) { float k = Mathf.SmoothStep(0, 1, (t - 6.2f) / 4.2f); eye = Vector3.Lerp(new Vector3(-1.6f, 0.62f, -2.3f), new Vector3(-1.9f, 0.7f, -2.8f), k); look = Vector3.Lerp(serpent.HeadCenter + Vector3.down * 6f, serpent.HeadCenter, k); CamFov = 46f; }
            else { float k = Mathf.SmoothStep(0, 1, (t - 10.4f) / 3.4f); eye = Vector3.Lerp(new Vector3(0.75f, 2.1f, -1.9f), new Vector3(0f, dais + 1.62f, 0.05f), k); look = Vector3.Lerp(serpent.HeadCenter, serpent.EyeL, k * 0.5f); CamFov = Mathf.Lerp(46f, 78f, k); }
            CamEye = eye; CamLook = look;
            if (t > 13.1f) fadeTarget = 1f;
            if (t > 13.8f)
            {
                if (hero) { hero.Begin(warrior.transform.position, 0f); ThirdPerson = true; fadeTarget = 0f; }
                else { warrior.gameObject.SetActive(false); ThirdPerson = false; fadeTarget = 0f; fadeA = 0.85f; arsenal.enabledInput = true; Say("b1", "jv_b1"); }
                ShowTitle();
                serpent.Circle(38f, 5f, -0.17f, 5f);
                Enter(S.Fight); planIdx = 0; Act(A.Circle, 3f);
                if (!hero) { bedLo = AsthiSfx.Loop("jm_boss_lo", Vector3.zero, 0.0f, false); bedFull = AsthiSfx.Loop("jm_boss", Vector3.zero, 0.0f, false); }
            }
        }

        float titleT = -1f;
        void ShowTitle()
        {
            titleT = 0f;
            if (!titleRoot || !head) return;
            var f = head.transform.forward; f.y = 0; if (f.sqrMagnitude < 1e-3f) f = Vector3.forward; f.Normalize();
            titleRoot.SetPositionAndRotation(head.transform.position + f * 9f + Vector3.up * 2.2f, Quaternion.LookRotation(f));
        }

        // ------------------------------------------------------------------ the fight
        Step[] Plan => phase == 1 ? Plan1 : Plan2;
        void NextAct()
        {
            var st = Plan[planIdx % Plan.Length]; planIdx++;
            switch (st.a)
            {
                case A.Circle:
                    float sp = (phase == 1 ? 0.17f : 0.23f) * (planIdx % 2 == 0 ? 1f : -1f);
                    serpent.Circle(phase == 1 ? 38f : 34f, phase == 1 ? 5f : 5.5f, sp, phase == 1 ? 5.5f : 7f);
                    Act(A.Circle, st.p); break;
                case A.Charge: BeginCharge((int)st.p); break;
                case A.LungeWind: BeginLungeWind(); break;
                case A.Dive: BeginDive(); break;
            }
        }

        void Fight(float realDt, float dt)
        {
            ThirdPerson = false;
            var ph = PlayerHead;
            switch (act)
            {
                case A.Circle:
                    if (actT > actDur) NextAct();
                    break;
                case A.Charge:
                    serpent.mouth = Mathf.Clamp01((actT - 0.9f) / 1.1f);
                    if (spray && actT > 1f && Random.value < dt * 30f) spray.Puff(serpent.Mouth + serpent.head.forward * 0.8f, serpent.head.forward * 3f + Random.insideUnitSphere * 1.2f, new Color(0.55f, 0.8f, 1f), 1.4f, 1.6f);
                    if (actT > 2.1f) { Act(A.Volley); volleyCd = 0f; }
                    break;
                case A.Volley:
                    volleyCd -= dt;
                    if (volleyLeft > 0 && volleyCd <= 0f)
                    {
                        int idx = volleySize - volleyLeft; volleyLeft--;
                        float spread = volleySize > 1 ? (idx - (volleySize - 1) * 0.5f) * 0.32f : 0f;
                        FireLance(ph + Vector3.down * 0.35f + Vector3.Cross(Vector3.up, (ph - serpent.Mouth).normalized) * spread + Vector3.up * (idx % 2) * 0.25f);
                        volleyCd = phase == 1 ? 0.45f : 0.32f;
                    }
                    if (volleyLeft == 0) { serpent.mouth = Mathf.MoveTowards(serpent.mouth, 0f, dt * 2f); if (volleyCd < -1.4f) { serpent.mouth = 0f; NextAct(); } }
                    break;
                case A.LungeWind:
                    serpent.eyeGlow = Mathf.Lerp(1f, 2.6f, Mathf.Clamp01(actT / 1.2f));
                    AsthiHaptic.Rumble(0.15f * Mathf.Clamp01(actT - 1f), 0.15f * Mathf.Clamp01(actT - 1f));
                    if (actT > (phase == 1 ? 2.5f : 2.0f)) BeginLunge(phase == 1 ? 30f : 36f);
                    break;
                case A.Lunge: LungeTick(); break;
                case A.Recoil:
                    serpent.eyeGlow = Mathf.MoveTowards(serpent.eyeGlow, 1f, dt);
                    if (actT > 1.6f) NextAct();
                    break;
                case A.Dive: DiveTick(dt); break;
                case A.Under:
                    if (actT > 2.0f) BeginSurface();
                    break;
                case A.Surface:
                    if (serpent.HeadPos.y > -1f && !inWater) { }
                    if (actT > 1.1f) NextAct();
                    break;
                case A.Thrash:
                    if (actT > 2.2f) AfterThrash();
                    break;
                case A.Hold:
                    StaggerTick(dt);
                    break;
                case A.Rise:
                    if (actT > 3.6f) { Act(A.FinalLunge); prevSnout = serpent.Snout; var d = Flat(serpent.HeadPos); lungeDir = d; serpent.Lunge(PivotForSnout(ph + d * 1.2f, -d), ph, 15f); AsthiSfx.Play("bx_hiss", serpent.Snout, 1f, 0.8f, true, 20f); }
                    break;
                case A.FinalLunge: FinalLungeTick(realDt); break;
            }
            // surfacing / diving through the lake
            bool under = serpent.HeadPos.y + serpent.headScale * 0.3f < 0f;
            if (under != inWater)
            {
                inWater = under;
                var p = new Vector3(serpent.HeadPos.x, 0, serpent.HeadPos.z);
                serpent.AddRipple(p);
                AsthiSfx.Play(under ? "bx_splash_fall" : "bx_water_surge", p, under ? 0.7f : 0.9f, Random.Range(0.9f, 1.05f), true, 20f);
                if (spray) spray.Burst(p + Vector3.up * 0.3f, under ? 40 : 55, under ? 6f : 9f, new Color(0.72f, 0.8f, 0.88f), 3f);
                AsthiHaptic.Pulse(0.4f, 0.2f);
            }
            // the coils hiss past
            coilCd -= dt; hissCd -= dt;
            if (coilCd <= 0f)
            {
                float dd = serpent.BodyDistance(ph, out var c, out int ring);
                if (dd < 16f && c.y > -1f && ring > 10) { AsthiSfx.Play("bx_coil_rush", c, 0.75f, Random.Range(0.85f, 1.05f), true, 10f); coilCd = 4f; }
                else coilCd = 0.6f;
            }
            if (hissCd <= 0f && act == A.Circle) { AsthiSfx.Play("bx_hiss", serpent.Snout, 0.5f, Random.Range(0.85f, 1f), true, 15f); hissCd = Random.Range(7f, 11f); }
        }

        Vector3 Flat(Vector3 p) { p.y = 0; return p.sqrMagnitude > 1e-4f ? p.normalized : Vector3.forward; }

        Vector3 PivotForSnout(Vector3 snoutWorld, Vector3 faceDir)
        {
            var f = faceDir; f.y = 0; f.Normalize();
            var rot = Quaternion.LookRotation(f, Vector3.up);
            return snoutWorld - rot * (serpent.snoutLocal * serpent.headScale);
        }

        void BeginCharge(int n)
        {
            volleySize = volleyLeft = n;
            var d = Flat(serpent.HeadPos);
            var ph = PlayerHead;
            float dist = phase == 1 ? 29f : 26f;
            serpent.Glide(d * dist + Vector3.up * 3.5f, ph, 1.5f);
            Act(A.Charge);
            AsthiSfx.Play(hero ? "dx_dragon_roar" : "bx_frost_charge", d * dist + Vector3.up * 9f, hero ? 0.6f : 0.9f, hero ? 1.15f : 1f, true, 20f);
            if (!firstVolleyLine && !hero) { firstVolleyLine = true; Say("b2", "jv_b2"); }
        }

        void FireLance(Vector3 aim)
        {
            var l = new Lance { serial = ++lancesFired };
            var go = Instantiate(lanceProto.gameObject, lanceProto.parent); go.SetActive(true);
            l.t = go.transform; l.pos = serpent.Mouth + serpent.head.forward * 1.5f;
            float spd = phase == 1 ? 22f : 27f;
            l.vel = (aim - l.pos).normalized * spd;
            l.t.SetPositionAndRotation(l.pos, Quaternion.LookRotation(l.vel));
            var tr = new GameObject("LanceTrail").AddComponent<LineRenderer>(); tr.transform.SetParent(lanceProto.parent, false);
            tr.sharedMaterial = lanceTrail; tr.useWorldSpace = true; tr.textureMode = LineTextureMode.Stretch; tr.numCapVertices = 2;
            tr.widthCurve = AnimationCurve.Linear(0, 0.32f, 1, 0.04f); tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.colorGradient = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) } };
            l.trail = tr;
            lances.Add(l);
            AsthiSfx.Play(hero ? "dx_fire_breath" : "bx_frost_lance", l.pos, hero ? 0.7f : 0.85f, Random.Range(0.92f, 1.08f), true, 12f);
            if (spray) spray.Burst(l.pos, 10, 3f, new Color(0.6f, 0.82f, 1f), 0.9f);
        }

        void Lances(float dt, float realDt)
        {
            var ph = PlayerHead;
            for (int i = lances.Count - 1; i >= 0; i--)
            {
                var l = lances[i];
                l.life += dt;
                if (l.dead)
                {
                    if (l.hist.Count > 0) l.hist.RemoveAt(l.hist.Count - 1);
                    if (l.hist.Count > 0) l.hist.RemoveAt(l.hist.Count - 1);
                    l.trail.positionCount = l.hist.Count; if (l.hist.Count > 0) l.trail.SetPositions(l.hist.ToArray());
                    if (l.hist.Count == 0) { Destroy(l.t.gameObject); Destroy(l.trail.gameObject); lances.RemoveAt(i); }
                    continue;
                }
                var from = l.pos;
                if (l.reflected) l.vel = Vector3.RotateTowards(l.vel, (serpent.HeadCenter - l.pos).normalized * l.vel.magnitude, dt * 4f, 0f);
                l.pos += l.vel * dt;
                l.t.SetPositionAndRotation(l.pos, Quaternion.LookRotation(l.vel));
                l.t.Rotate(0, 0, l.life * 400f, Space.Self);
                l.hist.Insert(0, l.pos); if (l.hist.Count > 10) l.hist.RemoveAt(l.hist.Count - 1);
                l.trail.positionCount = l.hist.Count; l.trail.SetPositions(l.hist.ToArray());
                if (!l.reflected && hero && hero.active)
                {
                    float dh = Vector3.Distance(l.pos, hero.Chest);
                    if (dh < 2.6f && hero.Parry > 0f) { Parry(l); continue; }
                    if (dh < 1.0f) { if (hero.Dodge > 0f) { l.dead = true; l.t.gameObject.SetActive(false); AsthiSfx.Play("dx_fire_breath", l.pos, 0.3f, 1.6f); } else { Hurt(l.pos); Shatter(l, 0.6f); } continue; }
                    if (l.life > 4f || l.pos.y < -0.5f) { Shatter(l, 0.2f); continue; }
                }
                else if (!l.reflected)
                {
                    // the blade
                    if (arsenal.BladeMeets(from, l.pos, 0.32f))
                    {
                        if (arsenal.TipSpeed > 2.3f) Parry(l); else Block(l);
                        continue;
                    }
                    // the warrior
                    if (BossArsenal.SegSeg(from, l.pos, ph + Vector3.down * 0.1f, ph + Vector3.down * 1.1f) < 0.32f) { Hurt(l.pos); Shatter(l, 0.6f); continue; }
                    if (l.life > 4f || l.pos.y < -0.5f) { if (l.pos.y < 0.3f) serpent.AddRipple(l.pos); Shatter(l, 0.2f); continue; }
                }
                else
                {
                    if (Vector3.Distance(l.pos, serpent.HeadCenter) < serpent.headScale * 0.2f)
                    {
                        AsthiSfx.Play("bx_ice_shatter", l.pos, 1f, 0.8f, true, 15f);
                        AsthiSfx.Play("bx_roar_pain", serpent.Snout, 0.55f, 1.08f, true, 25f);
                        serpent.hurt = 1f; AddPosture(25f);
                        if (spray) spray.Burst(l.pos, 26, 5f, new Color(1f, 0.55f, 0.25f), 1.2f);
                        Shatter(l, 0f); continue;
                    }
                    if (l.life > 5f) { Shatter(l, 0f); continue; }
                }
            }
        }

        void Shatter(Lance l, float vol)
        {
            l.dead = true; l.t.gameObject.SetActive(false);
            if (vol > 0f) AsthiSfx.Play("bx_ice_shatter", l.pos, vol, Random.Range(0.9f, 1.1f), true, 4f);
            if (spray) spray.Burst(l.pos, 14, 2.5f, new Color(0.7f, 0.85f, 1f), 0.8f);
        }

        void Parry(Lance l)
        {
            L($"parry lance {l.serial}");
            l.reflected = true; l.life = 0f;
            l.vel = (serpent.HeadCenter - l.pos).normalized * 42f;
            l.trail.sharedMaterial = emberTrail;
            AsthiSfx.Play("bx_parry_perfect", l.pos, 1f, Random.Range(0.97f, 1.03f), false);
            AsthiSfx.Play("bx_sword_ember", l.pos, 0.6f, 1.1f);
            AsthiHaptic.Pulse(1f, 0.16f, false, true); AsthiHaptic.Pulse(0.5f, 0.1f, true, false);
            arsenal.embers = Mathf.Min(3, arsenal.embers + 1); arsenal.flare = 1.6f;
            Slow(0.22f, 0.35f);
            if (spray) spray.Burst(l.pos, 18, 3f, new Color(1f, 0.5f, 0.2f), 0.7f);
        }

        void Block(Lance l)
        {
            L($"block lance {l.serial}");
            AsthiSfx.Play("bx_block_heavy", l.pos, 0.9f, Random.Range(0.95f, 1.05f), true, 3f);
            AsthiHaptic.Pulse(0.85f, 0.12f, false, true);
            AddPosture(5f);
            Shake = Mathf.Max(Shake, 0.25f);
            Shatter(l, 0.8f);
        }

        void BeginLungeWind()
        {
            var d = Flat(serpent.HeadPos);
            var ph = PlayerHead;
            serpent.Glide(d * 33f + Vector3.up * 2.5f, ph, 1.6f);
            Act(A.LungeWind);
            AsthiSfx.Play("bx_roar_rise", d * 33f + Vector3.up * 12f, 0.85f, 1.05f, true, 25f);
            Shake = Mathf.Max(Shake, 0.3f);
        }

        void BeginLunge(float speed)
        {
            var ph = PlayerHead;
            lungeDir = Flat(serpent.HeadPos);
            lungeSnout = ph + lungeDir * 1.0f + Vector3.down * 0.15f;
            lungeTarget = PivotForSnout(lungeSnout, -lungeDir);
            serpent.Lunge(lungeTarget, lungeSnout - lungeDir * 200f, speed);     // a level strike: the snout arrives at the warrior's face
            prevSnout = serpent.Snout; resolved = false;
            Act(A.Lunge);
            AsthiSfx.Play("bx_coil_rush", serpent.Snout, 1f, 1.1f, true, 15f);
        }

        void LungeTick()
        {
            var ph = PlayerHead; var sn = serpent.Snout;
            float d = Vector3.Distance(sn, ph);
            LungeEta = d / Mathf.Max(serpent.Speed, 1f); LungeSnout = sn;
            if (!resolved && hero && hero.active)
            {
                if (d < 5.0f && hero.Parry > 0f)
                {
                    resolved = true; L("hero parries the strike");
                    AsthiSfx.Play("bx_parry_perfect", sn, 1f, 0.9f, false); AsthiSfx.Play("bx_block_heavy", sn, 1f, 0.8f, true, 6f); AsthiSfx.Play("dx_dragon_pain", sn, 0.8f, 1f, true, 25f);
                    AsthiHaptic.Pulse(1f, 0.3f); arsenal.embers = Mathf.Min(3, arsenal.embers + 1); arsenal.flare = 2f; serpent.hurt = 1.2f; Slow(0.2f, 0.6f); Shake = 0.7f;
                    AddPosture(phase == 1 ? 45f : 40f); if (state != S.Stagger) Recoil(); return;
                }
                if (d < 2.4f || serpent.Arrived)
                {
                    resolved = true;
                    if (hero.Dodge > 0f || BossArsenal.SegPoint(lungeSnout + lungeDir * 30f, lungeSnout, ph) > 2.0f) { AsthiSfx.Play("dx_wing_sweep", sn, 1f, 1f, true, 4f); L("hero rolls clear"); }
                    else Hurt(sn);
                    Recoil(); return;
                }
            }
            else if (!resolved)
            {
                if (d < 3.4f && arsenal.SwordOut && BossArsenal.SegSeg(arsenal.BladeBase, arsenal.BladeTip, prevSnout, sn) < 2.0f)
                {
                    resolved = true;
                    L($"lunge contact tip {arsenal.TipSpeed:F1}");
                    if (arsenal.TipSpeed > 2.3f)
                    {
                        AsthiSfx.Play("bx_parry_perfect", sn, 1f, 0.9f, false); AsthiSfx.Play("bx_block_heavy", sn, 1f, 0.8f, true, 6f);
                        AsthiSfx.Play("bx_roar_pain", sn, 0.9f, 1f, true, 25f);
                        AsthiHaptic.Pulse(1f, 0.3f);
                        arsenal.embers = Mathf.Min(3, arsenal.embers + 1); arsenal.flare = 2f;
                        serpent.hurt = 1.2f; Slow(0.18f, 0.6f); Shake = 0.7f;
                        if (spray) spray.Burst(sn, 30, 4f, new Color(1f, 0.55f, 0.25f), 1.2f);
                        AddPosture(phase == 1 ? 45f : 40f);
                    }
                    else
                    {
                        AsthiSfx.Play("bx_block_heavy", sn, 1f, 0.75f, true, 6f);
                        AsthiHaptic.Pulse(1f, 0.25f); Shake = 0.6f;
                        AddPosture(10f);
                    }
                    if (state != S.Stagger) Recoil();
                    return;
                }
                if (d < 1.8f || serpent.Arrived)
                {
                    resolved = true;
                    // a step aside is a dodge
                    float off = BossArsenal.SegPoint(lungeSnout + lungeDir * 30f, lungeSnout, ph);
                    if (off > 1.4f) AsthiSfx.Play("bx_coil_rush", sn, 0.8f, 1.3f, true, 4f);
                    else Hurt(sn);
                    Recoil();
                    return;
                }
            }
            prevSnout = sn;
        }

        void Recoil()
        {
            var d = Flat(serpent.HeadPos);
            serpent.Glide(d * 30f + Vector3.up * 5f, PlayerHead, 1.2f);
            Act(A.Recoil); LungeEta = 99f;
        }

        void BeginDive()
        {
            var d = Flat(serpent.HeadPos);
            serpent.Glide(d * 22f + Vector3.down * 26f, d * 12f + Vector3.down * 60f, 1.6f);
            Act(A.Dive);
            AsthiSfx.Play("bx_roar_rise", serpent.Snout, 0.6f, 1.2f, true, 25f);
        }

        void DiveTick(float dt)
        {
            if (actT > 1.9f)
            {
                // under the ice, it comes around behind you
                float yaw = head ? head.transform.eulerAngles.y * Mathf.Deg2Rad : 0f;
                bearing = yaw + Mathf.PI + (Random.value - 0.5f) * 0.9f;
                var d = Bearing(bearing);
                serpent.Glide(d * 26f + Vector3.down * 24f, d * 30f + Vector3.down * 24f, 1.7f);
                Act(A.Under);
                AsthiSfx.Play("bx_coil_rush", d * 12f, 0.5f, 0.7f, true, 12f);
            }
        }

        void BeginSurface()
        {
            var d = Flat(serpent.HeadPos);
            serpent.Glide(d * 26f + Vector3.up * 3.5f, PlayerHead, 1.0f);
            Act(A.Surface);
            AsthiSfx.Play("bx_roar_rise", d * 26f + Vector3.up * 12f, 0.9f, 1f, true, 25f);
            AsthiHaptic.Pulse(0.6f, 0.4f);
        }

        void AddPosture(float k)
        {
            if (state != S.Fight) return;
            posture += k;
            if (posture >= 100f) BeginStagger();
        }

        void BeginStagger()
        {
            Enter(S.Stagger); posture = 0f;
            foreach (var l in lances) if (!l.dead && !l.reflected) Shatter(l, 0.3f);
            var d = Flat(serpent.HeadPos);
            serpent.Glide(PivotForSnout(d * 12.5f + Vector3.up * 2.6f, -d), PlayerHead, 1.5f);
            serpent.mouth = 0f;
            Act(A.Hold);
            AsthiSfx.Play("bx_roar_pain", serpent.Snout, 1f, 0.85f, true, 25f);
            AsthiSfx.Play("bx_death_groan", serpent.Snout, 0.5f, 1.25f, true, 25f);
            AsthiHaptic.Pulse(0.9f, 0.4f);
            heartbeat = AsthiSfx.Loop("bx_heartbeat", Vector3.zero, 0.55f, false);
            if (!staggeredOnce && !hero) { staggeredOnce = true; Say("b3", "jv_b3"); }
        }

        void StaggerTick(float dt)
        {
            serpent.eyeGlow = 1.9f + 0.5f * Mathf.Sin(actT * 4f);
            if (actT > 1.5f && serpent.mode != BossSerpent.Mode.Hold) serpent.Hold(PlayerHead);
            if (actT > (phase == 1 ? 8f : 7f)) EndStagger();
        }

        void EndStagger()
        {
            if (heartbeat != null) { heartbeat.Stop(); heartbeat = null; }
            Enter(S.Fight);
            AsthiSfx.Play("bx_roar_rise", serpent.Snout, 0.9f, 1f, true, 25f);
            Recoil();
        }

        void EyeHit(BossArsenal.Arrow a, int eye)
        {
            L($"EYE {eye} hit");
            if (state != S.Fight && state != S.Stagger) return;
            if (eye == 0) serpent.eyeLOut = true; else serpent.eyeROut = true;
            if (heartbeat != null) { heartbeat.Stop(); heartbeat = null; }
            AsthiSfx.Play("bx_arrow_hit_eye", a.pos, 1f, 1f, true, 20f);
            AsthiSfx.Play("bx_roar_pain", serpent.Snout, 1f, 0.95f, true, 30f);
            AsthiHaptic.Pulse(1f, 0.5f);
            serpent.hurt = 1.6f; Slow(0.25f, 0.8f); Shake = 0.8f;
            if (spray) spray.Burst(a.pos, 40, 5f, new Color(0.85f, 0.3f, 0.2f), 1.5f);
            eyeShotOnce = true;
            foreach (var l in lances) if (!l.dead && !l.reflected) Shatter(l, 0.2f);
            Enter(S.Fight); posture = 0f;
            var d = Flat(serpent.HeadPos);
            serpent.Glide(d * 38f + Vector3.up * 12f, d * 70f + Vector3.up * 50f, 1.2f);
            Act(A.Thrash);
        }

        void AfterThrash()
        {
            if (serpent.eyeLOut && serpent.eyeROut)
            {
                Enter(S.Finale);
                var d = Flat(world.moonDir);
                serpent.Glide(d * 36f + Vector3.up * 10f, PlayerHead, 2.6f);
                Act(A.Rise);
                AsthiSfx.Play("bx_roar_final", serpent.Snout, 1f, 1f, true, 30f);
                AsthiHaptic.Pulse(1f, 1.2f); Shake = 1f;
                return;
            }
            phase = 2; planIdx = 0;
            NextAct();
        }

        public void HeroEyeHit(int eye, Vector3 p) { EyeHit(new BossArsenal.Arrow { pos = p, vel = Vector3.forward, ember = arsenal ? arsenal.embers : 0 }, eye); }
        public void HeroBodyHit(Vector3 p)
        {
            int em = arsenal ? arsenal.embers : 0; if (arsenal) arsenal.embers = 0;
            BodyHit(new BossArsenal.Arrow { pos = p, ember = em }, p, Vector3.Distance(p, serpent.HeadCenter) < serpent.headScale * 0.25f);
        }

        void BodyHit(BossArsenal.Arrow a, Vector3 p, bool headHit)
        {
            L($"arrow hit {(headHit ? "head" : "body")} ember {a.ember}");
            AsthiSfx.Play("bx_arrow_hit_scale", p, 0.9f, Random.Range(0.92f, 1.08f), true, 10f);
            if (a.ember > 0)
            {
                AsthiSfx.Play("bx_sword_ember", p, 0.9f, 0.8f, true, 12f);
                AsthiSfx.Play("bx_roar_pain", serpent.Snout, 0.5f + a.ember * 0.15f, 1.05f, true, 25f);
                if (spray) spray.Burst(p, 12 + a.ember * 10, 3f + a.ember, new Color(1f, 0.5f, 0.2f), 1f);
            }
            serpent.hurt = Mathf.Max(serpent.hurt, 0.35f + a.ember * 0.35f);
            AddPosture((headHit ? 8f : 4f) + a.ember * 18f);
        }

        void Hurt(Vector3 from)
        {
            L($"HIT from {from} act {act}");
            hits++;
            AsthiSfx.Play("bx_hurt", Vector3.zero, 0.9f, Random.Range(0.95f, 1.05f), false);
            AsthiSfx.Play("bx_ice_shatter", from, 0.8f, 0.8f, true, 3f);
            AsthiHaptic.Pulse(1f, 0.4f);
            hitA = 1f; Shake = 0.9f; Slow(0.4f, 0.25f);
            if (hits >= maxHits) { Enter(S.Lost); Slow(0.3f, 2f); }
        }

        void FinalLungeTick(float realDt)
        {
            var ph = PlayerHead; var sn = serpent.Snout;
            float d = Vector3.Distance(sn, ph);
            LungeEta = d / Mathf.Max(serpent.Speed, 1f); LungeSnout = sn;
            if (d < 11f && holdSlow > 0.5f) { holdSlow = 0.08f; AsthiSfx.Play("bx_slowmo_in", Vector3.zero, 1f, 1f, false); heartbeat = AsthiSfx.Loop("bx_heartbeat", Vector3.zero, 0.8f, false); arsenal.embers = 3; arsenal.flare = 2f; finaleWait = 0f; }
            if (holdSlow < 0.5f)
            {
                finaleWait += realDt;
                AsthiHaptic.Rumble(0.1f, 0.25f + 0.2f * Mathf.Sin(finaleWait * 8f));
                bool swung = hero && hero.active ? hero.Parry > 0f : arsenal.SwordOut && arsenal.TipSpeed > 2.3f;
                if ((swung && finaleWait > 0.4f) || finaleWait > 6f) BeginFinisher();
            }
        }

        // ------------------------------------------------------------------ the finishing blow (third person, slow motion)
        Vector3 finDir;
        void BeginFinisher()
        {
            Enter(S.Finisher); if (hero) hero.active = false;
            if (heartbeat != null) { heartbeat.Stop(); heartbeat = null; }
            arsenal.enabledInput = false; arsenal.ClearArrows();
            flashA = 1f;
            AsthiSfx.Play("bx_finisher_slash", Vector3.zero, 0.6f, 0.8f, false);
            finDir = Flat(world.moonDir);
            var sn = finDir * 5.8f + Vector3.up * (dais + 3.0f);
            serpent.Glide(PivotForSnout(sn, -finDir), sn - finDir * 200f, 0.25f);
            warrior.gameObject.SetActive(true);
            warrior.transform.SetPositionAndRotation(new Vector3(0, dais, 0) - finDir * 0.9f, Quaternion.LookRotation(finDir));
            warrior.bowInHand = false; warrior.swordInHand = true; warrior.Snap(); warrior.Play("Jump", 0f, 0.6f);
            holdSlow = 1f; slowK = 0.14f; slowT = 99f; TimeScale = 0.14f;
            finisherT = 0f;
        }

        public float finisherImpact = 3.3f;          // real seconds to the blow (the leap plays at 0.6x)
        void Finisher(float realDt, float dt)
        {
            ThirdPerson = true; CamFov = 48f;
            finisherT += realDt;
            float t = finisherT;
            var side = Vector3.Cross(Vector3.up, finDir);
            // low hero angle: behind and beside the warrior, looking up past his leap to the head against the moon
            float kf = Mathf.SmoothStep(0f, 1f, t / (finisherImpact + 2.5f));
            CamEye = -finDir * Mathf.Lerp(6.5f, 4.8f, kf) + side * Mathf.Lerp(3.4f, 2.3f, kf) + Vector3.up * (dais + 0.55f);
            CamLook = finDir * 10f + Vector3.up * Mathf.Lerp(5.2f, 7.2f, kf);
            if (t > finisherImpact)
            {
                float kb = Mathf.SmoothStep(0f, 1f, (t - finisherImpact) / 1.6f);         // pull back wide as the colossus reels
                CamEye = Vector3.Lerp(CamEye, -finDir * 11f + side * 1.5f + Vector3.up * 2.4f, kb);
                CamLook = Vector3.Lerp(CamLook, finDir * 40f + Vector3.up * 9f, kb);
            }
            warrior.speed = (t < finisherImpact ? 0.6f : 0.85f) / Mathf.Max(TimeScale, 0.05f);     // the leap in slow motion on its own clock
            if (t > finisherImpact && t - realDt <= finisherImpact)
            {
                flashA = 1f; fadeColor = Color.white;
                AsthiSfx.Play("bx_finisher_slash", Vector3.zero, 1f, 1f, false);
                AsthiSfx.Play("bx_roar_final", serpent.Snout, 1f, 0.9f, true, 30f);
                AsthiSfx.Play("bx_parry_perfect", serpent.Snout, 0.8f, 0.7f, false);
                AsthiHaptic.Pulse(1f, 0.8f);
                arsenal.flare = 3f; serpent.hurt = 2f; Shake = 1f;
                if (spray) spray.Burst(serpent.HeadCenter, 60, 7f, new Color(1f, 0.6f, 0.3f), 1.8f);
                FadeBeds(1.2f);
                AsthiSfx.PlayMusic(hero ? "jm_rivers" : "jm_boss_end", 0.95f);
                slowT = 0.9f; slowK = 0.3f;
                serpent.Glide(finDir * 18f + Vector3.up * 14f, finDir * 50f + Vector3.up * 40f, 1.6f);
            }
            if (t > finisherImpact + 0.05f) fadeColor = Color.Lerp(fadeColor, Color.black, realDt * 2f);
            if (t > finisherImpact + 1.8f) BeginEnding();
        }

        // ------------------------------------------------------------------ the water comes home
        float endT;
        void BeginEnding()
        {
            Enter(S.Ending); endT = 0f; slowT = 0f; slowK = 1f;
            serpent.Sink();
            AsthiSfx.Play("bx_death_groan", serpent.Snout, 1f, 0.9f, true, 30f);
            warrior.transform.position = new Vector3(0, dais, 0); warrior.Play("Stand", 0.6f, 1f);
        }

        void Ending(float realDt, float dt)
        {
            ThirdPerson = true; CamFov = 40f;
            endT += realDt; float t = endT;
            if (t > 6.5f && t - realDt <= 6.5f) { warrior.Play("Kneel", 0.8f, 0.7f); }
            if (t > 3.5f && t - realDt <= 3.5f)
            {
                var p = new Vector3(serpent.HeadPos.x, 0, serpent.HeadPos.z);
                AsthiSfx.Play("bx_splash_fall", p, 1f, 0.85f, true, 30f);
                for (int i = 0; i < 4; i++) serpent.AddRipple(p + Random.insideUnitSphere * 8f);
                if (spray) spray.Burst(p + Vector3.up, 45, 8f, new Color(0.32f, 0.24f, 0.23f), 7f);
                AsthiHaptic.Pulse(1f, 1f); Shake = 0.6f;
            }
            if (t > 5f && t - realDt <= 5f) AsthiSfx.Play("bx_ice_thaw", Vector3.zero, 0.9f, 1f, false);
            if (t > 8f && t - realDt <= 8f) { if (hero) AsthiSfx.Play("jv_d4", Vector3.zero, 1f, 1f, false); else Say("b4", "jv_b4"); }
            if (t > 20f && t - realDt <= 20f && !hero) Say("b5", "jv_b5");
            if (t > 5f) thaw = Mathf.Clamp01((t - 5f) / 24f);
            if (t > 6f) dawn = Mathf.SmoothStep(0, 1, (t - 6f) / 30f);
            // the camera: behind the kneeling warrior, the lake opening to the dawn, a slow crane
            var d = finDir.sqrMagnitude > 0.5f ? finDir : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, d);
            float k = Mathf.SmoothStep(0, 1, t / 44f);
            CamEye = new Vector3(0, dais, 0) - d * Mathf.Lerp(6.5f, 11f, k) + side * Mathf.Lerp(0.8f, 1.6f, k) + Vector3.up * Mathf.Lerp(1.6f, 3.2f, k);
            CamLook = d * 60f + Vector3.up * Mathf.Lerp(4.5f, 6.5f, k);
            if (t > 32f && t - realDt <= 32f) titleT = 100f;
            if (t > 43f) fadeTarget = 1f;
            if (t > 46.5f) { Enter(S.Done); FadeBeds(1f); if (!preview) SceneManager.LoadScene(nextScene); }
        }

        // ------------------------------------------------------------------ lost: again
        void Lost(float realDt, float dt)
        {
            if (stateT < 0.05f) { arsenal.enabledInput = false; AsthiSfx.Play("bx_roar_rise", serpent.Snout, 0.8f, 0.8f, true, 30f); FadeBeds(2f); }
            fadeTarget = 1f; fadeColor = Color.Lerp(fadeColor, new Color(0.02f, 0.03f, 0.04f), realDt);
            if (stateT > 2.5f && stateT - realDt <= 2.5f) titleT = 200f;
            if (stateT > 6.5f)
            {
                hits = 0; posture = 0f; phase = 1; planIdx = 0; arsenal.embers = 0;
                serpent.eyeLOut = serpent.eyeROut = false; serpent.eyeGlow = 1f;
                foreach (var l in lances) if (!l.dead) Shatter(l, 0f);
                serpent.Init(new Vector3(0, -30f, -46f), Vector3.up);
                serpent.Circle(38f, 5f, 0.17f, 5f);
                fadeTarget = 0f; titleT = -1f; arsenal.enabledInput = true;
                if (!hero) { bedLo = AsthiSfx.Loop("jm_boss_lo", Vector3.zero, 0.0f, false); bedFull = AsthiSfx.Loop("jm_boss", Vector3.zero, 0.0f, false); }
                Enter(S.Fight); Act(A.Circle, 5f);
            }
        }

        // ------------------------------------------------------------------ atmosphere, music, overlays
        void Atmosphere(float realDt, float dt)
        {
            float fogK = phase >= 2 || state == S.Finale ? 0.78f : 1f;
            if (state == S.Ending) fogK = Mathf.Lerp(1f, 0.42f, dawn);
            world.fogDensity = Mathf.Lerp(world.fogDensity, fogD0 * fogK, realDt * 0.5f);
            var dawnFog = hero ? new Color(0.3f, 0.36f, 0.32f) : new Color(0.19f, 0.135f, 0.12f);
            world.fogColor = Color.Lerp(fog0, dawnFog, dawn);
            if (sandMat) sandMat.SetColor("_Tint", Color.Lerp(sandTint, new Color(0.2f, 0.42f, 0.12f), Mathf.SmoothStep(0f, 1f, thaw)));
            world.ambient = Color.Lerp(amb0, new Color(0.17f, 0.13f, 0.12f), dawn);
            world.moonDread = Mathf.Lerp(hero ? 0.45f : 1f, 0f, dawn);
            world.redSkyLevel = Mathf.Lerp(0.5f, 0f, dawn);
            float snowWant = state == S.Ending ? Mathf.Lerp(0.8f, 0f, Mathf.Clamp01(endT / 18f)) : (phase >= 2 || state == S.Finale ? 1f : 0.7f);
            snow = Mathf.MoveTowards(snow, snowWant, realDt * 0.2f);
            if (snowMat) snowMat.SetFloat("_Density", snow);
            Shader.SetGlobalVector("_BW_Snow", new Vector4(TimeScale, phase >= 2 ? 1.5f : 0.6f, 0, 0));
            Shader.SetGlobalVector("_BW_Dawn", new Vector4(dawn, hero ? 1f : 0f, 0, 0));
            var moonC = Color.Lerp(new Color(0.62f, 0.13f, 0.07f), new Color(0.78f, 0.8f, 0.84f), dawn);
            Shader.SetGlobalVector("_BW_MoonSky", new Vector4(moonC.r, moonC.g, moonC.b, 1f));
            if (waterMat) waterMat.SetFloat("_Thaw", thaw);
            // the warm light of the blade (the world's "lantern") and the cold breath light
            float ember = arsenal ? arsenal.embers * 0.28f + arsenal.flare * 0.35f : 0f;
            if (warrior.gameObject.activeSelf && emberLight && warrior.swordProp) emberLight.position = warrior.swordProp.TransformPoint(new Vector3(0, 0.7f, 0));
            else if (emberLight && arsenal) emberLight.position = arsenal.BladeMid;
            world.lanternLevel = hero ? 0.02f : Mathf.Lerp(world.lanternLevel, Mathf.Min(0.75f, (arsenal && (arsenal.SwordOut || warrior.gameObject.activeSelf) ? 0.15f + ember * 0.6f : 0.05f)) * (1f - dawn * 0.7f), realDt * 6f);
            if (frostLight) frostLight.position = serpent.Mouth + serpent.head.forward * 2f;
            world.light2Intensity = Mathf.Lerp(world.light2Intensity, serpent.mouth * 9f + (state == S.Stagger ? 1.5f : 0f), realDt * 8f);
            world.windStrength = Mathf.Lerp(world.windStrength, state == S.Ending ? Mathf.Lerp(0.6f, 0.2f, dawn) : (phase >= 2 ? 0.9f : 0.65f), realDt * 0.5f);
            world.Tick(dt);
            Shake = Mathf.MoveTowards(Shake, 0f, realDt * 1.6f);
        }

        float desertLoopAt = -1f;
        void Music(float realDt)
        {
            if (hero)
            {
                if (state == S.Fight || state == S.Stagger || state == S.Finale) { if (desertLoopAt < 0f) desertLoopAt = T + 104f; if (T > desertLoopAt) { bedFull = AsthiSfx.Loop("jm_desert", Vector3.zero, 0.7f, false, 3f, 48f); desertLoopAt = 1e9f; } }
                if (blizzard != null) blizzard.SetVolume(state == S.Ending ? Mathf.Lerp(0.45f, 0.0f, dawn) : 0.45f);
                return;
            }
            if (state == S.Intro || state == S.Done) return;
            bool fighting = state == S.Fight || state == S.Stagger || state == S.Finale;
            if (fighting)
            {
                bool hot = state != S.Fight || act == A.Charge || act == A.Volley || act == A.LungeWind || act == A.Lunge || act == A.Surface || act == A.Thrash;
                bedMix = Mathf.MoveTowards(bedMix, hot ? 1f : 0.25f, realDt * (hot ? 0.8f : 0.25f));
            }
            bedKeyT += realDt;
            if (bedKeyT > 0.25f)
            {
                bedKeyT = 0f;
                float fadeIn = state == S.Fight || state == S.Stagger || state == S.Finale ? 1f : 0f;
                float duck = curSub != null && T < subEnd ? 0.6f : 1f;
                if (bedFull != null) bedFull.SetVolume(Mathf.Lerp(0.15f, 0.7f, bedMix) * fadeIn * duck * bedFade);
                if (bedLo != null) bedLo.SetVolume(Mathf.Lerp(0.75f, 0.25f, bedMix) * fadeIn * duck * bedFade);
                if (blizzard != null) blizzard.SetVolume(state == S.Ending ? Mathf.Lerp(0.45f, 0.08f, dawn) : 0.5f);
            }
            if (bedFadeDur > 0f)
            {
                bedFade = Mathf.MoveTowards(bedFade, 0f, realDt / bedFadeDur);
                if (bedFade <= 0f) { bedFull?.Stop(); bedLo?.Stop(); bedFull = bedLo = null; bedFadeDur = 0f; bedFade = 1f; }
            }
        }
        float bedFade = 1f, bedFadeDur;
        void FadeBeds(float s) { if (bedFull != null || bedLo != null) bedFadeDur = s; }

        void Say(string id, string clip)
        {
            var c = AsthiAudioDirector.Clip(clip);
            float len = c ? c.length : 3f;
            AsthiSfx.Play(clip, Vector3.zero, 1f, 1f, false);
            curSub = id; subEnd = T + len + 0.6f;
        }

        void Overlay(float realDt)
        {
            // subtitles follow the gaze, low in the view
            if (head && subtitlePlate)
            {
                float yaw = head.transform.eulerAngles.y;
                var rot = Quaternion.Euler(20f, yaw, 0f);
                subtitlePlate.SetPositionAndRotation(head.transform.position + rot * Vector3.forward * 2.2f, rot);
            }
            subA = Mathf.MoveTowards(subA, curSub != null && T < subEnd ? 1f : 0f, realDt * 2.5f);
            for (int i = 0; i < subtitles.Length; i++) if (subtitles[i]) AsthiTextFx.Apply(subtitles[i], subtitleIds[i] == "sub_" + curSub ? subA * 0.9f : 0f, 1f, 0.2f);
            // title cards
            if (titleT >= 0f)
            {
                titleT += realDt;
                float tt = titleT;
                if (tt < 100f)
                {
                    float a = Mathf.Clamp01(tt / 1.2f) * Mathf.Clamp01((5.5f - tt) / 1.2f);
                    AsthiTextFx.Apply(titleVritra, a, Mathf.Clamp01(tt / 1.6f), 0.6f);
                    AsthiTextFx.Apply(titleVritraSub, Mathf.Clamp01((tt - 0.9f) / 1.2f) * Mathf.Clamp01((5.5f - tt) / 1.2f), 1f, 0.3f);
                    if (tt > 6f) titleT = -1f;
                }
                else if (tt < 200f)
                {
                    float u = tt - 100f;
                    if (u < 0.05f && titleRoot && head) { var f = head.transform.forward; f.y = 0; f.Normalize(); titleRoot.SetPositionAndRotation(head.transform.position + f * 9f + Vector3.up * 1.2f, Quaternion.LookRotation(f)); }
                    AsthiTextFx.Apply(titleRivers, Mathf.Clamp01(u / 1.5f) * Mathf.Clamp01((11f - u) / 1.5f), Mathf.Clamp01(u / 2f), 0.6f);
                    AsthiTextFx.Apply(titleCh1, Mathf.Clamp01((u - 1.5f) / 1.5f) * Mathf.Clamp01((11f - u) / 1.5f), 1f, 0.3f);
                }
                else
                {
                    float u = tt - 200f;
                    if (u < 0.05f && titleRoot && head) { var f = head.transform.forward; f.y = 0; f.Normalize(); titleRoot.SetPositionAndRotation(head.transform.position + f * 6f, Quaternion.LookRotation(f)); }
                    AsthiTextFx.Apply(titleAgain, Mathf.Clamp01(u / 0.8f) * Mathf.Clamp01((3.6f - u) / 0.8f), Mathf.Clamp01(u / 1f), 0.7f);
                }
            }
            else foreach (var r in new[] { titleVritra, titleVritraSub, titleRivers, titleCh1, titleAgain }) if (r) r.enabled = false;
            // fades, the white flash of a finishing blow, the frost of a hit
            flashA = Mathf.MoveTowards(flashA, 0f, realDt * 1.8f);
            fadeA = Mathf.MoveTowards(fadeA, fadeTarget, realDt * (fadeTarget > fadeA ? 1.4f : 0.9f));
            float a2 = Mathf.Max(fadeA, flashA);
            var c = flashA > fadeA ? Color.white : fadeColor;
            if (fade && head)
            {
                fade.enabled = a2 > 0.002f;
                if (fade.enabled) { fade.sharedMaterial.SetFloat("_Alpha", a2); fade.sharedMaterial.SetColor("_Color", c); fade.transform.SetPositionAndRotation(head.transform.position + head.transform.forward * 0.25f, head.transform.rotation); }
            }
            hitA = Mathf.MoveTowards(hitA, 0f, realDt * 1.5f);
            float frost = Mathf.Max(hitA * 0.5f, state == S.Lost ? 0.4f : 0f) + (hits >= maxHits - 1 && state == S.Fight ? 0.08f + 0.04f * Mathf.Sin(T * 3f) : 0f);
            if (hitFlash && head)
            {
                hitFlash.enabled = frost > 0.002f;
                if (hitFlash.enabled) { hitFlash.sharedMaterial.SetFloat("_Alpha", frost); hitFlash.transform.SetPositionAndRotation(head.transform.position + head.transform.forward * 0.24f, head.transform.rotation); }
            }
        }

        // in the headset the cinematics move the whole rig (the head stays free)
        S lastRigState = S.Done;
        void PlaceRigForCinematic()
        {
            if (!rig || !head) return;
            bool cine = ThirdPerson;
            if (cine && (lastRigState != state || state == S.Intro))
            {
                var local = head.transform.position - rig.transform.position;
                var f = CamLook - CamEye; f.y = 0;
                float headYaw = head.transform.localEulerAngles.y;
                float yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg - headYaw;
                rig.transform.rotation = Quaternion.Euler(0, yaw, 0);
                local = head.transform.position - rig.transform.position;
                rig.transform.position = CamEye - local;
            }
            else if (!cine && lastRigState != state && (state == S.Fight))
            {
                rig.transform.SetPositionAndRotation(new Vector3(0, dais, 0), rig.transform.rotation);
            }
            lastRigState = state;
        }
    }
}
