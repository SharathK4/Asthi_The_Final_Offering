using System;
using UnityEngine;

namespace Asthi
{
    /// Chapter I, one continuous take from the photo's meadow to the first gate.
    ///   Intro    — he kneels where the opening left him ("Rise."), rises.
    ///   Explore  — the open moor. THE MOON IS THE CLOCK: it sinks toward the shrine hill, darkens, turns to the burning ring; the
    ///              night closes in (ambient sinks, fog thickens, wind rises). A distant bell, cairns and a broken trail lead the way.
    ///   Shrine   — checkpoint cinematic (image 20): he plants the staff beyond the colonnade, it ignites gold, he kneels; the moon rises again.
    ///   Gorge/Ledge/Descent — one take, autopilot, "The Garden Below": through the hill, the maze revealed below, down the stairs to
    ///              the red pillar (image 21).
    ///   Maze     — gameplay, no music: wind in the hedges, frost underfoot, the lantern the only light. The moon again; the golden bees
    ///              come only when the night is nearly gone.
    ///   Exit/Door — the dark sand, the door of light (image 29), "The First Gate", into the light.
    ///   Lost     — the moon touches the earth: the lantern gutters out, darkness, back to the last place that holds you.
    public class MeadowDirector : MonoBehaviour
    {
        [Serializable] public class Sub { public string id; public Renderer r; }
        public enum S { Intro, Explore, Shrine, Gorge, Ledge, Descent, Maze, Exit, Door, Lost, End }

        public MeadowWorld world; public AsthiPilgrimMotor motor; public Camera head;
        public Transform staff, light2, subtitlePlate;
        public Renderer beam, beamGround, doorGlow, doorHalo, doorFloor, doorBeyond, fade, doorWall, doorCarpet, doorAir;
        public MeadowBees bees;
        public Sub[] subtitles;
        public Vector3 start, plantSpot, shrineFront, ledge, stairTop, stairBottom, mazeGate, exitPos, doorPos, beamPos, mazeMin, mazeMax;
        public Vector3[] gorge, trail;
        public float bound = 44f;
        [Header("The moon")]
        public float exploreSeconds = 330f, mazeSeconds = 420f;
        public string nextScene = "Boss";               // the first gate opens onto the frozen lake
        public bool preview;

