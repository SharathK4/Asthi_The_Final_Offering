// Look-dev renders: close checks of single assets (the robe in motion) and camera-matched comparisons against the references.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Asthi.EditorTools
{
    public static class AsthiLookDev
    {
        const string A = "Assets/ASTHI";

        static (RenderTexture, Texture2D) Targets(int w, int h) =>
            (new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 }, new Texture2D(w, h, TextureFormat.RGB24, false));

        static void Grab(Camera cam, RenderTexture rt, Texture2D tex, string path)
        {
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false); tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToJPG(93));
        }

        static Camera PrepCam(out MeadowWorld world)
        {
            world = Object.FindObjectOfType<MeadowWorld>(); world.externalClock = true;
            var cam = Object.FindObjectOfType<AsthiRig>().head;
            foreach (var tpd in cam.GetComponents<MonoBehaviour>()) if (tpd.GetType().Name.Contains("TrackedPose")) tpd.enabled = false;
            return cam;
        }

        /// Camera-matched comparisons with the references: the shrine (image 20), the maze gate (image 21), the door (image 29), the moor.
        public static void RenderMatched()
        {
            EditorSceneManager.OpenScene(A + "/Scenes/Meadow.unity", OpenSceneMode.Single);
            var cam = PrepCam(out var world);
            var motor = Object.FindObjectOfType<AsthiPilgrimMotor>(); motor.followRig = false;
            var dir = Object.FindObjectOfType<MeadowDirector>(); dir.preview = true; dir.enabled = false;
            var bees = Object.FindObjectOfType<MeadowBees>();
            motor.animator.Rebind(); motor.animator.Update(0f);
            string outDir = "C:/Dev/work/preview/Matched"; Directory.CreateDirectory(outDir);
            var amb0 = world.ambient; var fog0 = world.fogColor; float fogD0 = world.fogDensity;
            void Pose(Vector3 p, float yaw, bool walk)
            {
                motor.transform.position = new Vector3(p.x, MeadowWorld.Height(p.x, p.z), p.z); motor.transform.rotation = Quaternion.Euler(0, yaw, 0);
                motor.animator.Rebind(); motor.animator.Play(walk ? "Move" : "Move", 0, 0.3f); motor.animator.SetFloat("Speed", walk ? 1.35f : 0f);
                for (int k = 0; k < 40; k++) { motor.animator.Update(1f / 30f); if (motor.staff) motor.staff.Tick(1f / 30f); motor.lantern.Tick(1f / 30f); }
                motor.cloak.Snap(); for (int k = 0; k < 45; k++) { motor.animator.Update(1f / 30f); motor.Posture(); motor.cloak.Tick(1f / 30f); motor.lantern.Tick(1f / 30f); if (motor.staff) motor.staff.Tick(1f / 30f); }
            }
            void Shot(string name, Vector3 eye, Vector3 look, float vfov, int w, int h)
            {
                cam.fieldOfView = vfov; cam.transform.position = eye; cam.transform.rotation = Quaternion.LookRotation(look - eye);
                world.Tick(1f / 30f);
                foreach (var f in Object.FindObjectsOfType<MeadowYawFace>()) f.Face(cam.transform);
                foreach (var bb in Object.FindObjectsOfType<AsthiBillboard>()) bb.Face(cam.transform);
                var (rt, tex) = Targets(w, h); Grab(cam, rt, tex, $"{outDir}/{name}.jpg");
            }
            var beamR = GameObject.Find("RedBeam").GetComponent<Renderer>(); var beamG = GameObject.Find("RedBeamGround").GetComponent<Renderer>();
            Renderer R(string n) { var g = GameObject.Find(n); return g ? g.GetComponent<Renderer>() : null; }
            void Glow(string n, float v) { var r = R(n); if (r) { r.enabled = v > 0; r.sharedMaterial.SetFloat("_Intensity", v); } }
            // ---- the shrine (image 20): staff planted, golden light, he stands between the pillars facing it
            var hold = motor.staff; hold.Plant(dir.plantSpot);
            world.ambient = amb0 * 0.27f; world.fogColor = new Color(0.018f, 0.018f, 0.02f); world.lanternLevel = 0.06f; world.grade.z = 0f;
            world.light2 = dir.light2; dir.light2.position = dir.plantSpot + Vector3.up * 2.25f;
            world.light2Color = new Color(1f, 0.62f, 0.26f); world.light2Radius = 4.3f; world.light2Intensity = 4.8f;
            world.redSkyLevel = 0.8f; world.redSkyDir = (dir.beamPos + Vector3.up * 40f - dir.shrineFront).normalized;
            world.moonDread = 0.25f; world.moonDir = new Vector3(-0.3f, 0.25f, 0.92f);
            Glow("RedBeam", 0f); Glow("RedBeamGround", 0f);
            Pose(dir.shrineFront + new Vector3(0.9f, 0, -0.85f), -12f, false);
            Shot("shrine", dir.shrineFront + new Vector3(1.5f, 1.25f, -6.6f), dir.shrineFront + new Vector3(0.4f, 5.6f, 4f), 84f, 787, 1000);
            Shot("shrine_wide", dir.shrineFront + new Vector3(2.0f, 2.2f, -13f), dir.shrineFront + new Vector3(0f, 4.0f, 2f), 60f, 1280, 720);
            // ---- the moor at mid-night: the moon sinking toward the shrine hill, the red glow beyond
            world.light2Intensity = 0f; world.moonDread = 0.55f; world.moonRadiusDeg = 3.3f;
            float az = -24f * Mathf.Deg2Rad, el = 14f * Mathf.Deg2Rad; world.moonDir = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
            world.ambient = amb0 * 0.65f; world.fogColor = fog0 * 0.7f; world.redSkyLevel = 0.4f; world.lanternLevel = 1f;
            var mp = dir.trail[4]; Pose(mp, -30f, true);
            Shot("moor", mp + new Vector3(1.5f, 2.3f, -3.9f), mp + new Vector3(-2f, 3.2f, 8f), 60f, 1280, 720);
            world.ambient = amb0; world.fogColor = fog0;
            // ---- the maze gate (image 21): the red pillar just ahead, the maze running into the red murk
            world.light2 = dir.light2; dir.light2.position = dir.beamPos + Vector3.up * 0.9f;
            world.light2Color = new Color(1f, 0.10f, 0.03f); world.light2Radius = 15f; world.light2Intensity = 8.5f;
            world.ambient = new Color(0.075f, 0.077f, 0.085f); world.fogColor = new Color(0.034f, 0.021f, 0.024f); world.fogDensity = 0.048f; world.fogMax = 1.0f; world.lanternRadius = 6.5f; world.lanternIntensity = 18.5f; world.moonLight = 2.3f; world.moonLightRedCap = 0.3f; world.fogMax = 1.0f; world.grade.z = 0.15f; world.moonLight = 1.4f; world.moonLightRedCap = 0.12f;
            world.redSkyLevel = 0.95f; world.redSkyDir = (dir.beamPos + Vector3.up * 6f - dir.mazeGate).normalized; world.lanternLevel = 1f;
            world.light2Color = new Color(1f, 0.13f, 0.04f); world.light2Radius = 13f; world.light2Intensity = 12f;
            world.moonDread = 0.0f; world.moonDir = new Vector3(0.2f, 0.6f, 0.78f);
            Glow("RedBeam", 1.6f); Glow("RedBeamGround", 0.45f);
            foreach (var n in new[] { "DoorLight", "DoorHalo", "DoorFloor", "DoorBeyond", "DoorWall", "DoorCarpet", "DoorAir" }) { var rr = R(n); if (rr) rr.enabled = false; }
            var gp = dir.mazeGate + new Vector3(0, 0, 0.6f); Pose(gp, 0f, false);
            Shot("maze", gp + new Vector3(0, 3.35f, -2.9f), gp + new Vector3(0, 0.7f, 5f), 62f, 811, 1020);
            var mp2 = dir.mazeMin + new Vector3(dir.mazeMax.x - dir.mazeMin.x, 0, dir.mazeMax.z - dir.mazeMin.z) * 0.5f;
            var bz = bees; var path0 = bz.PathOut(bz.CellOf(dir.mazeGate + Vector3.forward)); var c0 = path0[Mathf.Min(9, path0.Count - 1)]; var c1 = path0[Mathf.Min(10, path0.Count - 1)];
            var cell = bz.Cell(c0.x, c0.y); var fw = (bz.Cell(c1.x, c1.y) - cell).normalized; Pose(cell, Mathf.Atan2(fw.x, fw.z) * Mathf.Rad2Deg, true);
            world.moonDread = 0.85f; world.moonRadiusDeg = 9f; world.moonDir = new Vector3(fw.x * 0.92f, 0.38f, fw.z * 0.92f).normalized;
            Shot("maze_inside", cell + Quaternion.LookRotation(fw) * new Vector3(0, 4.7f, -4.3f), cell + Vector3.up * 0.6f + fw * 9f, 62f, 1280, 720);
            world.fogDensity = 0.03f; Pose(dir.ledge, 0f, false);
            Shot("ledge", dir.ledge + new Vector3(1.4f, 4.6f, -0.6f), dir.beamPos + new Vector3(0, 0, 16f), 70f, 1280, 720);
            world.fogDensity = 0.042f;
            // ---- the door (image 29): the dark plain, the light
            world.light2 = dir.light2; dir.light2.position = dir.doorPos + Vector3.back * 0.5f + Vector3.up * 6.0f;
            world.light2Color = new Color(1f, 0.72f, 0.42f); world.light2Radius = 38f; world.light2Intensity = 85f; world.grade.z = 0f;
            world.fogColor = new Color(0.005f, 0.004f, 0.004f); world.ambient = new Color(0.016f, 0.015f, 0.016f); world.moonVisible = 0f; world.redSkyLevel = 0f;
            world.fogDensity = 0.03f; world.fogMax = 0.99f; world.lanternLevel = 0.22f;
            foreach (var n in new[] { "DoorLight", "DoorHalo", "DoorFloor", "DoorBeyond", "DoorWall", "DoorCarpet", "DoorAir" }) { var rr = R(n); if (rr) rr.enabled = true; }
            Glow("RedBeam", 0f); Glow("RedBeamGround", 0f);
            Glow("DoorLight", 1.25f); Glow("DoorHalo", 0.75f); Glow("DoorFloor", 0.6f); Glow("DoorBeyond", 0.8f);
            var dp = dir.doorPos + new Vector3(0, 0, -16f); Pose(dp, 0f, true);
            Shot("door", new Vector3(dir.doorPos.x, dir.doorPos.y + 1.25f, dp.z - 9.5f), dir.doorPos + Vector3.up * 3.6f, 64f, 565, 1000);
            cam.targetTexture = null; RenderTexture.active = null;
            world.fogColor = fog0; world.ambient = amb0; world.fogDensity = fogD0; world.moonVisible = 1f; world.fogMax = 0.93f; world.lanternLevel = 1f; world.moonLight = 0.55f;
            Debug.Log("[ASTHI] matched shots done");
        }

        /// Chapter I as ONE continuous take (no cuts, no teleports): the director runs every cinematic; an autopilot "player" walks the
        /// moor, gets lost once in the maze, sees the bees once. Nights are time-compressed so the moon visibly sinks within the preview.
        public static void RenderChapterTest() => RenderChapter(2f, 1280, 720, "ChapterTest");
        public static void RenderChapterFull() => RenderChapter(24f, 1920, 1080, "Chapter");
        public static void RenderChapter(float fps, int w, int h, string name)
        {
            EditorSceneManager.OpenScene(A + "/Scenes/Meadow.unity", OpenSceneMode.Single);
            var cam = PrepCam(out var world); cam.fieldOfView = 64f;
            var motor = Object.FindObjectOfType<AsthiPilgrimMotor>(); motor.followRig = false;
            var dir = Object.FindObjectOfType<MeadowDirector>(); dir.preview = true; dir.enabled = true;
            dir.exploreSeconds = 140f; dir.mazeSeconds = 300f;
            var bees = Object.FindObjectOfType<MeadowBees>();
            var facers = Object.FindObjectsOfType<MeadowYawFace>(); var boards = Object.FindObjectsOfType<AsthiBillboard>();
            motor.animator.Rebind(); motor.animator.Update(0f);
            for (int k = 0; k < 30; k++) motor.Tick(1f / 30f);
            motor.cloak.Snap(); motor.lantern.Snap();
            for (int k = 0; k < 60; k++) motor.Tick(1f / 30f);
            AsthiSfx.PreviewMode = true; AsthiSfx.ResetLog();
            dir.Begin();
            // the player's routes
            var trail = new List<Vector3>(dir.trail); trail.RemoveAt(0);
            var detour = trail[3] + new Vector3(-7f, 0, 3f);                     // drawn to a cairn off the trail, then back
            var explore = new List<Vector3> { trail[0], trail[1], trail[2], detour, trail[4], trail[5], trail[6], trail[7], trail[8], dir.shrineFront + new Vector3(0, 0, -4f) };
            var sol = bees.PathOut(bees.CellOf(dir.mazeGate + Vector3.forward * 1.0f));
            var solSet = new HashSet<Vector2Int>(sol);
            int kDead = -1; Vector2Int dead = default, dead2 = default;
            for (int k = 3; k < Mathf.Min(sol.Count - 2, 16) && kDead < 0; k++)
                foreach (var d in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
                {
                    var nb = sol[k] + d;
                    if (solSet.Contains(nb) || !bees.Open(sol[k], nb)) continue;
                    kDead = k; dead = nb; dead2 = bees.Open(nb, nb + d) ? nb + d : nb; break;
                }
            var mazeRoute = new List<Vector3>();
            for (int k = 0; k < sol.Count; k++)
            {
                mazeRoute.Add(bees.Cell(sol[k].x, sol[k].y));
                if (k == kDead) { mazeRoute.Add(bees.Cell(dead.x, dead.y)); if (dead2 != dead) mazeRoute.Add(bees.Cell(dead2.x, dead2.y)); mazeRoute.Add(bees.Cell(dead.x, dead.y)); mazeRoute.Add(bees.Cell(sol[k].x, sol[k].y)); }
            }
            mazeRoute.Add(dir.exitPos + Vector3.forward * 1.5f);
            int deadIdx = kDead >= 0 ? kDead + 3 : 6;
            Debug.Log($"[ASTHI] chapter: maze route {mazeRoute.Count} points (dead end after cell {kDead})");

            var (rt, tex) = Targets(w, h);
            string outDir = "C:/Dev/work/preview/" + name;
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            float dt = 1f / fps, t = 0f; int frame = 0; bool swarmed = false, mazeStarted = false;
            MeadowDirector.S last = dir.state; float stateClock = 0f, mazeT = 0f;
            Vector3 look = dir.CamLook;
            while (frame < 60 * 60 * 24)
            {
                t += dt; stateClock += dt;
                if (dir.state != last) { Debug.Log($"[ASTHI] chapter t={t:F1}s -> {dir.state} at {motor.transform.position}"); last = dir.state; stateClock = 0f; }
                // the player
                if (dir.state == MeadowDirector.S.Explore && !motor.autopilot)
                { motor.autopath = explore.ToArray(); motor.autoIdx = 0; motor.autopilot = true; }
                if (dir.state == MeadowDirector.S.Explore)
                {
                    float toShrine = Vector3.Distance(motor.transform.position, dir.shrineFront);
                    motor.autoSpeed = (stateClock < 7f || toShrine < 16f) ? 1.35f : 1.55f;
                    if (stateClock > 2.5f && stateClock < 6.5f) motor.autoSpeed = 0.0001f;                     // he stops, looks up: the moon
                }
                if (dir.state == MeadowDirector.S.Maze)
                {
                    mazeT += dt;
                    if (!mazeStarted || (!motor.autopilot && stateClock < dt * 1.5f)) { mazeStarted = true; motor.autopath = mazeRoute.ToArray(); motor.autoIdx = 0; motor.autopilot = true; }
                    motor.autoSpeed = motor.autoIdx < 4 ? 1.35f : motor.autoIdx < deadIdx - 1 ? 1.9f : motor.autoIdx <= deadIdx + 2 ? 1.35f : (motor.autoIdx < deadIdx + 6 ? 1.0f : 1.9f);
                    if (!swarmed && motor.autoIdx == deadIdx + 4) { swarmed = true; bees.urgency = 0.6f; bees.Swarm(); }   // lost: the golden ones, once
                }
                dir.Tick(dt);
                motor.Tick(dt);
                bees.Tick(dt, cam.transform);
                world.Tick(dt);
                // the camera: the director's intent + a living head (a VR viewer looks around a little)
                var eye = dir.CamEye; var lk = dir.CamLook;
                if (dir.state == MeadowDirector.S.Explore && stateClock > 2.5f && stateClock < 7f)
                    lk = Vector3.Lerp(lk, eye + world.moonDir * 30f, Mathf.Sin(Mathf.Clamp01((stateClock - 2.5f) / 4.5f) * Mathf.PI) * 0.85f);
                look = Vector3.Lerp(look, lk, 1f - Mathf.Exp(-dt * 3f));
                var rot = Quaternion.LookRotation(look - eye) * Quaternion.Euler(Mathf.Sin(t * 0.37f) * 1.2f, Mathf.Sin(t * 0.23f) * 2.0f, 0f);
                cam.transform.SetPositionAndRotation(eye, rot);
                foreach (var f in facers) f.Face(cam.transform);
                foreach (var bb in boards) bb.Face(cam.transform);
                Grab(cam, rt, tex, $"{outDir}/f_{frame:D5}.jpg");
                frame++;
                if (dir.state == MeadowDirector.S.End) break;
                if (dir.state == MeadowDirector.S.Lost && stateClock < dt * 1.5f) Debug.Log("[ASTHI] chapter: the night was lost in the preview (timer too short)");
                if (t > 900f) { Debug.Log("[ASTHI] chapter: safety stop"); break; }
            }
            cam.targetTexture = null; RenderTexture.active = null;
            AsthiSfx.SaveLog($"C:/Dev/work/preview/{name}_audio.log");
            AsthiSfx.PreviewMode = false;
            File.WriteAllText($"C:/Dev/work/preview/{name}_length.txt", t.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            Debug.Log($"[ASTHI] chapter preview: {frame} frames, {t:F1}s");
        }

        /// The robe in motion: rise, walk, run, stop — an orbiting close camera.
        public static void RenderRobeTest()
        {
            EditorSceneManager.OpenScene(A + "/Scenes/Meadow.unity", OpenSceneMode.Single);
            var cam = PrepCam(out var world); cam.fieldOfView = 50f;
            var motor = Object.FindObjectOfType<AsthiPilgrimMotor>(); motor.followRig = false;
            var dir = Object.FindObjectOfType<MeadowDirector>(); if (dir) dir.enabled = false;
            Vector3 p0 = motor.transform.position;
            motor.autopath = new[] { p0 + new Vector3(0, 0, 6), p0 + new Vector3(2, 0, 16), p0 + new Vector3(4, 0, 40), p0 + new Vector3(5, 0, 80) };
            motor.autopilot = false; motor.autoIdx = 0;
            motor.animator.Rebind(); motor.animator.Update(0f);
            for (int k = 0; k < 30; k++) motor.Tick(1f / 30f);
            motor.cloak.Snap(); motor.lantern.Snap();
            for (int k = 0; k < 60; k++) motor.Tick(1f / 30f);
            var (rt, tex) = Targets(1280, 720);
            string outDir = "C:/Dev/work/preview/Robe";
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            float fps = 12f, dt = 1f / fps; int n = Mathf.CeilToInt(17f * fps);
            for (int i = 0; i < n; i++)
            {
                float t = i * dt;
                if (t > 0.4f && motor.Kneeling) motor.Rise();
                motor.autopilot = t > 2.6f && t < 15f;
                motor.autoSpeed = (t > 7.5f && t < 11.5f) ? 3.5f : 1.35f;
                motor.Tick(dt);
                world.Tick(dt);
                Vector3 c = motor.transform.position + Vector3.up * 0.95f;
                float ang = 200f + t * 13f;                       // starts behind-left, sweeps round to the side and front
                Vector3 off = Quaternion.Euler(0, ang, 0) * (motor.transform.forward * 3.4f);
                Vector3 cp = c + off + Vector3.up * 0.55f;
                cp.y = Mathf.Max(cp.y, MeadowWorld.Height(cp.x, cp.z) + 0.6f);
                cam.transform.position = cp; cam.transform.rotation = Quaternion.LookRotation(c - cp);
                foreach (var bb in Object.FindObjectsOfType<AsthiBillboard>()) bb.Face(cam.transform);
                Grab(cam, rt, tex, $"{outDir}/f_{i:D5}.jpg");
            }
            cam.targetTexture = null; RenderTexture.active = null;
            Debug.Log($"[ASTHI] robe test: {n} frames");
        }
    }
}
