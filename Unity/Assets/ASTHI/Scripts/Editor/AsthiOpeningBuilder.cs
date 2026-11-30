// ASTHI — builds the Opening scene (the reference photograph as a VR dome) and logs a timeline for the faithful 2D preview.
//   Unity.exe -batchmode -projectPath <proj> -executeMethod Asthi.EditorTools.AsthiOpeningBuilder.Build -quit
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Asthi;
using B = Asthi.EditorTools.AsthiSceneBuilder;
using WB = Asthi.EditorTools.AsthiWorldBuilder;

namespace Asthi.EditorTools
{
    public static class AsthiOpeningBuilder
    {
        const string A = "Assets/ASTHI";
        const string OP = A + "/Art/Opening";
        const float AZ = 174f, EL = 98f;

        [MenuItem("ASTHI/Build/Opening Scene")]
        public static void Build()
        {
            B.ImportSettings();
            foreach (var n in new[] { "opening_plate", "opening_unlit" })
                B.Tex($"{OP}/{n}.png", 8192, true, true, TextureImporterFormat.ASTC_6x6, TextureImporterFormat.DXT1, false);
            B.Tex($"{OP}/opening_masks.png", 2048, false, true, TextureImporterFormat.ASTC_5x5, TextureImporterFormat.DXT5);
            WB.WTex("noise_rgba", false, false, true, 512);
            WB.WTex("moon_disc", true, false, false, 1024);
            WB.WTex("moon_glow", true, false, false, 1024);
            AssetDatabase.Refresh();

            var scene = B.NewScene("Opening");
            var cam = B.Rig(scene, out var rig);
            cam.farClipPlane = 400f;
            var root = new GameObject("DomeRoot").transform;

            // displaced dome from the calibrated depth field
            var bytes = File.ReadAllBytes(A + "/Resources/Data/opening_depth.bytes");
            int dw = System.BitConverter.ToInt32(bytes, 0), dh = System.BitConverter.ToInt32(bytes, 4);
            float D(float u, float v)
            {
                float x = Mathf.Clamp(u * (dw - 1), 0, dw - 1), y = Mathf.Clamp(v * (dh - 1), 0, dh - 1);
                int x0 = (int)x, y0 = (int)y, x1 = Mathf.Min(x0 + 1, dw - 1), y1 = Mathf.Min(y0 + 1, dh - 1);
                float fx = x - x0, fy = y - y0;
                float S(int xx, int yy) => System.BitConverter.ToSingle(bytes, 8 + (yy * dw + xx) * 4);
                return Mathf.Lerp(Mathf.Lerp(S(x0, y0), S(x1, y0), fx), Mathf.Lerp(S(x0, y1), S(x1, y1), fx), fy);
            }
            int NU = 208, NV = 118;
            var verts = new Vector3[NU * NV]; var uvs = new Vector2[NU * NV]; var tris = new List<int>();
            for (int j = 0; j < NV; j++)
                for (int i = 0; i < NU; i++)
                {
                    float u = i / (float)(NU - 1), v = j / (float)(NV - 1);
                    verts[j * NU + i] = Sph.Pos((u - 0.5f) * AZ, EL * 0.5f - v * EL, D(u, v));
                    uvs[j * NU + i] = new Vector2(u, 1f - v);
                }
            for (int j = 0; j < NV - 1; j++) for (int i = 0; i < NU - 1; i++) { int a = j * NU + i; tris.AddRange(new[] { a, a + 1, a + NU, a + 1, a + NU + 1, a + NU }); }
            var mesh = new Mesh { name = "OpeningDome", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uvs; mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            var mat = B.Mat("M_opening_plate", "ASTHI/OpeningPlate");
            mat.SetTexture("_Plate", AssetDatabase.LoadAssetAtPath<Texture2D>($"{OP}/opening_plate.png"));
            mat.SetTexture("_Unlit", AssetDatabase.LoadAssetAtPath<Texture2D>($"{OP}/opening_unlit.png"));
            mat.SetTexture("_Masks", AssetDatabase.LoadAssetAtPath<Texture2D>($"{OP}/opening_masks.png"));
            mat.SetTexture("_Noise", WB.WT("noise_rgba"));
            EditorUtility.SetDirty(mat);
            var domeGo = B.Obj("Dome", root);
            var dome = B.Renderer(domeGo, B.SaveMesh(mesh, "OpeningDome"), mat);

            Vector3 P(float u, float v) => Sph.Pos((u - 0.5f) * AZ, EL * 0.5f - v * EL, D(u, v) * 0.97f);
            var lantern = B.Obj("LanternPoint", root); lantern.transform.localPosition = P(0.514f, 0.623f);
            var fence = B.Obj("FencePoint", root); fence.transform.localPosition = P(0.80f, 0.62f);

            var dirGo = new GameObject("OpeningDirector");
            var od = dirGo.AddComponent<OpeningDirector>();
            od.rig = rig; od.head = cam; od.domeRoot = root; od.dome = dome; od.lanternPoint = lantern.transform; od.fencePoint = fence.transform;
            od.nextScene = "Meadow";          // "Rise." -> the pilgrim stands in the walkable meadow
            // the moon behind the fog patch the sky already holds (upper left)
            var moon = WB.Moon(cam, (0.37f - 0.5f) * AZ, EL * 0.5f - 0.245f * EL);
            moon.sceneRoot = root; moon.sizeDeg = 5.4f; moon.distance = 150f; moon.elEnd = moon.elStart;
            var discMat = moon.disc.sharedMaterial; discMat.SetColor("_Color", new Color(0.80f, 0.82f, 0.88f, 0.72f)); EditorUtility.SetDirty(discMat);
            var glowMat = moon.glow.sharedMaterial; glowMat.SetFloat("_Intensity", 0.35f); EditorUtility.SetDirty(glowMat);
            od.moon = moon;

            var plate = new GameObject("SubtitlePlate").transform;
            od.subtitlePlate = plate;
            var subs = new List<OpeningDirector.Sub>();
            foreach (var f in Directory.GetFiles(A + "/Art/Text", "sub_o*.png"))
            {
                string id = Path.GetFileNameWithoutExtension(f);
                var r = WB.TextQuad(id, plate, id, 0.00062f, B.Bone, B.BoneDim, new Color(0.9f, 0.3f, 0.1f));
                subs.Add(new OpeningDirector.Sub { id = id, r = r });
            }
            od.subtitles = subs.ToArray();
            od.hintRub = WB.TextQuad("HintRub", plate, "txt_hint_rub", 0.0009f, B.Bone, B.BoneDim, B.Ember);
            od.hintRub.transform.localPosition = new Vector3(0, -0.2f, 0);
            od.hintTrigger = WB.TextQuad("HintTrigger", plate, "txt_hint_trigger", 0.0009f, B.Bone, B.BoneDim, B.Ember);
            od.hintTrigger.transform.localPosition = new Vector3(0, -0.2f, 0);
            foreach (var hand in new[] { rig.leftHand, rig.rightHand })
                if (hand) foreach (Transform c in hand) if (c.name == "Ember") Object.DestroyImmediate(c.gameObject);   // no glowing hands here: keep it pure

            EditorSceneManager.SaveScene(scene, A + "/Scenes/Opening.unity");
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(A + "/Scenes/Title.unity", true),
                new EditorBuildSettingsScene(A + "/Scenes/Story.unity", true),
                new EditorBuildSettingsScene(A + "/Scenes/StartMenu.unity", true),
                new EditorBuildSettingsScene(A + "/Scenes/Opening.unity", true),
                new EditorBuildSettingsScene(A + "/Scenes/Meadow.unity", true),          // "Rise." -> the walkable chapter
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[ASTHI] Opening scene built.");
        }

        /// Runs the director headlessly (no rendering) and logs its timeline + audio events for the Python preview.
        public static void LogTimeline()
        {
            EditorSceneManager.OpenScene(A + "/Scenes/Opening.unity", OpenSceneMode.Single);
            var od = Object.FindObjectOfType<OpeningDirector>();
            od.preview = true; od.head = od.rig.head;
            od.moon.head = od.head;
            AsthiSfx.PreviewMode = true; AsthiSfx.ResetLog();
            AsthiHaptic.Log.Clear(); AsthiHaptic.Logging = true;
            Random.InitState(5);
            od.Begin();
            var rows = new List<string> { "t,light,flash,fade,gust,sub,state,moonpulse" };
            float dt = 1f / 24f;
            for (int i = 0; i < 24 * 150; i++)
            {
                od.Tick(dt);
                var look = od.PreviewLook();
                od.head.transform.rotation = Quaternion.LookRotation(look - od.head.transform.position);
                rows.Add($"{(i + 1) * dt:F4},{od.Light:F4},{od.FlashAmt:F4},{od.FadeAmt:F4},{od.GustAmt:F4},{od.CurrentSub ?? ""},{od.StateIndex},{od.moon.pulse:F3}");
                if (od.StateIndex == 5) break;
            }
            Directory.CreateDirectory("C:/Dev/work/preview");
            File.WriteAllLines("C:/Dev/work/preview/Opening_timeline.csv", rows);
            AsthiSfx.SaveLog("C:/Dev/work/preview/Opening_audio.log");
            File.WriteAllLines("C:/Dev/work/preview/Opening_haptics.log", AsthiHaptic.Log);
            AsthiSfx.PreviewMode = false; AsthiInput.PreviewOverride = false; AsthiHaptic.Logging = false;
            Debug.Log($"[ASTHI] opening timeline: {rows.Count - 1} frames, {AsthiSfx.Log.Count} audio events");
        }

        public static void BuildAndLog() { Build(); LogTimeline(); }
    }
}