        public S state = S.Intro;
        public float MoonT { get; set; }                     // 0..1 of the current night
        public bool Checkpoint { get; private set; }         // the shrine holds his place
        float T, stateT, subA, subEnd, fadeA = 1f, fadeTarget, beamA, beamTarget, l2Target, redTarget, moonRestore;
        string curSub;
        bool planted, kneeled, warned1, warned2, said5, saidAgain;
        float bellT = 6f, beatT;
        S lostFrom;
        AsthiSfx.LoopHandle hedgeLoop, beamLoop, doorLoop, droneLoop, gorgeLoop;
        Color amb0, fog0; float fogD0 = -1f, wind0;
        // zone palettes (the base the night darkens): the moor's grey mist (image 18), the shrine's night (image 20),
        // the tunnel, the maze's dark red murk (image 21), the black plain of the door (image 29)
        Color zAmb, zFog; float zDen, zLan = 1f, zFogMax = 0.93f; bool zInit;
        void Zone(float dt, Vector3 p)
        {
            Color a = amb0, f = fog0; float d = fogD0, lan = 1f, fm = 0.93f;
            float nearShrine = Mathf.InverseLerp(45f, 12f, Flat(p, shrineFront));
            if (state <= S.Explore) { a = Color.Lerp(amb0, amb0 * 0.62f, nearShrine); f = Color.Lerp(fog0, new Color(0.042f, 0.042f, 0.045f), nearShrine); }
            else if (state == S.Shrine || (state == S.Gorge && !MeadowWorld.InTunnel(p.x, p.z, 1.5f) && p.z < shrineFront.z + 12f))
            { a = amb0 * 0.27f; f = new Color(0.018f, 0.018f, 0.02f); lan = planted ? 0.06f : 1f; }
            else if (state == S.Gorge) { a = amb0 * 0.25f; f = new Color(0.02f, 0.016f, 0.015f); d = fogD0 * 1.4f; }
            else if (state >= S.Ledge && state <= S.Maze) { a = new Color(0.075f, 0.077f, 0.085f); f = new Color(0.034f, 0.021f, 0.024f); d = state == S.Maze ? 0.048f : 0.026f; fm = 1.0f; }
            else if (state >= S.Exit && state < S.Lost) { a = new Color(0.016f, 0.015f, 0.016f); f = new Color(0.005f, 0.004f, 0.004f); d = 0.03f; lan = 0.22f; fm = 0.99f; }
            if (!zInit) { zAmb = a; zFog = f; zDen = d; zLan = lan; zFogMax = fm; zInit = true; }
            float k = 1f - Mathf.Exp(-dt * 0.6f);
            if (world) { world.grade.z = Mathf.Lerp(world.grade.z, state >= S.Exit && state < S.Lost ? 0f : state >= S.Ledge ? 0.15f : state == S.Shrine ? 0f : 0.3f, k);
                         world.moonLight = Mathf.Lerp(world.moonLight, state >= S.Ledge && state <= S.Maze ? 1.4f : 0.55f, k);
                         world.moonLightRedCap = state >= S.Ledge && state <= S.Maze ? 0.12f : 1f;
                         world.lanternRadius = Mathf.Lerp(world.lanternRadius, state == S.Maze ? 6.5f : 5f, k);              // in the garden the flame paints the frost around him
                         world.lanternIntensity = Mathf.Lerp(world.lanternIntensity, state == S.Maze ? 18.5f : 17f, k); }
            zAmb = Color.Lerp(zAmb, a, k); zFog = Color.Lerp(zFog, f, k); zDen = Mathf.Lerp(zDen, d, k); zLan = Mathf.Lerp(zLan, lan, 1f - Mathf.Exp(-dt * 1.2f)); zFogMax = Mathf.Lerp(zFogMax, fm, k);
        }
        public Vector3 CamEye { get; private set; }
        public Vector3 CamLook { get; private set; }
        public float CamYaw;                                   // the player's snap-turn yaw (gameplay states)
        public float StateTime => stateT;
        Vector3 eyeVel, eyeS; bool eyeInit;

