// ASTHI — builds StartMenu, Journey and Maze scenes (idempotent). Headless:
//   Unity.exe -batchmode -projectPath <proj> -executeMethod Asthi.EditorTools.AsthiWorldBuilder.BuildAll -quit
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Asthi;
using B = Asthi.EditorTools.AsthiSceneBuilder;

namespace Asthi.EditorTools
{
    public static class AsthiWorldBuilder
    {
        const string A = "Assets/ASTHI";
        const string W = A + "/Art/World";
        const string GEN = A + "/Generated";
        const string GRASS = GEN + "/Grass";

        [MenuItem("ASTHI/Build/World Scenes")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(GEN);
            Directory.CreateDirectory(GRASS);
            B.ImportSettings();
            WorldTextures();
            WhiteTex();
            AssetDatabase.Refresh();
            BuildMenu();
            BuildJourney();
            BuildMaze();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(A + "/Scenes/Title.unity", true),
                new EditorBuildSettingsScene(A + "/Scenes/Story.unity", true),
                new EditorBuildSettingsScene(A + "/Scenes/StartMenu.unity", true),
                new EditorBuildSettingsScene(A + "/Scenes/Journey.unity", true),
                new EditorBuildSettingsScene(A + "/Scenes/Maze.unity", true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[ASTHI] World scenes built.");
        }

        public static void BuildEverything()
        {
            AsthiSceneBuilder.BuildAll();
            BuildAll();
        }

        // ------------------------------------------------------------------ assets
        internal static void WTex(string name, bool srgb, bool normal, bool repeat, int max = 2048, bool mips = true)
        {
            string p = W + "/" + name + ".png";
            B.Tex(p, max, srgb, mips, normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6, normal ? TextureImporterFormat.BC5 : TextureImporterFormat.DXT5);
            var ti = (TextureImporter)AssetImporter.GetAtPath(p);
            if (ti == null) return;
            if (normal) ti.textureType = TextureImporterType.NormalMap;
            ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }

        static void WorldTextures()
        {
            WTex("hedge_albedo", true, false, true);
            WTex("hedge_normal", false, true, true);
            WTex("stone_albedo", true, false, true);
            WTex("stone_normal", false, true, true);
            WTex("noise_rgba", false, false, true, 512);
            WTex("meadow_albedo", true, false, true); WTex("meadow_normal", false, true, true);
            WTex("earth_albedo", true, false, true); WTex("earth_normal", false, true, true);
            WTex("fog_puff", false, false, false, 512);
            WTex("tree_atlas", false, false, false, 2048);
            WTex("moon_disc", true, false, false, 1024);
            WTex("moon_glow", true, false, false, 1024);
            WTex("menu_portrait", true, false, false, 4096);
        }

        static void WhiteTex()
        {
            string p = GEN + "/white.png";
            if (!File.Exists(p))
            {
                var t = new Texture2D(4, 4); var c = new Color[16]; for (int i = 0; i < 16; i++) c[i] = Color.white; t.SetPixels(c); t.Apply();
                File.WriteAllBytes(p, t.EncodeToPNG());
                AssetDatabase.ImportAsset(p);
            }
        }

        internal static Texture2D WT(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(W + "/" + n + ".png");

        // ------------------------------------------------------------------ mesh builder
        class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<Color> c = new List<Color>(); public readonly List<int> t = new List<int>();
            public void Box(Vector3 center, Vector3 size, Quaternion rot, Color col)
            {
                Vector3 h = size * 0.5f;
                Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var d in dirs)
                {
                    Vector3 u = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 s = Vector3.Cross(d, u);
                    int b = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float a = (k == 0 || k == 3) ? -1 : 1, bb = (k < 2) ? -1 : 1;
                        Vector3 p = Vector3.Scale(d + s * a + u * bb, h);
                        v.Add(center + rot * p); n.Add(rot * d); uv.Add(new Vector2(a * 0.5f + 0.5f, bb * 0.5f + 0.5f)); c.Add(col);
                    }
                    t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
                }
            }
            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
                return m;
            }
        }

        static Mesh UnitBoxBottom()
        {
            string p = GEN + "/UnitBoxBottom.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (m) return m;
            var mb = new MB(); mb.Box(new Vector3(0, 0.5f, 0), Vector3.one, Quaternion.identity, Color.black);
            m = mb.Build("UnitBoxBottom");
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static Mesh Primitive(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            var m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(go);
            return m;
        }

        // ------------------------------------------------------------------ materials
        static Material Surface(string name, string alb, string nrm, Color tint, float scale, float frost = 0f, float normalStrength = 1f)
        {
            var m = B.Mat("M_w_" + name, "ASTHI/WorldSurface");
            m.SetTexture("_MainTex", WT(alb)); m.SetTexture("_BumpMap", WT(nrm));
            m.SetColor("_Tint", tint); m.SetFloat("_Scale", scale); m.SetFloat("_Frost", frost); m.SetFloat("_NormalStrength", normalStrength);
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static Material Sprite(string name, Texture tex, Color c, float alphaMul, float intensity = 1f)
        {
            var m = B.Mat("M_sprite_" + name, "ASTHI/Sprite");
            m.SetTexture("_MainTex", tex); m.SetColor("_Color", c); m.SetFloat("_AlphaMul", alphaMul); m.SetFloat("_Intensity", intensity);
            EditorUtility.SetDirty(m); return m;
        }

        static Material BeamMat(string name, Color c, float intensity, float trail = 0f)
        {
            var m = B.Mat("M_beam_" + name, "ASTHI/Beam");
            m.SetColor("_Color", c); m.SetFloat("_Intensity", intensity); m.SetTexture("_Noise", WT("noise_rgba")); m.SetFloat("_Trail", trail);
            EditorUtility.SetDirty(m); return m;
        }

        // ------------------------------------------------------------------ shared pieces
        internal static Renderer TextQuad(string name, Transform parent, string tex, float metresPerPx, Color top, Color bottom, Color glow)
        {
            var go = B.Obj(name, parent);
            B.textSize.TryGetValue(tex, out var s);
            if (s.x == 0) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>(A + "/Art/Text/" + tex + ".png"); s = t ? new Vector2Int(t.width, t.height) : new Vector2Int(400, 100); }
            go.transform.localScale = new Vector3(s.x * metresPerPx, s.y * metresPerPx, 1f);
            var r = B.Renderer(go, B.Quad("Quad"), B.TextMat(tex, top, bottom, glow));
            r.enabled = false;
            return r;
        }

        static Renderer FadeSphere(Transform parent)
        {
            var go = B.Obj("FadeSphere", parent);
            go.transform.localScale = Vector3.one * 0.6f;
            var m = B.Mat("M_fade", "ASTHI/Text");
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(GEN + "/white.png"));
            m.SetColor("_ColorTop", Color.black); m.SetColor("_ColorBottom", Color.black); m.SetColor("_GlowColor", Color.black);
            m.renderQueue = 3500;
            EditorUtility.SetDirty(m);
            return B.Renderer(go, Primitive(PrimitiveType.Sphere), m);
        }

        static AsthiNarrator Narrator(GameObject host, Camera head)
        {
            var n = host.AddComponent<AsthiNarrator>();
            n.head = head;
            var plate = new GameObject("SubtitlePlate").transform;
            n.plate = plate;
            var subs = new List<AsthiNarrator.Subtitle>();
            foreach (var f in Directory.GetFiles(A + "/Art/Text", "sub_vo_*.png"))
            {
                string id = Path.GetFileNameWithoutExtension(f);
                var r = TextQuad(id, plate, id, 0.00062f, B.Bone, B.BoneDim, new Color(0.9f, 0.3f, 0.1f));
                subs.Add(new AsthiNarrator.Subtitle { id = id, r = r });
            }
            n.subtitles = subs.ToArray();
            return n;
        }

        static AsthiWorldLighting Lighting(Color fog, float density, Color ambient)
        {
            var go = new GameObject("WorldLighting");
            var w = go.AddComponent<AsthiWorldLighting>();
            w.fogColor = fog; w.fogDensity = density; w.ambient = ambient;
            return w;
        }

        static void Sky(Color top, Color horizon, Vector4 redDir)
        {
            var m = B.Mat("M_sky_" + Mathf.Abs(redDir.GetHashCode()), "ASTHI/Sky");
            m.SetColor("_Top", top); m.SetColor("_Horizon", horizon); m.SetTexture("_Noise", WT("noise_rgba")); m.SetVector("_RedDir", redDir);
            var go = new GameObject("Sky");
            go.transform.localScale = Vector3.one * 1500f;
            var r = B.Renderer(go, Primitive(PrimitiveType.Sphere), m);
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<FollowCamera>();
        }

        internal static AsthiMoonClock Moon(Camera head, float az, float elStart)
        {
            var go = new GameObject("Moon");
            var mc = go.AddComponent<AsthiMoonClock>();
            mc.head = head; mc.az = az; mc.elStart = elStart; mc.sizeDeg = 16f;
            var disc = B.Obj("Disc", go.transform); var glow = B.Obj("Glow", go.transform);
            glow.transform.localPosition = new Vector3(0, 0, -0.5f);
            mc.disc = B.Renderer(disc, B.Quad("Quad"), Sprite("moon_disc", WT("moon_disc"), new Color(0.9f, 0.55f, 0.45f, 1f), 1f, 0.6f));
            mc.glow = B.Renderer(glow, B.Quad("Quad"), Sprite("moon_glow", WT("moon_glow"), Color.white, 0f, 1.2f));
            return mc;
        }

        static Mesh CloakMesh()
        {
            float[,] prof = { { 0.00f, 0.40f }, { 0.07f, 0.42f }, { 0.30f, 0.385f }, { 0.60f, 0.335f }, { 0.90f, 0.295f }, { 1.15f, 0.275f }, { 1.33f, 0.255f },
                              { 1.44f, 0.205f }, { 1.52f, 0.150f }, { 1.58f, 0.160f }, { 1.66f, 0.158f }, { 1.74f, 0.125f }, { 1.80f, 0.065f }, { 1.84f, 0.0f } };
            int rings = prof.GetLength(0), seg = 30;
            var v = new List<Vector3>(); var k = new List<Vector3>(); var col = new List<Color>(); var tri = new List<int>();
            for (int i = 0; i < rings; i++)
            {
                float y = prof[i, 0], r0 = prof[i, 1];
                for (int s = 0; s <= seg; s++)
                {
                    float th = s / (float)seg * Mathf.PI * 2f;
                    float fold = y < 1.42f ? 0.07f * Mathf.Sin(th * 7f + y * 2.1f) * (1f - y / 1.5f) + 0.03f * Mathf.Sin(th * 13f + y * 5f) * (1f - y / 1.5f) : 0f;
                    float r = r0 * (1f + fold);
                    float hunch = y > 1.0f && y < 1.6f ? -0.06f * Mathf.Sin((y - 1.0f) / 0.6f * Mathf.PI) : 0f;
                    float hoodFwd = y > 1.5f ? 0.04f : 0f;
                    var p = new Vector3(Mathf.Sin(th) * r, y, Mathf.Cos(th) * r * 1.08f + hunch + hoodFwd);
                    v.Add(p);
                    // kneeling: compressed body, head bowed forward, base spread
                    float ky = y < 1.3f ? y * 0.62f : 0.806f + (y - 1.3f) * 0.75f;
                    float spread = y < 1.0f ? 1f + 0.28f * (1f - y) : 1f;
                    float bow = y > 1.25f ? (y - 1.25f) * 0.55f : 0f;
                    k.Add(new Vector3(p.x * spread, ky - bow * 0.35f, p.z * spread + bow + (y < 0.6f ? 0.05f : 0f)));
                    float hem = Mathf.Clamp01(1f - y / 1.1f);
                    col.Add(new Color(hem * hem, 0, 0, 1));
                }
            }
            for (int i = 0; i < rings - 1; i++)
                for (int s = 0; s < seg; s++)
                {
                    int a = i * (seg + 1) + s, b = a + 1, c = a + seg + 1, d = c + 1;
                    tri.AddRange(new[] { a, c, b, b, c, d });
                }
            var m = new Mesh { name = "PilgrimCloak" };
            m.SetVertices(v); m.SetUVs(1, k); m.SetColors(col); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            m.bounds = new Bounds(new Vector3(0, 0.9f, 0), new Vector3(1.6f, 2.2f, 1.6f));
            return B.SaveMesh(m, "PilgrimCloak");
        }

        static AsthiPilgrim Pilgrim(AsthiRig rig, AsthiWorldLighting world, out AsthiLanternFx lanternFx, Vector3 pos, Vector3 camOffset)
        {
            var root = new GameObject("Pilgrim");
            root.transform.position = pos;
            var cc = root.AddComponent<CharacterController>();
            cc.center = new Vector3(0, 0.9f, 0); cc.height = 1.7f; cc.radius = 0.32f; cc.stepOffset = 0.35f; cc.slopeLimit = 50f;
            var p = root.AddComponent<AsthiPilgrim>();
            p.rig = rig.transform; p.head = rig.head; p.cc = cc; p.camOffset = camOffset;
            var body = B.Obj("Body", root.transform);
            p.body = body.transform;
            var cm = B.Mat("M_cloak", "ASTHI/Cloak");
            p.cloak = B.Renderer(B.Obj("Cloak", body.transform), CloakMesh(), cm);

            var wood = Surface("wood", "stone_albedo", "stone_normal", new Color(0.30f, 0.20f, 0.13f), 0.6f, 0f, 0.6f);
            var staff = B.Obj("Staff", body.transform);
            var smb = new MB();
            smb.Box(new Vector3(0, 1.15f, 0), new Vector3(0.035f, 2.3f, 0.035f), Quaternion.identity, Color.black);
            smb.Box(new Vector3(0, 1.80f, 0), new Vector3(0.48f, 0.03f, 0.03f), Quaternion.identity, Color.black);
            B.Renderer(staff, B.SaveMesh(smb.Build("Staff"), "Staff"), wood);
            p.staff = staff.transform;

            var lan = B.Obj("Lantern", body.transform);
            lanternFx = lan.AddComponent<AsthiLanternFx>();
            lanternFx.world = world;
            var brass = Surface("brass", "stone_albedo", "stone_normal", new Color(0.35f, 0.22f, 0.10f), 0.3f, 0f, 0.4f);
            var lmb = new MB();
            lmb.Box(new Vector3(0, 0.00f, 0), new Vector3(0.12f, 0.02f, 0.12f), Quaternion.identity, Color.black);
            lmb.Box(new Vector3(0, 0.17f, 0), new Vector3(0.10f, 0.02f, 0.10f), Quaternion.identity, Color.black);
            foreach (var c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                lmb.Box(new Vector3(c.x * 0.05f, 0.085f, c.y * 0.05f), new Vector3(0.012f, 0.17f, 0.012f), Quaternion.identity, Color.black);
            lmb.Box(new Vector3(0, 0.22f, 0), new Vector3(0.012f, 0.08f, 0.012f), Quaternion.identity, Color.black);
            B.Renderer(B.Obj("Cage", lan.transform), B.SaveMesh(lmb.Build("LanternCage"), "LanternCage"), brass);
            var core = B.Obj("Core", lan.transform); core.transform.localPosition = new Vector3(0, 0.085f, 0); core.transform.localScale = Vector3.one * 0.16f;
            lanternFx.core = B.Renderer(core, B.Quad("Quad"), B.HaloMat("lantern_core", new Color(1f, 0.55f, 0.2f), 2.5f, 2.5f));
            core.AddComponent<AsthiBillboard>();
            var glow = B.Obj("Glow", lan.transform); glow.transform.localPosition = new Vector3(0, 0.085f, 0);
            lanternFx.glow = B.Renderer(glow, B.Quad("Quad"), B.HaloMat("lantern_glow", new Color(1f, 0.25f, 0.06f), 2.2f, 0f));
            glow.AddComponent<AsthiBillboard>();
            var em = B.Particles("Embers", lan.transform, B.ParticleMat("lantern_ember", new Color(1f, 0.45f, 0.15f), 2.0f), 120,
                new Vector2(1.2f, 2.6f), new Vector2(0.006f, 0.016f), new Vector2(0.1f, 0.35f), new Color(1f, 0.6f, 0.2f, 1f), new Color(1f, 0.25f, 0.05f, 1f),
                -0.08f, 0.3f, ParticleSystemShapeType.Sphere, Vector3.one * 0.06f, 4f);
            em.transform.localPosition = new Vector3(0, 0.1f, 0);
            lanternFx.embers = em;
            p.lantern = lan.transform;
            world.lantern = lan.transform;
            world.player = root.transform;
            return p;
        }

        static ParticleSystem Sparks(string name, float size, float speed)
        {
            var ps = B.Particles(name, null, B.ParticleMat("spark_" + name, new Color(1f, 0.62f, 0.25f), 3.2f), 300,
                new Vector2(0.25f, 0.8f), new Vector2(size * 0.5f, size), new Vector2(speed * 0.4f, speed), new Color(1f, 0.9f, 0.6f, 1f), new Color(1f, 0.35f, 0.08f, 1f),
                0.6f, 0.2f, ParticleSystemShapeType.Sphere, Vector3.one * 0.03f, 0f);
            var main = ps.main; main.loop = true;
            return ps;
        }

        static void TreeRing(string name, System.Func<Vector2, bool> allow, System.Func<float, float, float> height, int count, Vector2 rMinMax, Vector2 center, int seed)
        {
            var rnd = new System.Random(seed);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var n = new List<Vector3>();
            int placed = 0, tries = 0;
            while (placed < count && tries++ < count * 30)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = Mathf.Lerp(rMinMax.x, rMinMax.y, Mathf.Sqrt((float)rnd.NextDouble()));
                var xz = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (!allow(xz)) continue;
                float h = 7f + (float)rnd.NextDouble() * 8f, w = h * 0.48f;
                float y = height(xz.x, xz.y) - 0.3f;
                int k = rnd.Next(3);
                float yaw = (float)rnd.NextDouble() * 180f;
                for (int q = 0; q < 2; q++)
                {
                    var dir = Quaternion.Euler(0, yaw + q * 90f, 0) * Vector3.right;
                    int b = v.Count;
                    var basePos = new Vector3(xz.x, y, xz.y);
                    v.Add(basePos - dir * w * 0.5f); v.Add(basePos + dir * w * 0.5f); v.Add(basePos + dir * w * 0.5f + Vector3.up * h); v.Add(basePos - dir * w * 0.5f + Vector3.up * h);
                    uv.Add(new Vector2(k / 3f, 0)); uv.Add(new Vector2((k + 1) / 3f, 0)); uv.Add(new Vector2((k + 1) / 3f, 1)); uv.Add(new Vector2(k / 3f, 1));
                    for (int j = 0; j < 4; j++) n.Add(Vector3.up);
                    t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
                }
                placed++;
            }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            var mat = B.Mat("M_trees", "ASTHI/TreeCard");
            mat.SetTexture("_MainTex", WT("tree_atlas")); mat.SetColor("_Color", new Color(0.022f, 0.026f, 0.024f)); mat.SetFloat("_Cutoff", 0.45f);
            B.Renderer(new GameObject(name), B.SaveMesh(m, name), mat);
        }

        static void MistCards(int count, System.Func<System.Random, Vector3> place, int seed, Color c)
        {
            var rnd = new System.Random(seed);
            var mat = B.Mat("M_mist", "ASTHI/Mist");
            mat.SetTexture("_MainTex", WT("fog_puff")); mat.SetColor("_Color", c); mat.SetFloat("_NearFade", 2.5f);
            var root = new GameObject("Mist");
            for (int i = 0; i < count; i++)
            {
                var go = B.Obj("mist" + i, root.transform);
                go.transform.position = place(rnd);
                float s = 6f + (float)rnd.NextDouble() * 9f;
                go.transform.localScale = new Vector3(s * 1.6f, s * 0.7f, 1f);
                B.Renderer(go, B.Quad("Quad"), mat);
                go.AddComponent<AsthiBillboard>();
            }
        }

        // grass: blades baked into chunk meshes
        static void Grass(string prefix, Vector2 min, Vector2 max, float chunk, System.Func<float, float, float> density, System.Func<float, float, float> height,
                          System.Func<float, float, System.Random, float> bladeH, System.Func<float, float, float> flowerChance, int seed, Material mat, Transform parent)
        {
            var rnd = new System.Random(seed);
            int total = 0;
            foreach (var f in Directory.GetFiles(GRASS, prefix + "*.asset")) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
            for (float cx = min.x; cx < max.x; cx += chunk)
                for (float cz = min.y; cz < max.y; cz += chunk)
                {
                    var v = new List<Vector3>(); var n = new List<Vector3>(); var col = new List<Color>(); var tri = new List<int>();
                    var center = new Vector3(cx + chunk * 0.5f, height(cx + chunk * 0.5f, cz + chunk * 0.5f), cz + chunk * 0.5f);
                    float dMax = 0f;
                    for (int s = 0; s < 9; s++) dMax = Mathf.Max(dMax, density(cx + (s % 3) * chunk * 0.5f, cz + (s / 3) * chunk * 0.5f));
                    int tries = Mathf.RoundToInt(dMax * chunk * chunk);
                    for (int i = 0; i < tries && v.Count < 64000; i++)
                    {
                        float x = cx + (float)rnd.NextDouble() * chunk, z = cz + (float)rnd.NextDouble() * chunk;
                        float d = density(x, z);
                        if (rnd.NextDouble() * dMax > d) continue;
                        float h = bladeH(x, z, rnd);
                        if (h <= 0.02f) continue;
                        float w = 0.010f + (float)rnd.NextDouble() * 0.014f;
                        float yaw = (float)rnd.NextDouble() * Mathf.PI * 2f;
                        Vector3 side = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
                        Vector3 lean = new Vector3(-side.z, 0, side.x) * (0.15f + (float)rnd.NextDouble() * 0.45f) + new Vector3((float)rnd.NextDouble() - 0.5f, 0, (float)rnd.NextDouble() - 0.5f) * 0.2f;
                        Vector3 root = new Vector3(x, height(x, z) - 0.03f, z) - center;
                        Vector3 nrm = Vector3.Cross(side, Vector3.up + lean * 0.5f).normalized;
                        float g = (float)rnd.NextDouble();
                        float flower = rnd.NextDouble() < flowerChance(x, z) ? 1f : 0f;
                        float ao = 0.55f + 0.45f * (float)rnd.NextDouble();
                        int b = v.Count;
                        v.Add(root - side * w * 0.5f); v.Add(root + side * w * 0.5f);
                        Vector3 mid = root + Vector3.up * h * 0.55f + lean * h * 0.25f;
                        v.Add(mid - side * w * 0.36f); v.Add(mid + side * w * 0.36f);
                        v.Add(root + Vector3.up * h * (1f - lean.magnitude * 0.15f) + lean * h * 0.75f);
                        for (int k = 0; k < 5; k++) n.Add(nrm);
                        col.Add(new Color(0f, g, flower, ao)); col.Add(new Color(0f, g, flower, ao));
                        col.Add(new Color(0.55f, g, flower, ao)); col.Add(new Color(0.55f, g, flower, ao)); col.Add(new Color(1f, g, flower, ao));
                        tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3, b + 2, b + 4, b + 3 });
                    }
                    if (v.Count == 0) continue;
                    total += v.Count / 5;
                    var m = new Mesh { name = $"{prefix}_{cx}_{cz}" };
                    m.SetVertices(v); m.SetNormals(n); m.SetColors(col); m.SetTriangles(tri, 0); m.RecalculateBounds();
                    var bnd = m.bounds; bnd.Expand(new Vector3(1.2f, 0.6f, 1.2f)); m.bounds = bnd;
                    string path = $"{GRASS}/{prefix}_{(int)cx}_{(int)cz}.asset";
                    AssetDatabase.CreateAsset(m, path);
                    var go = B.Obj(m.name, parent); go.transform.position = center;
                    var r = B.Renderer(go, m, mat);
                }
            Debug.Log($"[ASTHI] {prefix}: {total} grass blades");
        }

        static Material GrassMat(string name, Color root, Color blade, Color tip, float wind)
        {
            var m = B.Mat("M_grass_" + name, "ASTHI/Grass");
            m.SetColor("_Root", root); m.SetColor("_Blade", blade); m.SetColor("_Tip", tip); m.SetFloat("_WindStrength", wind);
            m.SetColor("_Flower", new Color(1f, 0.5f, 0.15f));
            EditorUtility.SetDirty(m); return m;
        }

        static Mesh TerrainMesh(string name, Vector2 min, Vector2 max, float step, System.Func<float, float, float> h, System.Func<float, float, float> mask)
        {
            int nx = Mathf.CeilToInt((max.x - min.x) / step) + 1, nz = Mathf.CeilToInt((max.y - min.y) / step) + 1;
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = min.x + i * step, z = min.y + j * step;
                    v.Add(new Vector3(x, h(x, z), z)); c.Add(new Color(mask(x, z), 0, 0, 1));
                }
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, d = a + nx, e = d + 1;
                    t.AddRange(new[] { a, d, b, b, d, e });
                }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return B.SaveMesh(m, name);
        }

        static void Pillar(MB mb, Vector3 basePos, float height, float width)
        {
            mb.Box(basePos + new Vector3(0, 0.15f, 0), new Vector3(width * 1.3f, 0.3f, width * 1.3f), Quaternion.identity, Color.black);
            mb.Box(basePos + new Vector3(0, 0.42f, 0), new Vector3(width * 1.12f, 0.24f, width * 1.12f), Quaternion.identity, Color.black);
            mb.Box(basePos + new Vector3(0, height * 0.5f + 0.2f, 0), new Vector3(width, height - 0.8f, width), Quaternion.identity, Color.black);
            for (int k = 1; k < 4; k++)
                mb.Box(basePos + new Vector3(0, 0.55f + k * (height - 1.1f) / 4f, 0), new Vector3(width * 1.06f, 0.09f, width * 1.06f), Quaternion.identity, Color.black);
            mb.Box(basePos + new Vector3(0, height - 0.32f, 0), new Vector3(width * 1.18f, 0.2f, width * 1.18f), Quaternion.identity, Color.black);
            mb.Box(basePos + new Vector3(0, height - 0.12f, 0), new Vector3(width * 1.35f, 0.24f, width * 1.35f), Quaternion.identity, Color.black);
        }

        static Mesh Mound(string name, Vector3 c, Vector3 radii, float corridorHalf, System.Func<float, float, float> ground)
        {
            int nx = 48, nz = 32;
            var v = new List<Vector3>(); var t = new List<int>(); var col = new List<Color>();
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float u = i / (float)(nx - 1) * 2f - 1f, w = j / (float)(nz - 1) * 2f - 1f;
                    float x = c.x + u * radii.x, z = c.z + w * radii.z;
                    float e = Mathf.Clamp01(1f - (u * u + w * w));
                    float bump = Mathf.Sin(x * 1.3f) * Mathf.Cos(z * 1.1f) * 0.25f + Mathf.Sin(x * 3.1f + z * 2.3f) * 0.08f;
                    float y = Mathf.Max(ground(x, z) - 0.4f, c.y + Mathf.Sqrt(e) * radii.y + bump * e);
                    if (Mathf.Abs(x) < corridorHalf) y = Mathf.Min(y, ground(x, z) - 0.5f);
                    v.Add(new Vector3(x, y, z)); col.Add(Color.black);
                }
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, d = a + nx, e2 = d + 1;
                    t.AddRange(new[] { a, d, b, b, d, e2 });
                }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(col); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return B.SaveMesh(m, name);
        }

        static readonly Dictionary<string, Mesh> hedgeCache = new Dictionary<string, Mesh>();
        /// Leafy hedge block: subdivided box, rounded top edges, lumpy surface. Pivot at the bottom centre.
        static Mesh HedgeMesh(Vector3 size, int variant)
        {
            string key = $"Hedge_{size.x:F2}_{size.y:F2}_{size.z:F2}_{variant}";
            if (hedgeCache.TryGetValue(key, out var cached) && cached) return cached;
            var v = new List<Vector3>(); var t = new List<int>(); var c = new List<Color>();
            Vector3 h = new Vector3(size.x * 0.5f, size.y, size.z * 0.5f);
            float seed = variant * 17.3f;
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                Vector3 u = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(d, u);
                float lu = Mathf.Abs(Vector3.Dot(u, size)), lw = Mathf.Abs(Vector3.Dot(w, size));
                int nu = Mathf.Max(2, Mathf.CeilToInt(lu / 0.28f)), nw = Mathf.Max(2, Mathf.CeilToInt(lw / 0.28f));
                int b = v.Count;
                for (int j = 0; j <= nw; j++)
                    for (int i = 0; i <= nu; i++)
                    {
                        float a = i / (float)nu * 2f - 1f, bb = j / (float)nw * 2f - 1f;
                        Vector3 q = d + u * a + w * bb;
                        Vector3 p = new Vector3(q.x * h.x, (q.y * 0.5f + 0.5f) * h.y, q.z * h.z);
                        float topness = Mathf.Clamp01((p.y - (h.y - 0.45f)) / 0.45f);
                        float edgeX = Mathf.Clamp01((Mathf.Abs(p.x) - (h.x - 0.4f)) / 0.4f), edgeZ = Mathf.Clamp01((Mathf.Abs(p.z) - (h.z - 0.4f)) / 0.4f);
                        float edge = Mathf.Max(edgeX, edgeZ);
                        p.y -= topness * edge * edge * 0.32f;
                        p.x -= Mathf.Sign(p.x) * topness * topness * edgeX * 0.18f;
                        p.z -= Mathf.Sign(p.z) * topness * topness * edgeZ * 0.18f;
                        Vector3 n = new Vector3(Mathf.Abs(p.x) > h.x - 0.05f ? Mathf.Sign(p.x) : 0, p.y > h.y - 0.4f ? 1 : 0, Mathf.Abs(p.z) > h.z - 0.05f ? Mathf.Sign(p.z) : 0);
                        n = n == Vector3.zero ? d : n.normalized;
                        float lump = (Mathf.PerlinNoise(p.x * 2.3f + p.z * 0.7f + seed, p.y * 2.3f + seed) - 0.5f) * 0.09f
                                   + (Mathf.PerlinNoise(p.x * 6.1f + seed, p.z * 6.1f + p.y * 3.3f) - 0.5f) * 0.05f;
                        p += n * lump * Mathf.Clamp01(p.y / 0.3f);
                        v.Add(p); c.Add(Color.black);
                    }
                for (int j = 0; j < nw; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int a0 = b + j * (nu + 1) + i, a1 = a0 + 1, a2 = a0 + nu + 1, a3 = a2 + 1;
                        t.AddRange(new[] { a0, a2, a1, a1, a2, a3 });
                    }
            }
            var m = new Mesh { name = key };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            m = B.SaveMesh(m, key);
            hedgeCache[key] = m;
            return m;
        }

        static Mesh MazeStatic(string name, MazeLayout L, AsthiMaze maze, bool boundary)
        {
            var mb = new MB();
            for (int i = 0; i < L.WallCount; i++)
            {
                if (!L.WallState(maze, i)) continue;
                L.WallPose(i, out var pos, out var size);
                mb.Box(pos + Vector3.up * size.y * 0.5f, size, Quaternion.identity, Color.black);
            }
            if (boundary) BoundaryBoxes(L, (p, s) => mb.Box(p + Vector3.up * s.y * 0.5f, s, Quaternion.identity, Color.black));
            return B.SaveMesh(mb.Build(name), name);
        }

        static void BoundaryBoxes(MazeLayout L, System.Action<Vector3, Vector3> add)
        {
            for (int x = 0; x < L.w; x++)
            {
                var s = L.Center(new Vector2Int(x, 0)) + new Vector3(0, 0, -L.cell * 0.5f);
                if (x != L.Entrance.x) add(s, new Vector3(L.cell + L.thick, L.height, L.thick));
                var nn = L.Center(new Vector2Int(x, L.h - 1)) + new Vector3(0, 0, L.cell * 0.5f);
                if (x != L.Exit.x) add(nn, new Vector3(L.cell + L.thick, L.height, L.thick));
            }
            for (int y = 0; y < L.h; y++)
            {
                add(L.Center(new Vector2Int(0, y)) + new Vector3(-L.cell * 0.5f, 0, 0), new Vector3(L.thick, L.height, L.cell + L.thick));
                add(L.Center(new Vector2Int(L.w - 1, y)) + new Vector3(L.cell * 0.5f, 0, 0), new Vector3(L.thick, L.height, L.cell + L.thick));
            }
        }

        static void DoorOfLight(MazeLayout L, out Transform door, out Renderer glow, out Renderer beam, Material stone)
        {
            var exitC = L.Center(L.Exit) + new Vector3(0, 0, L.cell * 0.5f + 3.2f);
            var root = new GameObject("DoorOfLight");
            root.transform.position = exitC;
            var mb = new MB();
            float ow = 2.2f, oh = 4.6f, wallW = 11f, wallH = 9f, th = 1.2f;
            mb.Box(new Vector3(-(ow / 2 + (wallW - ow) / 4), wallH / 2, 0), new Vector3((wallW - ow) / 2, wallH, th), Quaternion.identity, Color.black);
            mb.Box(new Vector3((ow / 2 + (wallW - ow) / 4), wallH / 2, 0), new Vector3((wallW - ow) / 2, wallH, th), Quaternion.identity, Color.black);
            mb.Box(new Vector3(0, oh + (wallH - oh) / 2, 0), new Vector3(ow, wallH - oh, th), Quaternion.identity, Color.black);
            B.Renderer(B.Obj("Monolith", root.transform), B.SaveMesh(mb.Build("Monolith"), "Monolith"), stone);
            var g = B.Obj("Opening", root.transform); g.transform.localPosition = new Vector3(0, oh / 2, 0.2f);
            g.transform.localScale = new Vector3(ow, oh, 1f); g.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            glow = B.Renderer(g, B.Quad("Quad"), Sprite("door", AssetDatabase.LoadAssetAtPath<Texture2D>(GEN + "/white.png"), new Color(1f, 0.86f, 0.55f), 0f, 1.6f));
            var halo = B.Obj("DoorHalo", root.transform); halo.transform.localPosition = new Vector3(0, oh * 0.5f, -0.6f); halo.transform.localScale = new Vector3(ow * 4f, oh * 2.2f, 1f);
            var hr = B.Renderer(halo, B.Quad("Quad"), B.HaloMat("door", new Color(1f, 0.72f, 0.35f), 1.8f, 0.2f)); hr.sharedMaterial.SetFloat("_Intensity", 0.8f);
            halo.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            var b = B.Obj("RedBeam", root.transform); b.transform.localPosition = new Vector3(0, 30f, -1.6f); b.transform.localScale = new Vector3(0.9f, 30f, 0.9f);
            beam = B.Renderer(b, Primitive(PrimitiveType.Cylinder), BeamMat("red", new Color(1f, 0.1f, 0.04f), 1.6f));
            var d = B.Obj("DoorPoint", root.transform); d.transform.localPosition = new Vector3(0, 0, -0.4f);
            door = d.transform;
        }

        static Renderer[] Bees(Transform parent, out ParticleSystem trail)
        {
            var mat = B.HaloMat("bee", new Color(1f, 0.78f, 0.28f), 2.4f, 2.0f);
            var list = new List<Renderer>();
            for (int i = 0; i < 7; i++)
            {
                var go = B.Obj("Bee" + i, parent); go.transform.localScale = Vector3.one * 0.13f;
                var r = B.Renderer(go, B.Quad("Quad"), mat); r.enabled = false; list.Add(r);
            }
            trail = B.Particles("BeeTrail", parent, B.ParticleMat("beetrail", new Color(1f, 0.7f, 0.25f), 1.8f), 600,
                new Vector2(0.4f, 0.5f), new Vector2(0.04f, 0.05f), Vector2.zero, Color.white, Color.white, 0f, 0f, ParticleSystemShapeType.Sphere, Vector3.one * 0.01f, 0f);
            return list.ToArray();
        }

        static Scene Scene(string name)
        {
            var s = B.NewScene(name);
            return s;
        }

        // ------------------------------------------------------------------ START MENU
        static void BuildMenu()
        {
            var scene = Scene("StartMenu");
            var cam = B.Rig(scene, out var rig);
            cam.farClipPlane = 120f;
            var dir = new GameObject("MenuDirector").AddComponent<MenuDirector>();
            dir.rig = rig; dir.head = cam;

            // portrait as a gently displaced relief (head-motion parallax)
            var bytes = File.ReadAllBytes(A + "/Resources/Data/menu_depth.bytes");
            int dw = System.BitConverter.ToInt32(bytes, 0), dh = System.BitConverter.ToInt32(bytes, 4);
            float D(float u, float v)
            {
                int x = Mathf.Clamp(Mathf.RoundToInt(u * (dw - 1)), 0, dw - 1), y = Mathf.Clamp(Mathf.RoundToInt((1f - v) * (dh - 1)), 0, dh - 1);
                return System.BitConverter.ToSingle(bytes, 8 + (y * dw + x) * 4);
            }
            float ph = 2.75f, pw = ph * 2048f / 3638f;
            int nu = 64, nv = 112;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    float u = i / (float)(nu - 1), v = j / (float)(nv - 1);
                    verts.Add(new Vector3((u - 0.5f) * pw, (v - 0.5f) * ph, -D(u, v) * 0.32f)); uvs.Add(new Vector2(u, v));
                }
            for (int j = 0; j < nv - 1; j++) for (int i = 0; i < nu - 1; i++) { int a = j * nu + i; tris.AddRange(new[] { a, a + nu, a + 1, a + 1, a + nu, a + nu + 1 }); }
            var pm = new Mesh { name = "MenuPortrait" }; pm.SetVertices(verts); pm.SetUVs(0, uvs); pm.SetTriangles(tris, 0); pm.RecalculateBounds();
            var pmat = B.Mat("M_menu_portrait", "ASTHI/RevealPanel");
            pmat.SetTexture("_MainTex", WT("menu_portrait")); pmat.SetTexture("_RevealTex", AssetDatabase.LoadAssetAtPath<Texture2D>(GEN + "/white.png"));
            pmat.SetFloat("_RevealT", 16f); pmat.SetVector("_EdgeFade", new Vector4(0.08f, 0.05f, 0, 0)); pmat.SetFloat("_RedGlow", 0.25f);
            pmat.SetColor("_SpotColor0", new Color(1f, 0.85f, 0.7f));
            var pgo = new GameObject("Portrait");
            var pdir = Sph.Dir(17f, 0.5f);
            pgo.transform.position = pdir * 3.4f; pgo.transform.rotation = Quaternion.LookRotation(pdir);
            dir.portrait = B.Renderer(pgo, B.SaveMesh(pm, "MenuPortrait"), pmat);

            float az = -19f, d = 3.4f;
            Renderer Item(string name, string tex, float el, float angH, Color top, Color bottom, Color glow)
            {
                var r = B.Facing(name, null, B.TextMat(tex, top, bottom, glow), az, el, d, angH, B.Aspect(tex));
                r.enabled = false; return r;
            }
            dir.title = Item("Title", "txt_menu_title", 15f, 3.6f, B.Gold, B.Bronze, B.Ember);
            dir.items = new[]
            {
                Item("Start", "txt_menu_start", 7f, 2.0f, B.Bone, B.BoneDim, B.Crimson),
                Item("Story", "txt_menu_story", 2.2f, 2.0f, B.Bone, B.BoneDim, B.Crimson),
                Item("Best", "txt_menu_best", -2.6f, 2.0f, B.Bone, B.BoneDim, B.Crimson),
                Item("Quit", "txt_menu_quit", -7.4f, 2.0f, B.Bone, B.BoneDim, B.Crimson),
            };
            dir.underline = Item("Underline", "txt_underline", 5f, 0.8f, B.Crimson, new Color(0.6f, 0.03f, 0.02f), B.Crimson);
            dir.bestLabel = Item("BestLabel", "txt_best_label", -16.5f, 1.6f, B.Bone, B.BoneDim, B.Ember);
            dir.bestNone = Item("BestNone", "txt_menu_none", -13f, 1.6f, B.Bone, B.BoneDim, B.Ember);
            var digits = new List<Renderer>();
            for (int i = 0; i < 4; i++)
            {
                string tex = i == 3 ? "txt_digit_pct" : "txt_digit_0";
                var r = B.Facing("Digit" + i, null, B.TextMat(tex, B.Gold, B.Bronze, B.Ember), az - 2.4f + i * 1.6f, -12.6f, d, 2.8f, B.Aspect(tex));
                r.enabled = false; digits.Add(r);
            }
            dir.bestDigits = digits.ToArray();
            dir.digitTex = Enumerable.Range(0, 10).Select(i => AssetDatabase.LoadAssetAtPath<Texture2D>(A + "/Art/Text/txt_digit_" + i + ".png")).ToArray();

            var lr = new GameObject("Pointer").AddComponent<LineRenderer>();
            lr.positionCount = 2; lr.widthMultiplier = 0.004f; lr.useWorldSpace = true;
            lr.sharedMaterial = BeamMat("pointer", new Color(1f, 0.55f, 0.35f), 1.2f, 1f);
            lr.enabled = false;
            dir.pointer = lr;
            var dust = B.Particles("Dust", null, B.ParticleMat("menu_dust", new Color(1f, 0.5f, 0.3f), 0.8f), 120,
                new Vector2(8f, 14f), new Vector2(0.006f, 0.014f), new Vector2(0.01f, 0.04f), new Color(1f, 0.6f, 0.4f, 0.6f), new Color(1f, 0.2f, 0.1f, 0.4f),
                -0.002f, 0.1f, ParticleSystemShapeType.Box, new Vector3(4f, 3f, 2f), 4f);
            dust.transform.position = pdir * 2.8f;
            dir.fadeSphere = FadeSphere(null);
            EditorSceneManager.SaveScene(scene, A + "/Scenes/StartMenu.unity");
        }

        // ------------------------------------------------------------------ JOURNEY
        static void BuildJourney()
        {
            var scene = Scene("Journey");
            var cam = B.Rig(scene, out var rig);
            cam.farClipPlane = 900f;
            var world = Lighting(new Color(0.165f, 0.17f, 0.175f), 0.045f, new Color(0.07f, 0.075f, 0.08f));
            world.fogHeightFalloff = 0.10f; world.fogBase = 1.0f; world.fogNearClear = 2.5f; world.fogMax = 0.93f;
            Sky(new Color(0.06f, 0.065f, 0.07f), new Color(0.19f, 0.195f, 0.2f), new Vector4(0.45f, 0.18f, 1f, 0f));

            System.Func<float, float, float> H = AsthiTerrain.Height;
            var ground = Surface("ground", "meadow_albedo", "meadow_normal", new Color(0.95f, 0.95f, 0.92f), 1.1f, 0.10f, 0.8f);
            ground.SetFloat("_GroundMask", 1f); ground.SetColor("_PathColor", new Color(0.11f, 0.095f, 0.08f));
            var terr = TerrainMesh("JourneyTerrain", new Vector2(-70, -45), new Vector2(70, 150), 1.0f, H, (x, z) => 1f - Mathf.Clamp01((AsthiTerrain.PathDist(x, z) - 0.55f) / 0.5f));
            B.Renderer(new GameObject("Terrain"), terr, ground);

            // meadow
            var gmat = GrassMat("meadow", new Color(0.03f, 0.032f, 0.03f), new Color(0.20f, 0.20f, 0.18f), new Color(0.80f, 0.80f, 0.78f), 0.2f);
            var groot = new GameObject("Meadow").transform;
            System.Func<float, float, float> dens = (x, z) =>
            {
                if (z > 79f || z < -30f) return 0f;
                if (Mathf.Abs(x) < 7f && z > 63.5f && z < 68.5f) return 0f;
                float pd = AsthiTerrain.PathDist(x, z);
                if (pd < 0.65f) return 0f;
                float near = pd < 14f ? 40f : 13f;
                if (pd < 1.3f) near *= 0.4f;
                return near;
            };
            System.Func<float, float, System.Random, float> bh = (x, z, r) =>
            {
                float pd = AsthiTerrain.PathDist(x, z);
                float hgt = 0.32f + (float)r.NextDouble() * 0.5f;
                if (r.NextDouble() < 0.04) hgt = 0.95f + (float)r.NextDouble() * 0.3f;
                if (pd < 1.4f) hgt *= 0.5f;
                return hgt;
            };
            Grass("jg", new Vector2(-36, -28), new Vector2(36, 80), 8f, dens, H, bh, (x, z) => (x * x + z * z) < 36f ? 0.05f : 0.004f, 77, gmat, groot);

            // fog spruces and the old fence (reference: back right)
            TreeRing("JourneyTrees", xz => AsthiTerrain.PathDist(xz.x, xz.y) > 9f && !(Mathf.Abs(xz.x) < 16f && xz.y > 58f && xz.y < 84f) && xz.y < 84f, H, 120, new Vector2(16f, 75f), new Vector2(0, 30f), 5);
            var fence = new MB();
            for (int i = 0; i < 9; i++)
            {
                var p = Vector3.Lerp(new Vector3(7f, 0, 19f), new Vector3(17f, 0, 25f), i / 8f); p.y = H(p.x, p.z);
                fence.Box(p + Vector3.up * 0.55f, new Vector3(0.11f, 1.1f + (i % 3) * 0.08f, 0.11f), Quaternion.Euler(0, -30f, (i % 2) * 4f - 2f), Color.black);
                if (i < 8) fence.Box(p + Vector3.up * 0.82f + new Vector3(0.62f, 0, 0.36f), new Vector3(1.35f, 0.06f, 0.06f), Quaternion.Euler(0, -30f, 0), Color.black);
            }
            B.Renderer(new GameObject("Fence"), B.SaveMesh(fence.Build("Fence"), "Fence"), Surface("fencewood", "stone_albedo", "stone_normal", new Color(0.22f, 0.18f, 0.14f), 0.8f, 0.1f, 0.6f));

            // the shrine of the old ones (reference image 20): four pillars, a heavy lintel, a hill grown over it
            float sz = AsthiTerrain.ShrineZ, sy = H(0, sz);
            var stone = Surface("stone", "stone_albedo", "stone_normal", new Color(0.62f, 0.60f, 0.56f), 1.4f, 0.05f, 1f);
            var smb = new MB();
            foreach (var x in new[] { -4.4f, -1.45f, 1.45f, 4.4f }) Pillar(smb, new Vector3(x, sy - 0.1f, sz), 3.4f, 0.62f);
            smb.Box(new Vector3(0, sy + 3.62f, sz + 0.2f), new Vector3(11.2f, 0.62f, 1.6f), Quaternion.Euler(0, 0, 0.6f), Color.black);
            smb.Box(new Vector3(0, sy + 3.05f, sz + 0.05f), new Vector3(2.4f, 0.16f, 0.5f), Quaternion.identity, Color.black);
            B.Renderer(new GameObject("Shrine"), B.SaveMesh(smb.Build("Shrine"), "Shrine"), stone);
            var moundMat = Surface("mound", "hedge_albedo", "hedge_normal", new Color(0.55f, 0.6f, 0.5f), 1.3f, 0.25f, 1f);
            B.Renderer(new GameObject("ShrineHill"), Mound("ShrineHill", new Vector3(0, sy + 3.5f, sz + 3.9f), new Vector3(15f, 4.6f, 4.3f), 1.25f, H), moundMat);
            // golden cross-staff marker in the gap (the checkpoint)
            var marker = new GameObject("ShrineMarker"); marker.transform.position = new Vector3(0.15f, sy, sz + 0.6f);
            var mmb = new MB();
            mmb.Box(new Vector3(0, 1.25f, 0), new Vector3(0.05f, 2.5f, 0.05f), Quaternion.identity, Color.black);
            mmb.Box(new Vector3(0, 1.62f, 0), new Vector3(0.62f, 0.05f, 0.05f), Quaternion.identity, Color.black);
            var gold = Surface("goldstaff", "stone_albedo", "stone_normal", new Color(0.8f, 0.55f, 0.25f), 0.4f);
            gold.SetColor("_Emission", new Color(0.9f, 0.48f, 0.15f) * 0.8f);
            B.Renderer(B.Obj("Staff", marker.transform), B.SaveMesh(mmb.Build("MarkerStaff"), "MarkerStaff"), gold);
            var mg = B.Obj("Glow", marker.transform); mg.transform.localPosition = new Vector3(0, 1.62f, 0); mg.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
            var markerGlow = B.Renderer(mg, B.Quad("Quad"), B.HaloMat("marker", new Color(1f, 0.65f, 0.25f), 2.4f, 0.8f));
            mg.AddComponent<AsthiBillboard>();

            // the maze waiting in the valley (same layout as the chapter)
            var L = new MazeLayout { origin = new Vector3(AsthiTerrain.MazeCenter.x, AsthiTerrain.MazeBaseY, AsthiTerrain.MazeCenter.z) };
            var maze = AsthiMaze.Generate(L.w, L.h, L.seed, L.Entrance, L.Exit);
            var hedge = Surface("hedge", "hedge_albedo", "hedge_normal", new Color(0.26f, 0.33f, 0.26f), 0.42f, 1.0f, 0.9f);
            hedge.SetColor("_FrostColor", new Color(0.92f, 0.92f, 0.95f));
            B.Renderer(new GameObject("ValleyMaze"), MazeStatic("ValleyMaze", L, maze, true), hedge);
            var vfloor = new MB(); vfloor.Box(L.origin + new Vector3(0, -0.5f, 0), new Vector3(70f, 1f, 70f), Quaternion.identity, Color.black);
            DoorOfLight(L, out var vdoor, out var vglow, out var vbeam, stone);
            var look = new GameObject("MazeLookAt"); look.transform.position = L.origin + new Vector3(0, 2f, 4f);

            // pilgrim + rig
            var pil = Pilgrim(rig, world, out var lanternFx, AsthiTerrain.OnGround(0f, 0f), new Vector3(0f, 1.85f, -3.0f));
            var dirGo = new GameObject("JourneyDirector");
            var jd = dirGo.AddComponent<JourneyDirector>();
            jd.rig = rig; jd.head = cam; jd.world = world; jd.pilgrim = pil; jd.lantern = lanternFx;
            jd.moon = Moon(cam, 24f, 34f);
            jd.narrator = Narrator(dirGo, cam);
            jd.handSparks = Sparks("hands", 0.012f, 1.4f);
            jd.lanternSparks = Sparks("lantern", 0.02f, 2.2f);
            jd.hintRub = TextQuad("HintRub", null, "txt_hint_rub", 0.0011f, B.Bone, B.BoneDim, B.Ember);
            jd.hintTrigger = TextQuad("HintTrigger", null, "txt_hint_trigger", 0.0011f, B.Bone, B.BoneDim, B.Ember);
            jd.hintMove = TextQuad("HintMove", null, "txt_hint_move", 0.0011f, B.Bone, B.BoneDim, B.Ember);
            jd.card = TextQuad("Card", null, "txt_card_journey", 0.0028f, B.Gold, B.Bronze, B.Ember);
            jd.shrineMarker = marker.transform; jd.shrineMarkerGlow = markerGlow;
            jd.mazeBeam = vbeam; jd.mazeLookAt = look.transform;
            jd.fadeSphere = FadeSphere(null);

            MistCards(34, r =>
            {
                float z = Mathf.Lerp(-15f, 70f, (float)r.NextDouble()), x = Mathf.Lerp(-30f, 30f, (float)r.NextDouble());
                return new Vector3(x, H(x, z) + 1.2f + (float)r.NextDouble() * 1.5f, z);
            }, 9, new Color(0.24f, 0.25f, 0.26f, 0.3f));

            EditorSceneManager.SaveScene(scene, A + "/Scenes/Journey.unity");
        }

        // ------------------------------------------------------------------ MAZE
        static void BuildMaze()
        {
            var scene = Scene("Maze");
            var cam = B.Rig(scene, out var rig);
            cam.farClipPlane = 900f;
            var world = Lighting(new Color(0.05f, 0.044f, 0.048f), 0.035f, new Color(0.09f, 0.09f, 0.105f));
            world.fogHeightFalloff = 0.07f; world.fogBase = 0.5f; world.fogNearClear = 3f; world.fogMax = 0.95f;
            Sky(new Color(0.03f, 0.028f, 0.03f), new Color(0.10f, 0.08f, 0.08f), new Vector4(0f, 0.15f, 1f, 0.35f));

            var L = new MazeLayout { origin = Vector3.zero };
            var ground = Surface("mazeground", "meadow_albedo", "meadow_normal", new Color(0.55f, 0.55f, 0.53f), 1.1f, 0.2f, 0.8f);
            var gmb = new MB(); gmb.Box(new Vector3(0, -0.5f, 6f), new Vector3(140f, 1f, 150f), Quaternion.identity, Color.black);
            B.Renderer(new GameObject("Ground"), B.SaveMesh(gmb.Build("MazeGround"), "MazeGround"), ground);
            var gcol = new GameObject("GroundCollider").AddComponent<BoxCollider>(); gcol.center = new Vector3(0, -0.5f, 0); gcol.size = new Vector3(140, 1, 150);

            var gmat = GrassMat("maze", new Color(0.02f, 0.022f, 0.02f), new Color(0.13f, 0.13f, 0.12f), new Color(0.6f, 0.6f, 0.6f), 0.12f);
            float half = L.w * L.cell * 0.5f;
            Grass("mg", new Vector2(-half - 12f, -half - 14f), new Vector2(half + 12f, half + 10f), 8f, (x, z) => 12f, (x, z) => 0f,
                  (x, z, r) => 0.18f + (float)r.NextDouble() * 0.32f, (x, z) => 0.002f, 91, gmat, new GameObject("MazeGrass").transform);

            var hedge = Surface("hedge", "hedge_albedo", "hedge_normal", new Color(0.26f, 0.33f, 0.26f), 0.42f, 1.0f, 0.9f);
            hedge.SetColor("_FrostColor", new Color(0.92f, 0.92f, 0.95f));
            var box = UnitBoxBottom();
            var wroot = new GameObject("Walls").transform;
            var walls = new List<Renderer>(); var cols = new List<BoxCollider>();
            for (int i = 0; i < L.WallCount; i++)
            {
                L.WallPose(i, out var pos, out var size);
                var go = B.Obj("w" + i, wroot);
                go.transform.position = pos;
                walls.Add(B.Renderer(go, HedgeMesh(size, i % 3), hedge));
                var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0, size.y * 0.5f, 0); bc.size = size;
                cols.Add(bc);
            }
            var broot = new GameObject("Boundary").transform;
            BoundaryBoxes(L, (p, s) =>
            {
                var go = B.Obj("b", broot); go.transform.position = p;
                B.Renderer(go, HedgeMesh(s, 3 + ((int)(Mathf.Abs(p.x + p.z) * 7f)) % 3), hedge);
                var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0, s.y * 0.5f, 0); bc.size = s;
            });
            var stone = Surface("stone", "stone_albedo", "stone_normal", new Color(0.55f, 0.53f, 0.5f), 1.4f, 0.05f, 1f);
            // entrance gate: two pillars and a lintel, like the shrine
            var gate = new MB(); var ec = L.Center(L.Entrance) + new Vector3(0, 0, -L.cell * 0.5f - 0.2f);
            Pillar(gate, ec + new Vector3(-1.5f, 0, 0), 3.4f, 0.6f); Pillar(gate, ec + new Vector3(1.5f, 0, 0), 3.4f, 0.6f);
            gate.Box(ec + new Vector3(0, 3.6f, 0), new Vector3(4.4f, 0.55f, 1.2f), Quaternion.identity, Color.black);
            B.Renderer(new GameObject("Gate"), B.SaveMesh(gate.Build("MazeGate"), "MazeGate"), stone);
            DoorOfLight(L, out var door, out var doorGlow, out var beam, stone);

            TreeRing("MazeTrees", xz => Mathf.Abs(xz.x) > half + 6f || Mathf.Abs(xz.y) > half + 8f, (x, z) => 0f, 110, new Vector2(half + 8f, half + 55f), Vector2.zero, 13);
            MistCards(26, r => new Vector3(Mathf.Lerp(-half, half, (float)r.NextDouble()), 1.0f + (float)r.NextDouble() * 2f, Mathf.Lerp(-half, half, (float)r.NextDouble())), 17, new Color(0.22f, 0.2f, 0.21f, 0.28f));

            var pil = Pilgrim(rig, world, out var lanternFx, L.Center(L.Entrance) + new Vector3(0, 0, -L.cell * 1.1f), new Vector3(0f, 5.2f, -2.6f));
            var dirGo = new GameObject("MazeDirector");
            var md = dirGo.AddComponent<MazeDirector>();
            md.layout = L; md.rig = rig; md.head = cam; md.world = world; md.pilgrim = pil; md.lantern = lanternFx;
            md.walls = walls.ToArray(); md.wallColliders = cols.ToArray();
            md.moon = Moon(cam, 32f, 42f);
            md.narrator = Narrator(dirGo, cam);
            var bgo = new GameObject("Bees");
            var bees = bgo.AddComponent<AsthiBees>();
            bees.bees = Bees(bgo.transform, out var trail); bees.trail = trail; bees.world = world;
            md.bees = bees;
            md.door = door; md.beam = beam; md.doorGlow = doorGlow;
            md.cardMaze = TextQuad("CardMaze", null, "txt_card_maze", 0.0026f, B.Gold, B.Bronze, B.Ember);
            md.cardComplete = TextQuad("CardComplete", null, "txt_card_complete", 0.0026f, B.Gold, B.Bronze, B.Ember);
            md.cardLost = TextQuad("CardLost", null, "txt_card_lost", 0.0026f, B.Bone, B.BoneDim, B.Crimson);
            md.hintMove = TextQuad("HintMove", null, "txt_hint_move", 0.0011f, B.Bone, B.BoneDim, B.Ember);
            md.fadeSphere = FadeSphere(null);
            EditorSceneManager.SaveScene(scene, A + "/Scenes/Maze.unity");
        }
    }
}
