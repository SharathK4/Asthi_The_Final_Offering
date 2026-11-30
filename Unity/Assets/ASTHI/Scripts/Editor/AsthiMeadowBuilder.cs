// Builds the walkable meadow (v0.4): terrain from the photo's depth, image-18-matched grass baked into LOD'd chunk meshes,
// impostor spruces, the far photo dome, and the shared world state. Same frame as the Opening dome (eye at y = 1.6 m).
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using B = Asthi.EditorTools.AsthiSceneBuilder;
using WB = Asthi.EditorTools.AsthiWorldBuilder;

namespace Asthi.EditorTools
{
    public static class AsthiMeadowBuilder
    {
        const string A = "Assets/ASTHI";
        const string M = A + "/Art/Meadow";
        const string OP = A + "/Art/Opening";
        const string AsthiJourneyBuilder_SH = A + "/Art/Shrine";
        const float AZ = 174f, EL = 98f;

        [System.Serializable] internal class Card { public string kind; public float[] height_m; public float aspect; public float[] uv; }
        [System.Serializable] internal class Atlas { public int[] atlas; public Card[] cards; }
        [System.Serializable] class P3 { public float x, y, z; public Vector3 V => new Vector3(x, y, z); }
        [System.Serializable] class Tree { public float x, y, z, s; public int fir; }
        [System.Serializable] class Grid { public int n; public float cell, x0, z0; }
        [System.Serializable] class Layout { public Grid grid; public P3 pilgrim_start; public P3[] path, path2, path3; public P3 shrine; public P3 overlook; public Tree[] trees; public AsthiJourneyBuilder.Maze maze; public AsthiJourneyBuilder.Basin basin; public float bound; public AsthiJourneyBuilder.TunnelP tunnel; public AsthiJourneyBuilder.Rect4 court; }
        [System.Serializable] class Imp { public float height, cell_world_h, cell_world_w, radius; }

        internal static void Foliage(string path, int max, TextureImporterFormat fmt, float cutoff)
        {
            B.Tex(path, max, true, true, fmt, TextureImporterFormat.DXT5, true);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = cutoff; ti.alphaIsTransparency = false;
            ti.SaveAndReimport();
        }

        static void ImportTextures()
        {
            B.ImportSettings();
            Foliage(M + "/meadow_atlas.png", 4096, TextureImporterFormat.ASTC_4x4, 0.42f);
            Foliage(M + "/tree_fir_imp.png", 2048, TextureImporterFormat.ASTC_5x5, 0.4f);
            Foliage(M + "/tree_sapling_imp.png", 2048, TextureImporterFormat.ASTC_5x5, 0.4f);
            B.Tex(M + "/meadow_ground.png", 1024, true, true, TextureImporterFormat.ASTC_6x6, TextureImporterFormat.DXT1, false);
            var g = (TextureImporter)AssetImporter.GetAtPath(M + "/meadow_ground.png"); g.wrapMode = TextureWrapMode.Repeat; g.SaveAndReimport();
            B.Tex(M + "/meadow_masks.png", 512, false, false, TextureImporterFormat.RGBA32, TextureImporterFormat.RGBA32, true, TextureImporterNPOTScale.None);
            B.Tex(OP + "/meadow_clean_unlit.png", 8192, true, true, TextureImporterFormat.ASTC_6x6, TextureImporterFormat.DXT1, false);
            WB.WTex("noise_rgba", false, false, true, 512);
            AssetDatabase.Refresh();
        }