        public static float LineDur(string k)
        {
            var ta = Resources.Load<TextAsset>("Data/journey_audio");
            if (ta == null) return 4f;
            var j = ta.text; int i = j.IndexOf("\"" + k + "\""); if (i < 0) return 4f;
            int c = j.IndexOf(':', i), e = j.IndexOfAny(new[] { ',', '}' }, c);
            return float.TryParse(j.Substring(c + 1, e - c - 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 4f;
        }
        void Say(string k) { AsthiSfx.Play2D("jv_" + k, 1f); curSub = "sub_o" + k; subEnd = T + LineDur(k) + 0.5f; }
        void Go(S s) { state = s; stateT = 0f; }

        void Start() { if (!preview) Begin(); }
        public void Begin()
        {
            T = 0f; Go(S.Intro); fadeA = 1f; fadeTarget = 0f; MoonT = 0f; Checkpoint = false;
            if (fade) fade.sharedMaterial.SetColor("_Color", Color.black);
            foreach (var s in subtitles) if (s.r) s.r.enabled = false;
            if (bees) { bees.active = false; bees.urgency = 0f; }
            if (motor) { motor.canMove = false; motor.followRig = false; }
            if (world) { amb0 = world.ambient; fog0 = world.fogColor; fogD0 = world.fogDensity; wind0 = world.windStrength; }
            AsthiSfx.Loop("os_amb_grass_close", Vector3.zero, 0.85f, false);
            AsthiSfx.Loop("os_amb_spruce_far", Vector3.zero, 0.45f, false, 3f, 3.1f);
            AsthiSfx.Loop("os_amb_fog_air", Vector3.zero, 0.4f, false, 3f, 1.7f);
            droneLoop = AsthiSfx.Loop("jx_night_drone", Vector3.zero, 0f, false);
            if (world) world.OnGust += g => { if (state <= S.Explore || state == S.Maze) AsthiSfx.Play(g > 0.8f ? "jf_wind_gust_c" : "os_grass_gust_a", Eye() + Vector3.left * 6f, 0.6f + 0.4f * g, 1f, true, 8f); };
            SetMoon(0f, false);
        }

        Vector3 Eye() => head && !preview ? head.transform.position : CamEye;
        void Update() { if (!preview) Tick(Mathf.Min(Time.deltaTime, 0.05f)); }

        // ------------------------------------------------------------------ the moon: position and dread for the current night
        void SetMoon(float t, bool maze)
        {
            if (!world) return;
            float az0 = maze ? -2f : -22.6f, az1 = maze ? 4f : -16f, el0 = maze ? 22f : 25f, el1 = 1.2f;     // the moor's moon starts where the opening showed it; over the maze, the eclipse hangs behind the goal
            float k = Mathf.SmoothStep(0f, 1f, t) * 0.25f + t * 0.75f;
            float az = Mathf.Lerp(az0, az1, k) * Mathf.Deg2Rad, el = Mathf.Lerp(el0, el1, k) * Mathf.Deg2Rad;
            world.moonDir = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
            world.moonDread = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.97f, t));
            if (maze) world.moonDread = Mathf.Max(world.moonDread, 0.82f);                 // over the maze: the blood-red ring (references 16/17)
            world.moonRadiusDeg = maze ? Mathf.Lerp(8.5f, 10.5f, t) : Mathf.Lerp(2.7f, 4.2f, world.moonDread);   // the low red moon looms larger
            float dark = Mathf.Pow(Mathf.Clamp01(t), 1.25f);
            world.ambient = zAmb * Mathf.Lerp(1f, 0.32f, dark);
            world.fogColor = zFog * Mathf.Lerp(1f, 0.45f, dark) + new Color(0.010f, 0.0f, 0.0f) * world.moonDread;
            world.fogDensity = zDen * Mathf.Lerp(1f, 1.4f, dark);
            world.fogMax = zFogMax;
            world.windStrength = wind0 * Mathf.Lerp(1f, 1.9f, dark);
            world.lanternLevel = zLan * (t > 0.9f ? 1f - 0.3f * Mathf.PerlinNoise(T * 3.1f, 0.3f) * Mathf.InverseLerp(0.9f, 1f, t) : 1f);
        }

