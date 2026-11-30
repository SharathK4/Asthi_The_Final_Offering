using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// CHAPTER I — FIND THE ESCAPE.
    /// A frost-hedge labyrinth in the dark. The lantern is the only light, golden bees race along the true path,
    /// standing still makes the maze turn against you, and the sinking moon is the only clock. Reach the door of light.
    public class MazeDirector : AsthiChapter
    {
        const int Intro = 0, Play = 1, Won = 2, Lost = 3;
        public int state;
        public MazeLayout layout = new MazeLayout();
        public Renderer[] walls;
        public BoxCollider[] wallColliders;
        public AsthiBees bees;
        public Transform door;                 // centre of the glowing doorway
        public Renderer beam, doorGlow;
        public Renderer cardMaze, cardComplete, cardLost, hintMove;
        public float duration = 240f;

        AsthiMaze maze;
        float[] rise, target;
        float stillT, beeT = 4f, cardA, hintA, shiftCount, tremble;
        int seed, tolls;
        bool saidM5, saidM6, highMusic, movedYet;
        Vector3 cardPos;
        AsthiSfx.LoopHandle amb, trembleLoop, doorHum;
        static MaterialPropertyBlock mpb;

        public override void Begin()
        {
            state = Intro; T = 0f; stateT = 0f;
            fade = 1f; fadeTarget = 0f; fadeSpeed = 0.5f;
            seed = layout.seed;
            maze = AsthiMaze.Generate(layout.w, layout.h, seed, layout.Entrance, layout.Exit);
            rise = new float[walls.Length]; target = new float[walls.Length];
            ApplyMaze(true);
            if (narrator) narrator.Load();
            pilgrim.stand = 1f; pilgrim.canMove = false; pilgrim.lanternInput = true;
            pilgrim.transform.position = layout.Center(layout.Entrance) + new Vector3(0f, 0f, -layout.cell * 1.1f);
            pilgrim.transform.rotation = Quaternion.identity;
            pilgrim.followGround = false;
            pilgrim.SnapRig();
            lantern.ignition = 1f;
            lantern.StartAudio();
            moon.duration = duration; moon.elapsed = 0f; moon.running = false;
            amb = AsthiSfx.Loop("loop_maze_amb", head ? head.transform.position : Vector3.zero, 0.7f, false);
            trembleLoop = AsthiSfx.Loop("loop_hedge_tremble", pilgrim.transform.position, 0f, true, 2f);
            doorHum = AsthiSfx.Loop("loop_door_hum", door ? door.position : Vector3.zero, 0.8f, true, 4f);
            Music("mus_maze", 0.55f);
            cardPos = Ahead(0f, 4f, 4.8f);
            narrator.Say("vo_m1"); narrator.Say("vo_m2"); narrator.Say("vo_m3"); narrator.Say("vo_m4");
            if (world)
            {
                world.fogDensity = 0.035f; world.fogColor = new Color(0.05f, 0.044f, 0.048f);
                world.beamPos = door ? door.position + Vector3.back * 1.5f : Vector3.zero; world.beamIntensity = 1.2f;
            }
        }

        void ApplyMaze(bool instant)
        {
            for (int i = 0; i < walls.Length; i++)
            {
                target[i] = layout.WallState(maze, i) ? 1f : 0f;
                if (instant) rise[i] = target[i];
            }
        }

        void Shift()
        {
            seed += 7919;
            maze = AsthiMaze.Generate(layout.w, layout.h, seed, layout.Entrance, layout.Exit);
            ApplyMaze(false);
            // never trap the pilgrim inside a rising hedge: settle them into their cell
            var cell = layout.CellOf(pilgrim.transform.position);
            Vector3 c = layout.Center(cell); c.y = pilgrim.transform.position.y;
            if (Vector3.Distance(Flat(pilgrim.transform.position), Flat(c)) > layout.cell * 0.28f) pilgrim.transform.position = Vector3.Lerp(pilgrim.transform.position, c, 0.85f);
            AsthiSfx.Play("sfx_hedge_shift", pilgrim.transform.position + Vector3.up, 1f, Random.Range(0.92f, 1.05f), true, 4f);
            AsthiHaptic.Pulse(1f, 0.55f);
            lantern.flash = 0.8f;
            shiftCount++;
            if (!saidM5) { saidM5 = true; narrator.Say("vo_m5"); }
        }

        List<Vector3> BeePath()
        {
            var from = layout.CellOf(pilgrim.transform.position);
            var cells = maze.Path(from, layout.Exit);
            var pts = new List<Vector3> { lantern.transform.position };
            for (int i = 1; i < Mathf.Min(cells.Count, 7); i++) pts.Add(layout.Center(cells[i]) + Vector3.up * 1.6f);
            return pts;
        }

        void PreviewInput()
        {
            AsthiInput.PreviewOverride = true;
            AsthiInput.PreviewLeftTrigger = 1f;
            AsthiInput.PreviewHandsValid = false;
            pilgrim.autopilot = true;
            // walk the true path, but stop once for a while so the maze turns
            bool pausing = state == Play && stateT > 24f && stateT < 31.5f;
            pilgrim.canMove = state == Play && !pausing || (state == Intro && stateT > 6f);
            if (state == Play && (pilgrim.autopath == null || pilgrim.autopath.Count == 0 || replan))
            {
                replan = false;
                var from = layout.CellOf(pilgrim.transform.position);
                pilgrim.autopath = new List<Vector3>();
                foreach (var c in maze.Path(from, layout.Exit)) pilgrim.autopath.Add(layout.Center(c));
                if (door) pilgrim.autopath.Add(door.position + Vector3.back * 0.5f);
                typeof(AsthiPilgrim).GetField("autoIdx", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(pilgrim, 0);
            }
            if (state == Intro && (pilgrim.autopath == null || pilgrim.autopath.Count == 0))
                pilgrim.autopath = new List<Vector3> { layout.Center(layout.Entrance) };
        }
        bool replan;

        protected override void Step(float dt)
        {
            if (preview) PreviewInput();
            float spd = new Vector2(pilgrim.Velocity.x, pilgrim.Velocity.z).magnitude;
            switch (state)
            {
                case Intro:
                    if (!preview && stateT > narrator.Duration("vo_m1")) pilgrim.canMove = true;
                    if (stateT > narrator.Duration("vo_m1") + narrator.Duration("vo_m2") + narrator.Duration("vo_m3") + narrator.Duration("vo_m4") + 1.4f
                        || pilgrim.transform.position.z > layout.Center(layout.Entrance).z + 0.5f)
                    {
                        SetState(ref state, Play); moon.running = true; replan = true;
                    }
                    break;
                case Play:
                    // stillness makes the labyrinth turn
                    stillT = spd < 0.25f ? stillT + dt : Mathf.Max(0f, stillT - dt * 3f);
                    tremble = Mathf.Clamp01((stillT - 3.2f) / 2.8f);
                    if (stillT > 6f) { Shift(); stillT = 0f; replan = true; }
                    // guide bees
                    beeT -= dt;
                    if (beeT <= 0f && !bees.Active) { bees.Launch(BeePath()); beeT = 11f; }
                    // moon tolls and urgency
                    int tq = Mathf.FloorToInt(moon.Progress * 4f);
                    if (tq > tolls && tq < 4)
                    {
                        tolls = tq; moon.pulse = 1.2f;
                        AsthiSfx.Play("sfx_moon_toll", head.transform.position + moon.Direction * 40f, 0.7f, 1f, true, 30f);
                        AsthiHaptic.Pulse(0.55f, 0.45f);
                    }
                    if (!highMusic && moon.Progress > 0.6f) { highMusic = true; Music("mus_maze_high", 0.6f); }
                    if (!saidM6 && moon.Progress > 0.72f) { saidM6 = true; narrator.Say("vo_m6"); }
                    if (door && Vector3.Distance(Flat(pilgrim.transform.position), Flat(door.position)) < 2.0f) Win();
                    else if (moon.Progress >= 1f) Lose();
                    break;
                case Won:
                    if (world) { world.light2Intensity = Mathf.MoveTowards(world.light2Intensity, 3f, dt); world.light2Radius = 9f; world.light2Pos = door.position + Vector3.up * 1.5f; world.light2Color = new Color(1f, 0.85f, 0.55f); }
                    pilgrim.canMove = false;
                    break;
                case Lost:
                    lantern.dimFactor = Mathf.MoveTowards(lantern.dimFactor, 0.05f, dt * 0.5f);
                    pilgrim.canMove = false;
                    break;
            }
            if (!movedYet && pilgrim.Moved > 4f) movedYet = true;

            // keep the pilgrim inside the maze bounds
            var pp = pilgrim.transform.position;
            float half = layout.w * layout.cell * 0.5f;
            pp.x = Mathf.Clamp(pp.x, layout.origin.x - half + 0.6f, layout.origin.x + half - 0.6f);
            pp.y = layout.origin.y;
            pilgrim.transform.position = pp;

            // walls rise / sink
            mpb ??= new MaterialPropertyBlock();
            for (int i = 0; i < walls.Length; i++)
            {
                float sh = tremble * 0.012f * Mathf.Sin(T * 40f + i);
                rise[i] = Mathf.MoveTowards(rise[i], target[i], dt / 1.4f);
                float r = Mathf.SmoothStep(0f, 1f, rise[i]);
                var w = walls[i];
                w.enabled = r > 0.01f;
                if (wallColliders != null && i < wallColliders.Length && wallColliders[i]) wallColliders[i].enabled = r > 0.5f;
                if (w.enabled)
                {
                    w.GetPropertyBlock(mpb); mpb.SetFloat("_Rise", Mathf.Max(0.02f, r + sh)); w.SetPropertyBlock(mpb);
                }
            }

            pilgrim.Tick(dt);
            lantern.raise = pilgrim.LanternRaise;
            lantern.Tick(dt);
            moon.Tick(dt);
            bees.Tick(dt, head);
            narrator.Tick(dt);
            if (amb != null && head) amb.SetPosition(head.transform.position);
            if (trembleLoop != null) { trembleLoop.SetPosition(pilgrim.transform.position + Vector3.up); trembleLoop.SetVolume(tremble * 0.9f); }
            AsthiHaptic.Rumble(tremble * 0.45f + lantern.Light01 * 0.02f, tremble * 0.45f + lantern.Light01 * 0.02f);

            // door, beam, cards
            if (beam) { beam.GetPropertyBlock(mpb); mpb.SetFloat("_Intensity", 1.5f + 0.3f * Mathf.Sin(T * 1.3f) + (state == Won ? 2f : 0f)); beam.SetPropertyBlock(mpb); }
            if (doorGlow) { doorGlow.GetPropertyBlock(mpb); mpb.SetFloat("_Intensity", 1.6f + 0.25f * Mathf.Sin(T * 2.1f) + (state == Won ? 3f : 0f)); doorGlow.SetPropertyBlock(mpb); }
            if (!bees.Active && world && state == Play && door)
            {
                float dd = Vector3.Distance(Flat(pilgrim.transform.position), Flat(door.position));
                world.light2Pos = door.position + Vector3.back * 1.2f + Vector3.up * 1.6f;
                world.light2Color = new Color(1f, 0.8f, 0.45f);
                world.light2Radius = 7f;
                world.light2Intensity = Mathf.Clamp01(1f - dd / 14f) * 1.6f;
            }
            if (head)
            {
                Place(cardMaze, cardPos, head.transform.position);
                Place(cardComplete, cardPos, head.transform.position);
                Place(cardLost, cardPos, head.transform.position);
                Place(hintMove, Ahead(0f, -15f, 2.6f), head.transform.position);
            }
            cardA = Mathf.Clamp01(Mathf.Min(T - 0.8f, 6.5f - T));
            AsthiTextFx.Apply(cardMaze, cardA * 0.9f, Mathf.Clamp01((T - 0.8f) / 1.8f), 0.4f);
            AsthiTextFx.Apply(cardComplete, state == Won ? Mathf.Clamp01((stateT - 1.5f) / 1.5f) * 0.95f : 0f, Mathf.Clamp01((stateT - 1.5f) / 2f), 0.5f);
            AsthiTextFx.Apply(cardLost, state == Lost ? Mathf.Clamp01((stateT - 1f) / 1.5f) * 0.9f : 0f, 1f, 0.4f);
            if ((winFadeAt > 0f && T > winFadeAt) || (loseFadeAt > 0f && T > loseFadeAt)) { fadeTarget = 1f; fadeSpeed = 0.6f; }
            hintA = Mathf.MoveTowards(hintA, (state == Intro && stateT > 5f && !movedYet) ? 1f : 0f, dt);
            AsthiTextFx.Apply(hintMove, hintA * 0.75f * (0.75f + 0.25f * Mathf.Sin(T * 2.4f)));
        }

        void Win()
        {
            SetState(ref state, Won);
            moon.running = false;
            AsthiSfx.Play("sfx_exit_light", door.position, 1f, 1f, true, 5f);
            Music("mus_complete", 0.8f);
            AsthiHaptic.Pulse(0.9f, 1.2f);
            narrator.SayNow("vo_m7");
            int score = Mathf.RoundToInt(moon.Remaining01 * 100f);
            if (!preview && score > PlayerPrefs.GetInt("asthi_best_maze", -1)) { PlayerPrefs.SetInt("asthi_best_maze", score); PlayerPrefs.Save(); }
            cardPos = Ahead(0f, 6f, 4.8f);
            LoadScene("StartMenu", 10f);
            fadeSpeed = 1f / 3f; fadeTarget = 0f;
            winFadeAt = T + 9f;
        }
        float winFadeAt = -1f;

        void Lose()
        {
            SetState(ref state, Lost);
            moon.running = false;
            AsthiSfx.Play("sfx_fail_dark", head.transform.position + Vector3.forward, 1f, 1f, false);
            MusicOff();
            AsthiHaptic.Pulse(1f, 0.8f);
            narrator.SayNow("vo_m8");
            cardPos = Ahead(0f, 6f, 4.8f);
            LoadScene("Maze", 7f);
            fadeTarget = 0f; loseFadeAt = T + 5f;
        }
        float loseFadeAt = -1f;


        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        public override Vector3 PreviewLookTarget()
        {
            Vector3 p = pilgrim.transform.position + Vector3.up * 0.8f;
            if (bees.Active) return Vector3.Lerp(p + pilgrim.transform.forward * 2f, bees.transform.position, 0f) + pilgrim.transform.forward * 2.5f;
            if (state == Play && stateT > 15f && stateT < 19f) return head.transform.position + moon.Direction * 50f;
            if (state == Won && door) return door.position + Vector3.up * 2f;
            return p + pilgrim.transform.forward * 2.5f;
        }
    }
}