        // ---------------------------------------------------------------- CPU copies for placement / tinting
        class Img
        {
            public Color32[] px; public int w, h;
            public Img(string path) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(path)); px = t.GetPixels32(); w = t.width; h = t.height; Object.DestroyImmediate(t); }
            public Color At(float u, float v)
            {
                int x = Mathf.Clamp((int)(u * w), 0, w - 1), y = Mathf.Clamp((int)(v * h), 0, h - 1);
                var c = px[y * w + x]; return new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
            }
            public Color Avg(float u, float v, int r)
            {
                Color s = Color.clear; int n = 0;
                int cx = (int)(u * w), cy = (int)(v * h);
                for (int dy = -r; dy <= r; dy++) for (int dx = -r; dx <= r; dx++)
                {
                    int x = Mathf.Clamp(cx + dx, 0, w - 1), y = Mathf.Clamp(cy + dy, 0, h - 1);
                    var c = px[y * w + x]; s += new Color(c.r / 255f, c.g / 255f, c.b / 255f, 1); n++;
                }
                return s / n;
            }
        }
        internal static Color Lin(Color c) => new Color(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b), c.a);
        static Vector2 PlateUV(Vector3 p, Vector3 eye)
        {
            var d = p - eye;
            float az = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, el = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            return new Vector2(az / AZ + 0.5f, 1f - (49f - el) / EL);
        }

        public static void Build()
        {
            ImportTextures();
            AsthiPilgrimBuilder.ImportPilgrim();
            MeadowWorld.ReloadHeights();
            var scene = B.NewScene("Meadow");
            var cam = B.Rig(scene, out var rig);
            cam.farClipPlane = 420f;
            var world = new GameObject("MeadowWorld").AddComponent<MeadowWorld>();
            cam.backgroundColor = world.fogColor;
            foreach (var hand in new[] { rig.leftHand, rig.rightHand })
                if (hand) foreach (Transform c in hand) if (c.name == "Ember") Object.DestroyImmediate(c.gameObject);
            rig.transform.position = world.eye;
            var root = new GameObject("Meadow").transform;
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(A + "/Resources/Data/meadow_layout.json"));
            var plateTex = B.T(OP + "/meadow_clean_unlit.png");
            world.plate = plateTex;

            var masks = new Img(M + "/meadow_masks.png");
            var plate = new Img(OP + "/meadow_clean_unlit.png");
            BuildTerrain(root);
            BuildGrass(root, layout, masks, plate, world);
            BuildTrees(root, layout);
            BuildBackdrop(root, world);

            var lan = new GameObject("Lantern").transform; lan.SetParent(root, false);
            BuildLanternProp(lan);
            var staff = PlaceModel("pilgrim_staff", root, PropMat("pilgrim_staff")).transform; staff.name = "Staff";
            var motor = AsthiPilgrimBuilder.CreatePilgrim(root, lan, staff);
            motor.transform.position = layout.pilgrim_start.V;
            motor.rig = rig.transform; motor.head = cam;
            world.lantern = lan; world.pilgrim = motor.transform;
            AsthiJourneyBuilder.Build(root, world, motor, staff, cam);
            var shrine = new GameObject("ShrineMark").transform; shrine.SetParent(root, false); shrine.position = layout.shrine.V;
            var over = new GameObject("OverlookMark").transform; over.SetParent(root, false); over.position = layout.overlook.V;
            var pathGo = new GameObject("PathPoints").transform; pathGo.SetParent(root, false);
            int pi = 0;
            foreach (var seg in new[] { layout.path, layout.path2, layout.path3 })
                for (int i = (pi == 0 ? 0 : 1); i < seg.Length; i++) { var p = new GameObject("P" + (pi++)).transform; p.SetParent(pathGo, false); p.position = seg[i].V; }

            EditorSceneManager.SaveScene(scene, A + "/Scenes/Meadow.unity");
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path.EndsWith("Meadow.unity"))) list.Add(new EditorBuildSettingsScene(A + "/Scenes/Meadow.unity", true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[ASTHI] Meadow scene built.");
        }

        // ---------------------------------------------------------------- props
        const string PR = A + "/Art/Props";
        internal static Material PropMatFrom(string matName, string albedo, string normal)
        {
            var m = B.Mat(matName, "ASTHI/MeadowProp");
            m.SetTexture("_Albedo", B.T(albedo)); m.SetTexture("_Normal", B.T(normal));
            m.SetTexture("_Rough", null); m.SetTexture("_Metal", null); m.SetTexture("_Emis", null);
            m.SetFloat("_EmisLevel", 0f); m.SetFloat("_Cutoff", 0f); m.SetColor("_Tint", new Color(0.8f, 0.8f, 0.8f)); m.SetFloat("_NearFade", 1.0f);
            EditorUtility.SetDirty(m); return m;
        }

        internal static Material PropMat(string name)
        {
            foreach (var k in new[] { "albedo", "normal", "rough", "metal", "emis", "ao" })
            {
                string path = $"{PR}/{name}_{k}.png";
                if (!File.Exists(path)) continue;
                B.Tex(path, 2048, k == "albedo", true, TextureImporterFormat.ASTC_5x5, TextureImporterFormat.DXT5, k == "albedo");
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                if (k == "normal") { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            }
            AssetDatabase.Refresh();
            var m = B.Mat("M_" + name, "ASTHI/MeadowProp");
            m.SetFloat("_NearFade", name.Contains("staff") ? 0.6f : 0f);
            m.SetTexture("_Albedo", B.T($"{PR}/{name}_albedo.png"));
            m.SetTexture("_Normal", B.T($"{PR}/{name}_normal.png"));
            m.SetTexture("_Rough", B.T($"{PR}/{name}_rough.png"));
            m.SetTexture("_Metal", B.T($"{PR}/{name}_metal.png"));
            if (File.Exists($"{PR}/{name}_emis.png")) m.SetTexture("_Emis", B.T($"{PR}/{name}_emis.png"));
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static GameObject PlaceModel(string fbx, Transform parent, Material mat)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PR}/{fbx}.fbx");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            return go;
        }

        static void BuildLanternProp(Transform lan)
        {
            var m = PropMat("pilgrim_lantern");
            m.SetFloat("_EmisLevel", 1.6f); m.SetFloat("_Cutoff", 0.5f); EditorUtility.SetDirty(m);
            var body = PlaceModel("pilgrim_lantern", lan, m);
            body.transform.localPosition = new Vector3(0, -0.21f, 0);
            var gm = B.Mat("M_lantern_glass", "ASTHI/MeadowGlass");
            var glass = PlaceModel("pilgrim_lantern_glass", lan, gm);
            glass.transform.localPosition = new Vector3(0, -0.21f, 0);
            var flame = B.Obj("Flame", lan); flame.transform.localPosition = new Vector3(0, -0.12f, 0); flame.transform.localScale = Vector3.one * 0.16f;
            var fm = B.HaloMat("lantern_flame", new Color(1f, 0.42f, 0.14f), 2.2f, 1.4f); fm.SetFloat("_Intensity", 1.4f); EditorUtility.SetDirty(fm);
            B.Renderer(flame, B.Quad("Quad"), fm);
            flame.AddComponent<AsthiBillboard>();
        }

        // ---------------------------------------------------------------- terrain
        static void BuildTerrain(Transform root)
        {
            var b = File.ReadAllBytes(A + "/Resources/Data/meadow_height.bytes");
            int n = System.BitConverter.ToInt32(b, 0); float cell = System.BitConverter.ToSingle(b, 4), x0 = System.BitConverter.ToSingle(b, 8), z0 = System.BitConverter.ToSingle(b, 12);
            float Hh(int i, int j) => System.BitConverter.ToSingle(b, 16 + (Mathf.Clamp(j, 0, n - 1) * n + Mathf.Clamp(i, 0, n - 1)) * 4);
            var mat = B.Mat("M_meadow_terrain", "ASTHI/MeadowTerrain");
            mat.SetTexture("_Ground", B.T(M + "/meadow_ground.png"));
            mat.SetTexture("_Masks", B.T(M + "/meadow_masks.png"));
            mat.SetTexture("_Noise", WB.WT("noise_rgba"));
            mat.SetVector("_MaskRect", new Vector4(x0, z0, (n - 1) * cell + cell, 0));
            mat.SetTexture("_Rock", B.T(A + "/Art/World5/rock_face_03_diff.jpg")); mat.SetColor("_RockTint", new Color(0.36f, 0.35f, 0.34f));
            var Lall = JsonUtility.FromJson<Layout>(File.ReadAllText(A + "/Resources/Data/meadow_layout.json")); var Lb = Lall.basin; var Tn = Lall.tunnel; var Lc = Lall.court; float Lsy = Lall.shrine != null ? Lall.shrine.y : 0f;
            bool InTunnelCut(Vector3 a, Vector3 b2) => Tn != null && Tn.w > 0 && Mathf.Abs((a.x + b2.x) * 0.5f - Tn.x) < Tn.w * 0.5f + 0.2f && (a.z + b2.z) * 0.5f > Tn.z0 - 0.9f && (a.z + b2.z) * 0.5f < Tn.z1 + 0.9f
                                                     && Mathf.Max(a.y, b2.y) < Tn.y + Tn.h + 1.0f;
            bool InBasin(float x, float z) => Lb != null && x > Lb.x0 + 0.8f && x < Lb.x1 - 0.8f && z > Lb.z0 + 0.8f && z < Lb.z1 - 0.8f;
            EditorUtility.SetDirty(mat);
            var tr = new GameObject("Terrain").transform; tr.SetParent(root, false);
            int CHK = 80;
            for (int cj = 0; cj < n - 1; cj += CHK)
                for (int ci = 0; ci < n - 1; ci += CHK)
                {
                    int w = Mathf.Min(CHK, n - 1 - ci) + 1, h = Mathf.Min(CHK, n - 1 - cj) + 1;
                    var v = new Vector3[w * h]; var nm = new Vector3[w * h]; var t = new List<int>();
                    for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
                    {
                        int gi = ci + i, gj = cj + j;
                        v[j * w + i] = new Vector3(x0 + gi * cell, Hh(gi, gj), z0 + gj * cell);
                        nm[j * w + i] = new Vector3(Hh(gi - 1, gj) - Hh(gi + 1, gj), 2 * cell, Hh(gi, gj - 1) - Hh(gi, gj + 1)).normalized;
                    }
                    for (int j = 0; j < h - 1; j++) for (int i = 0; i < w - 1; i++)
                    {
                        int a = j * w + i;
                        if (InBasin(v[a].x, v[a].z) && InBasin(v[a + w + 1].x, v[a + w + 1].z)) continue;     // the basin has its own floor (frost -> sand)
                        if (InTunnelCut(v[a], v[a + w + 1])) continue;                                          // the tunnel mouths open into the hill
                        if (Lc != null && (v[a].x + v[a + w + 1].x) * 0.5f > Lc.x0 - 0.2f && (v[a].x + v[a + w + 1].x) * 0.5f < Lc.x1 + 0.2f
                            && (v[a].z + v[a + w + 1].z) * 0.5f > Lc.z0 - 0.75f && (v[a].z + v[a + w + 1].z) * 0.5f < Lc.z1 + 0.3f
                            && Mathf.Min(v[a].y, Mathf.Min(v[a + 1].y, Mathf.Min(v[a + w].y, v[a + w + 1].y))) < Lsy + 4.4f) continue;   // the portico hall under the hill
                        t.AddRange(new[] { a, a + w, a + 1, a + 1, a + w, a + w + 1 });
                    }
                    if (t.Count == 0) continue;
                    var mesh = new Mesh { name = $"MeadowTerrain_{ci}_{cj}", indexFormat = IndexFormat.UInt32 };
                    mesh.vertices = v; mesh.normals = nm; mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
                    var go = B.Obj($"T_{ci}_{cj}", tr);
                    B.Renderer(go, B.SaveMesh(mesh, mesh.name), mat);
                }
        }

        // ---------------------------------------------------------------- grass
        static float PathDist(Vector2 q, Layout L)
        {
            float d = 1e9f;
            foreach (var path in new[] { L.path, L.path2, L.path3 })
            {
                if (path == null) continue;
                for (int i = 0; i < path.Length - 1; i++)
                {
                    Vector2 a = new Vector2(path[i].x, path[i].z), c = new Vector2(path[i + 1].x, path[i + 1].z);
                    Vector2 ab = c - a; float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    d = Mathf.Min(d, Vector2.Distance(q, a + ab * t));
                }
            }
            return d;
        }
        static float WallDist(Vector2 q, AsthiJourneyBuilder.Wall[] walls)
        {
            float d = 1e9f;
            foreach (var w in walls)
            {
                Vector2 a = new Vector2(w.x0, w.z0), c = new Vector2(w.x1, w.z1), ab = c - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                d = Mathf.Min(d, Vector2.Distance(q, a + ab * t));
            }
            return d;
        }

        internal class Builder
        {
            public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(), root = new List<Vector3>();
            public List<Vector2> uv = new List<Vector2>(); public List<Vector4> info = new List<Vector4>(), tint = new List<Vector4>();
            public List<int> t = new List<int>();
            public void Tuft(Vector3 rootLocal, Card c, float height, float yaw, int planes, int segs, float phase, float stiff, Color tn, float glint, System.Random rnd, bool cap = false, float rank = 0f)
            {
                float width = height * c.aspect;
                int all = planes + (cap ? 1 : 0);
                for (int p = 0; p < all; p++)
                {
                    bool isCap = p == planes;
                    float a = yaw + (isCap ? 0.4f : p * Mathf.PI / planes);
                    var right = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var nrm = new Vector3(-right.z, 0, right.x);
                    float lean = isCap ? 0.62f : (float)(rnd.NextDouble() * 0.16 - 0.08);
                    int baseIdx = v.Count;
                    for (int s = 0; s <= segs; s++)
                    {
                        float f = s / (float)segs;
                        for (int k = 0; k < 2; k++)
                        {
                            float sx = k == 0 ? -0.5f : 0.5f;
                            var pos = rootLocal + right * (sx * width * (1f + 0.08f * f)) + Vector3.up * (f * height) + nrm * (lean * f * height);
                            v.Add(pos); n.Add(nrm); root.Add(rootLocal);
                            uv.Add(new Vector2(c.uv[0] + (k == 0 ? 0 : c.uv[2]), c.uv[1] + f * c.uv[3]));
                            info.Add(new Vector4(f, phase, stiff, rank));
                            tint.Add(new Vector4(tn.r, tn.g, tn.b, glint));
                        }
                    }
                    for (int s = 0; s < segs; s++)
                    {
                        int a0 = baseIdx + s * 2;
                        t.AddRange(new[] { a0, a0 + 2, a0 + 1, a0 + 1, a0 + 2, a0 + 3 });
                    }
                }
            }
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, info); m.SetUVs(2, root); m.SetUVs(3, tint);
                m.SetTriangles(t, 0); m.RecalculateBounds();
                var bnd = m.bounds; bnd.Expand(new Vector3(1.2f, 0.6f, 1.2f)); m.bounds = bnd;   // wind / trail displacement
                return m;
            }
        }

        static void BuildGrass(Transform root, Layout L, Img masks, Img plate, MeadowWorld world)
        {
            var atlas = JsonUtility.FromJson<Atlas>(File.ReadAllText(M + "/meadow_atlas.json"));
            var atlasImg = new Img(M + "/meadow_atlas.png");
            var mat = B.Mat("M_meadow_grass", "ASTHI/MeadowGrass");
            mat.SetTexture("_Atlas", B.T(M + "/meadow_atlas.png")); mat.SetFloat("_Far", 40f);
            EditorUtility.SetDirty(mat);
            // card mean colours (linear), for calibrating tints to the photo
            var byKind = new Dictionary<string, List<int>>();
            var mean = new Color[atlas.cards.Length];
            for (int k = 0; k < atlas.cards.Length; k++)
            {
                var c = atlas.cards[k];
                if (!byKind.ContainsKey(c.kind)) byKind[c.kind] = new List<int>();
                byKind[c.kind].Add(k);
                Color s = Color.clear; float wsum = 0;
                for (int yy = 0; yy < 24; yy++) for (int xx = 0; xx < 24; xx++)
                {
                    var col = atlasImg.At(c.uv[0] + c.uv[2] * (xx + 0.5f) / 24f, c.uv[1] + c.uv[3] * (yy + 0.5f) / 24f);
                    var l = Lin(col); s += l * col.a; wsum += col.a;
                }
                mean[k] = wsum > 0 ? s / wsum : new Color(0.1f, 0.1f, 0.1f);
            }
            float ambLevel = (world.ambient.r * 0.3f + world.ambient.g * 0.59f + world.ambient.b * 0.11f) * 0.9f;
            // the photo meadow's mean colour (linear) — the target brightness for grass everywhere
            Color meadowMean = Color.clear; int mn = 0;
            for (float u = 0.25f; u < 0.75f; u += 0.01f) for (float vv = 0.30f; vv < 0.42f; vv += 0.01f) { meadowMean += Lin(plate.At(u, vv)); mn++; }
            meadowMean /= mn;
            Debug.Log($"[ASTHI] meadow mean (linear) {meadowMean}  ambient level {ambLevel:F3}");

            var gr = new GameObject("Grass").transform; gr.SetParent(root, false);
            const float CH = 6f;
            int total = 0, chunks = 0;
            var rndAll = new System.Random(1808);
            var mz = L.maze; float mzSize = mz.size;
            float gx0 = L.grid.x0, gz0 = L.grid.z0, gsize = L.grid.n * L.grid.cell;
            var shrineP = L.shrine.V;
            for (float cz = -14f; cz < shrineP.z + 1f; cz += CH)
                for (float cx = -112f; cx < 52f; cx += CH)
                {
                    var center = new Vector2(cx + CH / 2, cz + CH / 2);
                    float pd = PathDist(center, L);
                    bool startArea = center.magnitude < 34f && center.y > -6f;
                    bool mazeChunk = false;
                    if (pd > L.bound + 4f && !startArea) continue;
                    var rnd = new System.Random(rndAll.Next());
                    var lod0 = new Builder(); var lod1 = new Builder();
                    float gy = MeadowWorld.Height(center.x, center.y);
                    var chunkOrigin = new Vector3(center.x, gy, center.y);
                    float dens = startArea ? 11f : Mathf.Lerp(8.5f, 2.4f, Mathf.InverseLerp(5f, 40f, pd));
                    if (mazeChunk) dens = 5f;
                    int count = Mathf.RoundToInt(CH * CH * dens);
                    for (int k = 0; k < count; k++)
                    {
                        float x = cx + (float)rnd.NextDouble() * CH, z = cz + (float)rnd.NextDouble() * CH;
                        var mu = new Vector2((x - gx0) / gsize, (z - gz0) / gsize);
                        bool inMaze = false;
                        if (z > shrineP.z - 0.4f && Mathf.Abs(x - shrineP.x) < 40f) continue;          // the colonnade, its court and the hill carry shrubs
                        if (MeadowWorld.Height(x, z) > L.shrine.y + 0.8f && Mathf.Abs(x - shrineP.x) < 40f && z > shrineP.z - 3f) continue;                                                       // the maze floor is bare frosted ground (cards read as X's from above)
                        float slope = Mathf.Max(Mathf.Abs(MeadowWorld.Height(x + 0.4f, z) - MeadowWorld.Height(x - 0.4f, z)), Mathf.Abs(MeadowWorld.Height(x, z + 0.4f) - MeadowWorld.Height(x, z - 0.4f))) / 0.8f;
                        if (slope > 0.75f) continue;
                        var mk = masks.At(mu.x, mu.y);                        // r path, g heath, b photo, a dry
                        float dP = PathDist(new Vector2(x, z), L);
                        bool trodden = dP < 0.6f;                                  // the path: trampled, low heath (never bare dirt)
                        if (trodden && rnd.NextDouble() > 0.8) continue;
                        // what grows here
                        float edge = Mathf.Clamp01(1f - Mathf.Abs(dP - 1.4f) / 1.2f);
                        float r = (float)rnd.NextDouble();
                        string kind;
                        float pHeath = 0.42f * (0.5f + mk.g), pClump = 0.20f, pWisp = 0.16f + 0.25f * edge, pOat = 0.06f + 0.05f * edge, pFlower = startArea ? 0.025f : 0.012f;
                        float sum = pHeath + pClump + pWisp + pOat + pFlower; r *= sum;
                        if (trodden || inMaze) kind = rnd.NextDouble() < 0.7 ? "heath" : "clump";
                        else if ((r -= pHeath) < 0) kind = "heath"; else if ((r -= pClump) < 0) kind = "clump"; else if ((r -= pWisp) < 0) kind = "wisp"; else if ((r -= pOat) < 0) kind = "oat"; else kind = "flower";
                        if (!byKind.ContainsKey(kind)) kind = "clump";
                        var idxs = byKind[kind]; int ci = idxs[rnd.Next(idxs.Count)]; var card = atlas.cards[ci];
                        float hgt = Mathf.Lerp(card.height_m[0], card.height_m[1], (float)rnd.NextDouble()) * (0.85f + 0.3f * (float)rnd.NextDouble());
                        if (trodden) hgt *= 0.35f + 0.25f * (float)rnd.NextDouble();
                        if (inMaze) hgt *= 0.24f + 0.12f * (float)rnd.NextDouble();               // low frosted grass between the hedges (image 21)
                        float y = MeadowWorld.Height(x, z);
                        var rootW = new Vector3(x, y - 0.03f, z);
                        // tint: match the photo where the photo is the ground (calibrated so lit result == photo), the meadow mean elsewhere
                        Color target = meadowMean;
                        float wp = mk.b;
                        if (wp > 0.02f)
                        {
                            var puv = PlateUV(rootW + Vector3.up * (hgt * 0.6f), world.eye);
                            if (puv.x > 0 && puv.x < 1 && puv.y > 0 && puv.y < 1) target = Color.Lerp(meadowMean, Lin(plate.Avg(puv.x, puv.y, 2)), wp);
                        }
                        float vr = 0.82f + 0.36f * (float)rnd.NextDouble();
                        var m0 = mean[ci];
                        // brightness-only calibration (per-channel ratios would push olive cards' frost highlights violet)
                        float sc = target.grayscale / Mathf.Max(m0.grayscale * ambLevel, 1e-3f) * vr;
                        float nearShrine = Vector2.Distance(new Vector2(x, z), new Vector2(shrineP.x, shrineP.z));
                        if (nearShrine < 22f) sc *= Mathf.Lerp(0.45f, 1f, nearShrine / 22f);       // the shrine's foreground lies in its shadow (image 20)
                        float nearEye = new Vector2(x, z).magnitude;
                        if (z > -2f && nearEye < 9f) sc *= Mathf.Lerp(0.35f, 1f, nearEye / 9f);   // the photo's foreground lies in deep shadow
                        Color tn = new Color(sc, sc, sc);
                        float glint = kind == "heath" ? 0.9f : kind == "clump" ? 0.55f : 0.35f;
                        float stiff = kind == "heath" ? 1.8f : kind == "clump" ? 1.2f : 0.8f;
                        int planes = kind == "heath" || kind == "clump" ? 2 : 2, segs = kind == "heath" ? 1 : 2;
                        float yaw = (float)(rnd.NextDouble() * Mathf.PI);
                        float phase = (float)rnd.NextDouble();
                        var local = rootW - chunkOrigin;
                        // rank: the base third (also in LOD1) survives to ~34 m, the extra density thins out plant by plant from ~12 m
                        float rank = k % 3 == 0 ? (float)rnd.NextDouble() * 0.333f : 0.333f + (float)rnd.NextDouble() * 0.667f;
                        lod0.Tuft(local, card, hgt, yaw, planes, segs, phase, stiff, tn, glint, rnd, kind == "heath" || kind == "clump", rank);
                        if (k % 3 == 0) lod1.Tuft(local, card, hgt, yaw, planes, 1, phase, stiff, tn, glint, rnd, kind == "heath" || kind == "clump", rank);
                        total++;
                    }
                    if (lod0.v.Count == 0) continue;
                    var go = B.Obj($"G_{cx:F0}_{cz:F0}", gr); go.transform.position = chunkOrigin;
                    var g0 = B.Obj("LOD0", go.transform); var r0 = B.Renderer(g0, B.SaveMesh(lod0.Make($"Grass0_{cx:F0}_{cz:F0}"), $"Grass0_{cx:F0}_{cz:F0}"), mat);
                    var g1 = B.Obj("LOD1", go.transform); var r1 = B.Renderer(g1, B.SaveMesh(lod1.Make($"Grass1_{cx:F0}_{cz:F0}"), $"Grass1_{cx:F0}_{cz:F0}"), mat);
                    var lg = go.AddComponent<LODGroup>();
                    // switches happen only after the shader has already thinned the extra plants away (no visible pop)
                    lg.SetLODs(new[] { new LOD(0.13f, new Renderer[] { r0 }), new LOD(0.08f, new Renderer[] { r1 }) });
                    lg.fadeMode = LODFadeMode.None; lg.RecalculateBounds();
                    chunks++;
                }
            Debug.Log($"[ASTHI] grass: {total} plants in {chunks} chunks");
        }

        // ---------------------------------------------------------------- spruce billboards
        [System.Serializable] class TCard { public float[] uv; public float aspect; }
        [System.Serializable] class TAtlas { public TCard[] cards; }
        static void BuildTrees(Transform root, Layout L)
        {
            Foliage(M + "/spruce_atlas.png", 2048, TextureImporterFormat.ASTC_5x5, 0.45f);
            var atlas = JsonUtility.FromJson<TAtlas>(File.ReadAllText(M + "/spruce_atlas.json"));
            var mat = B.Mat("M_meadow_trees", "ASTHI/MeadowImpostor");
            mat.SetTexture("_Atlas", B.T(M + "/spruce_atlas.png"));
            EditorUtility.SetDirty(mat);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var r0 = new List<Vector3>(); var sz = new List<Vector4>(); var rc = new List<Vector4>(); var t = new List<int>();
            var rnd = new System.Random(5);
            foreach (var tr in L.trees)
            {
                var card = atlas.cards[rnd.Next(atlas.cards.Length)];
                float h = (tr.fir == 1 ? 13.5f : 8.5f) * tr.s * (0.85f + 0.3f * (float)rnd.NextDouble());
                float w = h * card.aspect;
                var p = new Vector3(tr.x, MeadowWorld.Height(tr.x, tr.z) - 0.25f, tr.z);
                float az = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;
                bool inPhoto = Mathf.Abs(az) < 86f && new Vector2(p.x, p.z).magnitude < 90f;
                int bi = v.Count;
                for (int k = 0; k < 4; k++)
                {
                    var c = new Vector2(k % 2, k / 2);
                    v.Add(p + new Vector3(0, c.y * h, 0)); uv.Add(c); r0.Add(p);
                    sz.Add(new Vector4(w, h, inPhoto ? 1 : 0, (float)rnd.NextDouble()));
                    rc.Add(new Vector4(card.uv[0], card.uv[1], card.uv[2], card.uv[3]));
                }
                t.AddRange(new[] { bi, bi + 2, bi + 1, bi + 1, bi + 2, bi + 3 });
            }
            var mesh = new Mesh { name = "MeadowTrees" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, r0); mesh.SetUVs(2, sz); mesh.SetUVs(3, rc); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds(); var bnd = mesh.bounds; bnd.Expand(30f); mesh.bounds = bnd;
            var go = B.Obj("Trees", root);
            B.Renderer(go, B.SaveMesh(mesh, "MeadowTrees"), mat);
        }

        // ---------------------------------------------------------------- far photo dome
        static void BuildBackdrop(Transform root, MeadowWorld world)
        {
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
            var mesh = new Mesh { name = "MeadowDome", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uvs; mesh.SetTriangles(tris, 0); mesh.RecalculateBounds();
            var mat = B.Mat("M_meadow_backdrop", "ASTHI/MeadowBackdrop");
            mat.SetFloat("_NearCut", 7f); mat.SetFloat("_PlateMix", 1f); mat.SetFloat("_ElScale", 98f); EditorUtility.SetDirty(mat);
            var go = B.Obj("PhotoDome", root); go.transform.position = world.eye;
            B.Renderer(go, B.SaveMesh(mesh, "MeadowDome"), mat);
            // fog sky beyond the photo's field (behind the viewer and above): a big inverted sphere in the fog colour
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere); sky.name = "FogSky"; Object.DestroyImmediate(sky.GetComponent<Collider>());
            sky.transform.SetParent(root, false); sky.transform.localScale = Vector3.one * 760f;
            var skyMat = B.Mat("M_meadow_sky", "ASTHI/MeadowSky");
            sky.GetComponent<MeshRenderer>().sharedMaterial = skyMat;
            sky.AddComponent<FollowCamera>();
        }

        // ================================================================ preview render (what the headset draws)
        public static void BuildAndPreview() { Build(); RenderPreview(); }

        public static void RenderPreview() => RenderPreview(60f, 24f, 1920, 1080);
        public static void RenderTest() => RenderPreview(60f, 2f, 1600, 900);
        public static void RenderPilgrimTest() => RenderPreview(16f, 4f, 1280, 720);

        public static void RenderDebug()
        {
            EditorSceneManager.OpenScene(A + "/Scenes/Meadow.unity", OpenSceneMode.Single);
            var world = Object.FindObjectOfType<MeadowWorld>(); world.externalClock = true; world.Tick(0.01f);
            var cam = Object.FindObjectOfType<AsthiRig>().head;
            foreach (var tpd in cam.GetComponents<MonoBehaviour>()) if (tpd.GetType().Name.Contains("TrackedPose")) tpd.enabled = false;
            cam.fieldOfView = 82f; cam.transform.position = world.eye; cam.transform.rotation = Quaternion.LookRotation(new Vector3(0, -0.12f, 1));
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            string[] groups = { "Terrain", "Grass", "Trees", "PhotoDome", "FogSky" };
            void Shot(string name) { world.Push(); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply(); File.WriteAllBytes($"C:/Dev/work/preview/dbg_{name}.jpg", tex.EncodeToJPG(90)); }
            Shot("all");
            foreach (var g in groups)
            {
                var go = GameObject.Find(g); if (!go) { Debug.Log("[ASTHI] dbg: no " + g); continue; }
                go.SetActive(false); Shot("no" + g); go.SetActive(true);
            }
            foreach (var g in groups) { var go = GameObject.Find(g); if (go) go.SetActive(g == "PhotoDome"); }
            Shot("domeOnly");
            Debug.Log("[ASTHI] debug shots done");
        }
        public static void RenderPreview(float length, float fps, int w, int h)
        {
            EditorSceneManager.OpenScene(A + "/Scenes/Meadow.unity", OpenSceneMode.Single);
            var world = Object.FindObjectOfType<MeadowWorld>();
            world.externalClock = true;
            var rig = Object.FindObjectOfType<AsthiRig>();
            var cam = rig.head;
            foreach (var tpd in cam.GetComponents<MonoBehaviour>()) if (tpd.GetType().Name.Contains("TrackedPose")) tpd.enabled = false;
            cam.fieldOfView = 80f;
            var motor = Object.FindObjectOfType<AsthiPilgrimMotor>();
            motor.followRig = false;
            var pts = new List<Vector3>();
            foreach (Transform p in GameObject.Find("PathPoints").transform) pts.Add(p.position);
            motor.autopath = pts.GetRange(1, pts.Count - 1).ToArray(); motor.autopilot = false;
            motor.animator.Rebind(); motor.animator.Update(0f);
            for (int k = 0; k < 30; k++) { motor.Tick(1f / 30f); }
            motor.cloak.Snap(); motor.lantern.Snap();
            for (int k = 0; k < 60; k++) { motor.Tick(1f / 30f); }          // settle the cloak on the kneeling body
            AsthiSfx.PreviewMode = true; AsthiSfx.ResetLog();
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            string dir = "C:/Dev/work/preview/Meadow";
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            int n = Mathf.CeilToInt(length * fps); float dt = 1f / fps;
            Vector3 camPos = world.eye; Vector3 camVel = Vector3.zero; Vector3 lookAt = motor.transform.position + Vector3.up * 0.6f;
            var gustLog = new List<string>();
            world.OnGust += g => gustLog.Add($"gust|{world.Time:F3}|{g:F3}");
            bool risen = false;
            for (int i = 0; i < n; i++)
            {
                float t = i * dt;
                if (!risen && t > 3.0f) { motor.Rise(); risen = true; }
                if (t > 6.2f) motor.autopilot = true;
                motor.autoSpeed = (t > 30f && t < 42f) ? 3.4f : 1.35f;        // a run across the open moor shows the cloak's physics
                AsthiSfx.Clock = t;
                motor.Tick(dt);
                var fwd = motor.transform.forward;
                Vector3 want = t < 6.0f ? world.eye : motor.transform.position - fwd * 3.7f + Vector3.up * 2.05f;
                want.y = Mathf.Max(want.y, MeadowWorld.Height(want.x, want.z) + 1.4f);
                camPos = Vector3.SmoothDamp(camPos, want, ref camVel, 1.2f, 5f, dt);
                lookAt = Vector3.Lerp(lookAt, motor.transform.position + Vector3.up * 0.8f + fwd * 2.2f, 1f - Mathf.Exp(-dt * 1.6f));
                cam.transform.position = camPos;
                cam.transform.rotation = Quaternion.LookRotation(lookAt - camPos);
                world.Tick(dt);
                foreach (var bb in Object.FindObjectsOfType<AsthiBillboard>()) bb.Face(cam.transform);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false);
                File.WriteAllBytes($"{dir}/f_{i:D5}.jpg", tex.EncodeToJPG(93));
            }
            cam.targetTexture = null; RenderTexture.active = null;
            AsthiSfx.SaveLog("C:/Dev/work/preview/Meadow_audio.log");
            File.WriteAllLines("C:/Dev/work/preview/Meadow_events.log", gustLog);
            AsthiSfx.PreviewMode = false;
            Debug.Log($"[ASTHI] meadow preview: {n} frames, pilgrim at {motor.transform.position}");
        }
    }

    static class SeqExt
    {
        public static IEnumerable<string> Concat(this List<string> a, List<string> b) { foreach (var x in a) yield return x; foreach (var x in b) yield return x; }
    }
}