        public void Tick(float dt)
        {
            T += dt; stateT += dt; AsthiSfx.Clock = T; AsthiSfx.Update(dt);
            var p = motor ? motor.transform.position : Vector3.zero;
            bool explore = state == S.Explore, maze = state == S.Maze;
            if (explore || maze)
            {
                MoonT += dt / (explore ? exploreSeconds : mazeSeconds);
                if (!warned1 && MoonT > 0.6f) { warned1 = true; Say("n1"); }
                if (!warned2 && MoonT > 0.86f) { warned2 = true; Say("n2"); }
                if (MoonT >= 1f) { lostFrom = state; Go(S.Lost); }
                droneLoop?.SetVolume(Mathf.SmoothStep(0f, 0.9f, Mathf.InverseLerp(0.45f, 1f, MoonT)));
                if (MoonT > 0.85f) { beatT -= dt; if (beatT <= 0f) { beatT = Mathf.Lerp(1.3f, 0.75f, Mathf.InverseLerp(0.85f, 1f, MoonT)); AsthiSfx.Play2D("jx_heartbeat", Mathf.Lerp(0.35f, 0.8f, Mathf.InverseLerp(0.85f, 1f, MoonT))); } }
            }
            Zone(dt, p);
            if (state != S.Lost) SetMoon(Mathf.Clamp01(MoonT + moonRestore), state >= S.Gorge);
            moonRestore = Mathf.MoveTowards(moonRestore, 0f, dt * 0.09f);           // the restored moon climbs back over ~10 s
            switch (state)
            {
                case S.Intro:
                    if (stateT > 0.8f && motor && motor.Kneeling) motor.Rise();
                    if (stateT > 3.6f) { if (motor) motor.canMove = true; Go(S.Explore); }
                    break;

                case S.Explore:
                    bellT -= dt; if (bellT <= 0f) { bellT = 26f; AsthiSfx.Play("jx_shrine_bell", shrineFront + Vector3.up * 6f, 0.85f, 0.94f, true, 30f); }
                    redTarget = Mathf.InverseLerp(150f, 40f, Flat(p, shrineFront)) * 0.75f + 0.12f;
                    if (motor && trail != null && trail.Length > 1 && TrailDist(p) > bound)
                    {
                        var q = NearestOnTrail(p); var back = q - p; back.y = 0;
                        motor.transform.position = Vector3.MoveTowards(p, p + back.normalized * 2f, dt * 1.5f);
                    }
                    if (p.z > shrineFront.z - 6.5f && Mathf.Abs(p.x - shrineFront.x) < 9f) { Go(S.Shrine); BeginShrine(); }
                    break;

                case S.Shrine:
                    ShrineTick(dt, p);
                    break;

                case S.Gorge:
                    redTarget = 0.55f + 0.35f * Mathf.InverseLerp(gorge[0].z, ledge.z, p.z);
                    if (gorgeLoop == null) gorgeLoop = AsthiSfx.Loop("jx_gorge_wind", gorge[gorge.Length / 2] + Vector3.up * 4f, 0.9f, true, 6f);
                    if (motor && motor.autoIdx >= motor.autopath.Length) { Go(S.Ledge); motor.Halt(); motor.autopilot = false; Say("j3"); gorgeLoop?.SetVolume(0.25f); }
                    break;

                case S.Ledge:
                    redTarget = 0.95f; beamTarget = 1f;
                    if (stateT > 9.5f) { Go(S.Descent); Auto(new[] { stairTop + Vector3.back * 0.6f, Vector3.Lerp(stairTop, stairBottom, 0.5f), stairBottom, mazeGate + Vector3.back * 0.6f }, 1.15f); }
                    break;

                case S.Descent:
                    beamTarget = 1f;
                    LightAtBeam();
                    if (beamLoop == null) beamLoop = AsthiSfx.Loop("jx_beam_hum", beamPos + Vector3.up * 3f, 1f, true, 10f);
                    if (motor && motor.autoIdx >= motor.autopath.Length)
                    {
                        Go(S.Maze); MoonT = 0f; warned1 = warned2 = false; moonRestore = 0f;
                        motor.autopilot = false; motor.canMove = true; Say("j4");
                        FrostSteps(true);
                        AsthiSfx.FadeMusic(8f);                                 // the score yields to the wind: the game begins
                        CamYaw = 0f;
                    }
                    break;

                case S.Maze:
                    LightAtBeam(); beamTarget = 1f;
                    if (bees) { bees.active = true; bees.urgency = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.95f, MoonT)); }
                    if (!said5 && stateT > 40f) { said5 = true; Say("j5"); }
                    if (hedgeLoop == null) hedgeLoop = AsthiSfx.Loop("jx_hedge_wind", p, 0.9f, false);
                    if (p.z > mazeMax.z + 0.2f)
                    {
                        Go(S.Exit); if (bees) bees.active = false;
                        AsthiSfx.PlayMusic("jm_gate", 1f);
                        doorLoop = AsthiSfx.Loop("jx_door_light", doorPos + Vector3.up * 3f, 1f, true, 10f);
                        hedgeLoop?.SetVolume(0.25f); droneLoop?.SetVolume(0f);
                        Auto(new[] { exitPos + Vector3.forward * 3f, doorPos + Vector3.back * 2.2f }, 1.15f);
                        if (world) world.lanternLevel = 1f;
                    }
                    break;

                case S.Exit:
                    beamTarget = 0.0f; redTarget = 0.0f; if (world) world.redSkyLevel = Mathf.MoveTowards(world.redSkyLevel, 0f, dt * 0.5f);
                    if (stateT > 3f && stateT - dt <= 3f) Say("j6");
                    if (light2) { light2.position = doorPos + Vector3.back * 0.5f + Vector3.up * 6.0f; l2Target = 85f; if (world) { world.light2Color = new Color(1f, 0.72f, 0.42f); world.light2Radius = 38f; } }
                    if (world)
                    {
                        world.fogColor = Color.Lerp(world.fogColor, new Color(0.006f, 0.005f, 0.005f), dt * 0.4f);
                        world.ambient = Color.Lerp(world.ambient, new Color(0.02f, 0.02f, 0.022f), dt * 0.4f);
                        world.moonVisible = Mathf.MoveTowards(world.moonVisible, 0f, dt * 0.2f);
                    }
                    if (Flat(p, doorPos) < 3.6f || (motor && motor.autoIdx >= motor.autopath.Length)) { Go(S.Door); Auto(new[] { doorPos + Vector3.forward * 2f }, 0.9f); AsthiSfx.Play2D("jx_door_enter", 1f); if (fade) fade.sharedMaterial.SetColor("_Color", new Color(1f, 0.96f, 0.86f)); }
                    break;

                case S.Door:
                    fadeTarget = 1f;
                    if (fade) fade.sharedMaterial.SetColor("_Color", Color.Lerp(new Color(1f, 0.96f, 0.86f), Color.black, Mathf.Clamp01((stateT - 5f) / 2.0f)));
                    if (stateT > 7f && curSub != "sub_och2") { curSub = "sub_och2"; subEnd = T + 6f; }
                    if (stateT > 13f) { Go(S.End); if (!preview) UnityEngine.SceneManagement.SceneManager.LoadScene(nextScene); }
                    break;

                case S.Lost:
                    LostTick(dt);
                    break;
            }
            if (world)
            {
                world.redSkyLevel = Mathf.MoveTowards(world.redSkyLevel, redTarget, dt * 0.12f);
                world.light2Intensity = Mathf.MoveTowards(world.light2Intensity, l2Target, dt * 3f);
                if (light2) world.light2 = light2;
                world.redSkyDir = (beamPos + Vector3.up * (state >= S.Ledge && state <= S.Maze ? 6f : 40f) - Eye()).normalized;
            }
            beamA = Mathf.MoveTowards(beamA, beamTarget, dt * 0.35f);
            float beamNear = Mathf.Clamp01((Flat(Eye(), beamPos) - 1.5f) / 5f);
            foreach (var r in new[] { beam, beamGround }) if (r) { r.enabled = beamA > 0.01f; if (r.enabled) r.sharedMaterial.SetFloat("_Intensity", beamA * (r == beam ? 1.6f * Mathf.Lerp(0.55f, 1f, beamNear) : 0.45f)); }
            float dg = state >= S.Exit && state < S.Lost ? Mathf.Clamp01(stateT / 4f) + (state > S.Exit ? 1f : 0f) : 0.15f;
            foreach (var r in new[] { doorGlow, doorHalo, doorFloor, doorBeyond, doorWall, doorCarpet, doorAir }) if (r) r.enabled = state >= S.Exit && state < S.Lost;   // the end is never seen from the maze
            float dgc = state >= S.Exit && state < S.Lost ? Mathf.Clamp01(stateT / 5f) + (state > S.Exit ? 1f : 0f) : 0f;
            if (doorCarpet) doorCarpet.sharedMaterial.SetFloat("_Intensity", 0.55f * Mathf.Clamp01(dgc));
            if (doorAir) doorAir.sharedMaterial.SetFloat("_Intensity", 0.09f * Mathf.Clamp01(dgc));
            foreach (var r in new[] { doorGlow, doorHalo, doorFloor, doorBeyond })
                if (r) r.sharedMaterial.SetFloat("_Intensity", Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(dg)) * (r == doorHalo ? 0.75f : r == doorFloor ? 0.6f : r == doorBeyond ? 0.8f : 1.25f));
            CameraIntent(dt, p);
            if (head && subtitlePlate)
            {
                float yaw;
                if (preview) yaw = head.transform.eulerAngles.y; else AsthiInput.HeadYaw(head, out yaw);
                var rot = Quaternion.Euler(22f, yaw, 0f);
                subtitlePlate.SetPositionAndRotation(head.transform.position + rot * Vector3.forward * 2.2f, rot);
            }
            subA = Mathf.MoveTowards(subA, curSub != null && T < subEnd ? 1f : 0f, dt * 2.5f);
            foreach (var s in subtitles) if (s.r) AsthiTextFx.Apply(s.r, s.id == curSub ? subA * 0.9f : 0f, 1f, 0.2f);
            fadeA = Mathf.MoveTowards(fadeA, fadeTarget, dt * (fadeTarget > fadeA ? 0.35f : 0.5f));
            if (fade) { fade.enabled = fadeA > 0.002f; if (fade.enabled) fade.sharedMaterial.SetFloat("_Alpha", fadeA); if (head) fade.transform.SetPositionAndRotation(head.transform.position + head.transform.forward * 0.25f, head.transform.rotation); }
        }

        // ------------------------------------------------------------------ the shrine (checkpoint cinematic, image 20)
        void BeginShrine()
        {
            if (motor) motor.canMove = false;
            Auto(new[] { shrineFront + new Vector3(0.0f, 0, -1.2f), shrineFront + new Vector3(0f, 0, 0.9f) }, 1.0f);
            Say("j1");
            planted = kneeled = false;
        }

        void ShrineTick(float dt, Vector3 p)
        {
            redTarget = 0.8f;
            if (!planted && motor && motor.autoIdx >= motor.autopath.Length)
            {
                planted = true; motor.autopilot = false; motor.Halt();
                if (staff) { var hold = staff.GetComponent<AsthiStaffHold>(); if (hold) hold.Plant(plantSpot); }
                AsthiSfx.Play("jx_staff_plant", plantSpot, 1f, 1f, true, 3f);
                AsthiSfx.Play("jx_shrine_glow", plantSpot + Vector3.up * 2f, 1f, 1f, true, 4f);
                if (light2) light2.position = plantSpot + Vector3.up * 2.25f;
                if (world) { world.light2Color = new Color(1f, 0.62f, 0.26f); world.light2Radius = 4.3f; }
                l2Target = 4.8f;
                Checkpoint = true;
                Say("j2");
                Auto(new[] { shrineFront + new Vector3(0.35f, 0, -0.85f) }, 0.7f);     // step back out between the pillars
            }
            if (planted && motor && motor.autoIdx >= motor.autopath.Length && !kneeled)
            {
                motor.autopilot = false; motor.Halt();
                var face = Quaternion.LookRotation(new Vector3(plantSpot.x - p.x, 0, plantSpot.z - p.z));
                motor.transform.rotation = Quaternion.Slerp(motor.transform.rotation, face, 1f - Mathf.Exp(-dt * 3f));
                if (Quaternion.Angle(motor.transform.rotation, face) < 6f)
                {
                    kneeled = true; stateT = 0f;
                    if (motor.animator) motor.animator.SetTrigger("Kneel");
                    AsthiSfx.Play("jx_shrine_bell", shrineFront + Vector3.up * 6f, 1f, 0.94f, true, 12f);
                    AsthiSfx.Play2D("jx_checkpoint_breath", 0.8f);
                    AsthiSfx.PlayMusic("jm_garden", 1f);                       // the score: checkpoint, gorge, reveal, descent
                    moonRestore = -MoonT;                                       // the moon rises again (eased back by moonRestore)
                    moonRestore = 0f; float was = MoonT; MoonT = 0f; moonRestore = was;
                    warned1 = warned2 = false;
                    droneLoop?.SetVolume(0f);
                }
            }
            if (kneeled && stateT > 9.0f && motor)
            {
                if (motor.animator) motor.animator.SetTrigger("Rise");
                Go(S.Gorge);
                var path = new System.Collections.Generic.List<Vector3> { shrineFront + new Vector3(0.6f, 0, 0.6f), plantSpot + new Vector3(1.0f, 0, 1.2f) };
                foreach (var g in gorge) path.Add(g);
                path.Add(ledge);
                Auto(path.ToArray(), 1.15f);
            }
        }

        string[] meadowSteps;
        void FrostSteps(bool on)
        {
            if (!motor) return;
            if (meadowSteps == null) meadowSteps = motor.stepClips;
            if (!on) { motor.stepClips = meadowSteps; return; }
            var l = new System.Collections.Generic.List<string>(); for (int i = 1; i <= 10; i++) l.Add($"jf_frost_{i:D2}");
            motor.stepClips = l.ToArray();
        }

        void LightAtBeam()
        {
            if (!light2) return;
            light2.position = beamPos + Vector3.up * 0.7f; l2Target = 12f;
            if (world) { world.light2Color = new Color(1f, 0.13f, 0.04f); world.light2Radius = 13f; }
        }

        // ------------------------------------------------------------------ the night is lost
        void LostTick(float dt)
        {
            if (stateT < dt * 1.5f)
            {
                if (motor) { motor.canMove = false; motor.autopilot = false; motor.Halt(); }
                AsthiSfx.Play("jx_lantern_gutter", motor ? motor.transform.position + Vector3.up : Vector3.zero, 1f, 1f, true, 2f);
                if (bees) bees.active = false;
                saidAgain = false;
            }
            if (world) world.lanternLevel = Mathf.MoveTowards(world.lanternLevel, 0f, dt * 0.45f);
            if (stateT > 1.8f && stateT - dt <= 1.8f) Say("l1");
            if (stateT > 2.4f) { fadeTarget = 1f; if (fade) fade.sharedMaterial.SetColor("_Color", Color.black); }
            if (stateT > 6.5f && !saidAgain)
            {
                saidAgain = true;
                MoonT = 0f; moonRestore = 0f; warned1 = warned2 = false; droneLoop?.SetVolume(0f);
                if (world) { world.lanternLevel = 1f; world.ambient = amb0; world.fogColor = fog0; }
                if (lostFrom == S.Maze && Checkpoint) { Place(mazeGate + Vector3.back * 0.2f, 0f, S.Maze); FrostSteps(true); }
                else { Place(start, 0f, S.Intro); FrostSteps(false); if (motor && motor.animator) motor.animator.Play("Kneel", 0, 0f); }
                AsthiSfx.Play2D("ov_g3", 0.9f);                                    // "Again."
                fadeTarget = 0f;
            }
        }

        void Place(Vector3 pos, float yaw, S s)
        {
            if (!motor) return;
            motor.transform.position = new Vector3(pos.x, MeadowWorld.Ground(pos.x, pos.z), pos.z);
            motor.transform.rotation = Quaternion.Euler(0, yaw, 0); motor.Halt();
            eyeInit = false;
            Go(s);
            if (s == S.Maze) { motor.canMove = true; LightAtBeam(); }
        }

        void Auto(Vector3[] path, float speed)
        {
            if (!motor) return;
            motor.canMove = false; motor.autopilot = true; motor.autopath = path; motor.autoIdx = 0; motor.autoSpeed = speed;
        }

        // ------------------------------------------------------------------ camera intent (third person; cinematic framings at the set pieces)
        void CameraIntent(float dt, Vector3 p)
        {
            Vector3 fwd = motor ? motor.transform.forward : Vector3.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            if (!preview && motor) CamYaw = motor.rigYaw;                       // snap-turn (right stick) swings the view around him
            Quaternion yawQ = Quaternion.Euler(0, CamYaw, 0);
            Quaternion follow = preview ? Quaternion.LookRotation(fwd) : yawQ;
            Vector3 eye, look; float smooth = 1.1f;
            switch (state)
            {
                case S.Intro:
                    eye = world ? world.eye : p + new Vector3(0, 1.6f, -6.5f);
                    look = p + Vector3.up * 0.5f + Vector3.forward * 3f; smooth = 0.6f;
                    if (stateT > 2.2f) eye = Vector3.Lerp(eye, p + Quaternion.LookRotation(fwd) * new Vector3(0, 2.3f, -3.9f), Mathf.SmoothStep(0, 1, (stateT - 2.2f) / 1.6f));
                    break;
                case S.Explore:
                    eye = p + follow * new Vector3(0, 2.3f, -3.9f);
                    look = p + Vector3.up * 0.9f + fwd * 2.2f; break;
                case S.Shrine:
                    eye = shrineFront + new Vector3(1.05f, 1.5f, -6.9f);
                    look = shrineFront + new Vector3(0.25f, 2.45f, 1.2f); smooth = 1.8f;
                    if (!planted) eye = Vector3.Lerp(p + Quaternion.LookRotation(fwd) * new Vector3(0, 2.3f, -3.9f), eye, Mathf.SmoothStep(0, 1, stateT / 4f));
                    break;
                case S.Gorge:
                    eye = p + Quaternion.LookRotation(fwd) * new Vector3(0, 1.9f, -2.9f);
                    look = p + Vector3.up * 1.2f + fwd * 4f; break;
                case S.Ledge:
                    float k = Mathf.SmoothStep(0, 1, stateT / 7f);
                    eye = p + new Vector3(Mathf.Lerp(0f, 1.4f, k), Mathf.Lerp(1.9f, 4.6f, k), Mathf.Lerp(-2.9f, -0.6f, k));
                    look = Vector3.Lerp(p + Vector3.up * 1.2f + Vector3.forward * 4f, beamPos + new Vector3(0, 0, 16f), k); smooth = 1.6f; break;
                case S.Descent:
                    eye = p + new Vector3(0, Mathf.Lerp(6.5f, 4.7f, Mathf.SmoothStep(0, 1, stateT / 12f)), Mathf.Lerp(-6f, -4.3f, Mathf.SmoothStep(0, 1, stateT / 12f)));
                    look = p + Vector3.up * 0.7f + Vector3.forward * 6f; smooth = 1.2f; break;
                case S.Maze:
                    eye = p + follow * new Vector3(0, 4.7f, -4.3f);                        // inside the garden, over his shoulder, above the hedges
                    look = p + Vector3.up * 0.6f + (follow * Vector3.forward) * 9f; smooth = 0.8f; break;
                case S.Exit:
                case S.Door:
                    float e = Mathf.SmoothStep(0, 1, stateT / 6f);
                    var low = new Vector3(doorPos.x, doorPos.y + 1.25f, p.z - 9.5f);
                    eye = state == S.Door ? low : Vector3.Lerp(p + new Vector3(0, 4.7f, -4.3f), low, e);
                    look = doorPos + Vector3.up * 3.6f; smooth = 1.3f; break;
                default:
                    eye = CamEye; look = CamLook; break;
            }
            float ground = MeadowWorld.Ground(eye.x, eye.z) + 1.3f;
            if (eye.y < ground) eye.y = ground;
            if (MeadowWorld.InTunnel(eye.x, eye.z, 0.6f)) eye.y = Mathf.Min(eye.y, MeadowWorld.TunnelCeiling - 0.45f);
            if (!eyeInit) { eyeS = eye; eyeVel = Vector3.zero; eyeInit = true; CamLook = look; }
            eyeS = Vector3.SmoothDamp(eyeS, eye, ref eyeVel, smooth, 7f, dt);
            CamEye = eyeS;
            CamLook = Vector3.Lerp(CamLook, look, 1f - Mathf.Exp(-dt * 1.8f));
            if (!preview && motor && motor.rig && head)
            {
                // the headset rig glides so the eye (at the player's own height) lands on the intent; leaning still works (translation only)
                motor.rig.rotation = Quaternion.Euler(0, CamYaw, 0);
                float eyeH = head.transform.position.y - motor.rig.position.y;
                motor.rig.position = CamEye - Vector3.up * eyeH;
            }
        }

        // ------------------------------------------------------------------ helpers
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        float TrailDist(Vector3 p) => Flat(p, NearestOnTrail(p));
        Vector3 NearestOnTrail(Vector3 p)
        {
            Vector3 best = p; float bd = 1e9f;
            for (int i = 0; i < trail.Length - 1; i++)
            {
                Vector3 a = trail[i], b = trail[i + 1], ab = b - a; ab.y = 0; Vector3 ap = p - a; ap.y = 0;
                float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                Vector3 q = a + ab * t; float d = Flat(p, q);
                if (d < bd) { bd = d; best = q; }
            }
            return best;
        }
        public bool InMaze(Vector3 p) => p.x > mazeMin.x && p.x < mazeMax.x && p.z > mazeMin.z && p.z < mazeMax.z;

        /// Look-dev: place him at a state (the one-take preview never uses this).
        public void Jump(S s, Vector3 pos, float yaw)
        {
            if (s >= S.Gorge)
            {
                planted = true; Checkpoint = true;
                if (staff) { var hold = staff.GetComponent<AsthiStaffHold>(); if (hold) hold.Plant(plantSpot); }
            }
            Place(pos, yaw, s);
        }
    }
}
