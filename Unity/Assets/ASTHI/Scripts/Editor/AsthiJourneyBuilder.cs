// The journey beyond the moor (v0.5), all one continuous world:
//   the shrine (image 20): a stone colonnade at the foot of a steep shrub hill, a dark court behind it where the staff is planted
//   -> a slot gorge through the hill -> a ledge over the sunken basin -> stone stairs -> the maze (image 21), entered at the red pillar
//   -> the maze exit -> the dark sand plain -> the door of light (image 29).
// Plus cairns on the moor, the far tower, the golden bees, subtitles, the fade, and the MeadowDirector that runs it.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = Asthi.EditorTools.AsthiSceneBuilder;
using WB = Asthi.EditorTools.AsthiWorldBuilder;
using MB = Asthi.EditorTools.AsthiMeadowBuilder;

namespace Asthi.EditorTools
{
    public static class AsthiJourneyBuilder
    {
        const string A = "Assets/ASTHI";
        const string SH = A + "/Art/Shrine";
        const string W5 = A + "/Art/World5";
        const string M = A + "/Art/Meadow";

        [System.Serializable] public class P3 { public float x, y, z; public Vector3 V => new Vector3(x, y, z); }
        [System.Serializable] public class Wall { public float x0, z0, x1, z1; }
        [System.Serializable] public class Rect4 { public float x0, x1, z0, z1; }
        [System.Serializable] public class Basin { public float x0, x1, z0, z1, floor; }
        [System.Serializable] public class Stairs { public float x, z0, z1, w, y0, y1; }
        [System.Serializable] public class Maze
        {
            public float x0, z0, cell, corridor, thick, height, size, floor; public int n, seed, entrance, exitCol;
            public Wall[] blocks, walls; public int[] wallsH, wallsV; public P3[] solution; public P3 gate, exit;
        }
        [System.Serializable] public class TreeP { public float x, y, z, s; public int fir; }
        [System.Serializable] public class TunnelP { public float x, z0, z1, w, h, y, bend; }
        [System.Serializable] public class JLayout
        {
            public P3 pilgrim_start, shrine, plant, ledge, overlook, beam, door, tower; public float forecourt_y, bound;
            public float[] pillars; public Rect4 court; public P3[] path, gorge; public Stairs stairs; public Basin basin; public Maze maze;
            public TreeP[] court_trees, cairns; public TunnelP tunnel;
        }

        public const float PillarH = 3.25f;

        // ---------------------------------------------------------------- helpers
        static void TexRepeat(string path, bool srgb, bool normal, int max = 1024)
        {
            B.Tex(path, max, srgb, true, TextureImporterFormat.ASTC_6x6, TextureImporterFormat.DXT5, false);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.wrapMode = TextureWrapMode.Repeat;
            if (normal) ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }

        static Material StoneMat(string name, Color tint)
        {
            foreach (var f in new[] { "/stone_diff.jpg", "/stone_nor_gl.png", "/stone_rough.jpg" })
                TexRepeat(SH + f, f.Contains("diff"), f.Contains("nor"), 2048);
            var m = B.Mat(name, "ASTHI/MeadowProp");
            m.SetTexture("_Albedo", B.T(SH + "/stone_diff.jpg")); m.SetTexture("_Normal", B.T(SH + "/stone_nor_gl.png"));
            m.SetTexture("_Rough", B.T(SH + "/stone_rough.jpg")); m.SetTexture("_Metal", null); m.SetTexture("_Emis", null);
            m.SetColor("_Tint", tint); m.SetFloat("_Cutoff", 0f); m.SetFloat("_EmisLevel", 0f); m.SetFloat("_NearFade", 0f);
            EditorUtility.SetDirty(m); return m;
        }

        /// Stone from a Poly Haven CC0 set in Art/World5 (diff / nor_gl / rough).
        static Material RockMat(string name, string set, Color tint)
        {
            TexRepeat($"{W5}/{set}_diff.jpg", true, false, 2048); TexRepeat($"{W5}/{set}_nor_gl.png", false, true, 2048); TexRepeat($"{W5}/{set}_rough.jpg", false, false, 1024);
            var m = B.Mat(name, "ASTHI/MeadowProp");
            m.SetTexture("_Albedo", B.T($"{W5}/{set}_diff.jpg")); m.SetTexture("_Normal", B.T($"{W5}/{set}_nor_gl.png"));
            m.SetTexture("_Rough", B.T($"{W5}/{set}_rough.jpg")); m.SetTexture("_Metal", null); m.SetTexture("_Emis", null);
            m.SetColor("_Tint", tint); m.SetFloat("_Cutoff", 0f); m.SetFloat("_EmisLevel", 0f); m.SetFloat("_NearFade", 0f);
            EditorUtility.SetDirty(m); return m;
        }

        class MeshAcc
        {
            public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>();
            public List<Color> c = new List<Color>(); public List<int> t = new List<int>();
            public int Count => v.Count;
            public GameObject Emit(string name, Transform parent, Material m, bool recalcNormals = false)
            {
                if (v.Count == 0) return null;
                var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(v); if (n.Count == v.Count) mesh.SetNormals(n); if (uv.Count == v.Count) mesh.SetUVs(0, uv);
                if (c.Count == v.Count) mesh.SetColors(c);
                mesh.SetTriangles(t, 0);
                if (recalcNormals || n.Count != v.Count) mesh.RecalculateNormals();
                mesh.RecalculateBounds(); if (uv.Count == v.Count) mesh.RecalculateTangents();
                var go = B.Obj(name, parent);
                var r = B.Renderer(go, B.SaveMesh(mesh, name), m);
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return go;
            }
            public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 nrm, Color col, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = v.Count; v.Add(a); v.Add(b); v.Add(cc); v.Add(d);
                n.Add(nrm); n.Add(nrm); n.Add(nrm); n.Add(nrm); c.Add(col); c.Add(col); c.Add(col); c.Add(col);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
        }

        /// A box with world-scaled UVs (1 UV = uvScale metres).
        static void AddBox(MeshAcc m, Vector3 c, Vector3 size, Quaternion rot, float uvScale)
        {
            Vector3 h = size * 0.5f;
            foreach (var f in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 u = Mathf.Abs(f.y) > 0.5f ? Vector3.right : Vector3.up, r = Vector3.Cross(u, f);
                Vector3 fc = Vector3.Scale(f, h); float ur = Mathf.Abs(Vector3.Dot(r, h)), uu = Mathf.Abs(Vector3.Dot(u, h));
                Vector3 P(float sx, float sy) => c + rot * (fc + r * (sx * ur) + u * (sy * uu));
                Vector2 U(Vector3 w) => new Vector2(Vector3.Dot(w, rot * r), Vector3.Dot(w, rot * u)) / uvScale;
                Vector3 a = P(-1, -1), b = P(-1, 1), cc = P(1, 1), d = P(1, -1);
                m.Quad(a, b, cc, d, rot * f, Color.white, U(a), U(b), U(cc), U(d));
            }
        }

        static float Hash(float x, float z) { float h = Mathf.Sin(x * 127.1f + z * 311.7f) * 43758.5453f; return h - Mathf.Floor(h); }
        static float VNoise(float x, float z)
        {
            float ix = Mathf.Floor(x), iz = Mathf.Floor(z), fx = x - ix, fz = z - iz;
            fx = fx * fx * (3 - 2 * fx); fz = fz * fz * (3 - 2 * fz);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iz), Hash(ix + 1, iz), fx), Mathf.Lerp(Hash(ix, iz + 1), Hash(ix + 1, iz + 1), fx), fz);
        }

        /// A weathered stone slab: a subdivided box whose surface is pushed by noise (chipped, uneven, never a perfect box).
        static void AddSlab(MeshAcc m, Vector3 c, Vector3 size, float rough, int seed)
        {
            int nx = Mathf.Max(2, Mathf.CeilToInt(size.x / 0.25f)), ny = Mathf.Max(2, Mathf.CeilToInt(size.y / 0.2f)), nz = Mathf.Max(2, Mathf.CeilToInt(size.z / 0.25f));
            Vector3 h = size * 0.5f;
            void Face(Vector3 o, Vector3 du, Vector3 dv, int nu, int nv, Vector3 nrm)
            {
                int b = m.v.Count;
                for (int j = 0; j <= nv; j++)
                    for (int i = 0; i <= nu; i++)
                    {
                        Vector3 p = o + du * (i / (float)nu) + dv * (j / (float)nv);
                        float e = VNoise(p.x * 1.7f + seed, p.y * 1.7f + p.z * 1.3f) * 0.6f + VNoise(p.x * 5.1f, p.z * 5.3f + p.y * 4.7f + seed) * 0.4f;
                        // chipped arrises: corners and edges lose more stone
                        Vector3 lp = p - c; float edge = Mathf.Max(Mathf.Abs(lp.x) / h.x, Mathf.Max(Mathf.Abs(lp.y) / h.y, Mathf.Abs(lp.z) / h.z));
                        float chip = Mathf.Pow(Mathf.Clamp01((edge - 0.82f) / 0.18f), 2f) * (0.4f + 0.6f * e);
                        p -= nrm * (rough * (e - 0.35f) + chip * rough * 2.2f);
                        m.v.Add(p); m.n.Add(nrm); m.c.Add(Color.white);
                        m.uv.Add(new Vector2(Vector3.Dot(p, du.normalized), Vector3.Dot(p, dv.normalized)) / 2.4f);
                    }
                for (int j = 0; j < nv; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int a = b + j * (nu + 1) + i;
                        m.t.AddRange(new[] { a, a + nu + 1, a + nu + 2, a, a + nu + 2, a + 1 });
                    }
            }
            Face(c + new Vector3(-h.x, -h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, size.y, 0), nx, ny, Vector3.back);
            Face(c + new Vector3(h.x, -h.y, h.z), new Vector3(-size.x, 0, 0), new Vector3(0, size.y, 0), nx, ny, Vector3.forward);
            Face(c + new Vector3(-h.x, h.y, -h.z), new Vector3(size.x, 0, 0), new Vector3(0, 0, size.z), nx, nz, Vector3.up);
            Face(c + new Vector3(-h.x, -h.y, h.z), new Vector3(size.x, 0, 0), new Vector3(0, 0, -size.z), nx, nz, Vector3.down);
            Face(c + new Vector3(-h.x, -h.y, h.z), new Vector3(0, 0, -size.z), new Vector3(0, size.y, 0), nz, ny, Vector3.left);
            Face(c + new Vector3(h.x, -h.y, -h.z), new Vector3(0, 0, size.z), new Vector3(0, size.y, 0), nz, ny, Vector3.right);
        }

        static Renderer GlowQuad(string name, Transform parent, Color c, float intensity, int mode, Vector3 pos, Vector3 scale, Quaternion rot)
        {
            var m = B.Mat("M_glow_" + name, "ASTHI/MeadowGlow");
            m.SetColor("_Color", c); m.SetFloat("_Intensity", intensity); m.SetFloat("_Mode", mode); EditorUtility.SetDirty(m);
            var go = B.Obj(name, parent);
            go.transform.SetPositionAndRotation(pos, rot); go.transform.localScale = scale;
            var q = new Mesh { name = "GlowQuad01" };
            q.vertices = new[] { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(-0.5f, 1, 0), new Vector3(0.5f, 1, 0) };
            q.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            q.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            q.triangles = new[] { 0, 2, 1, 1, 2, 3 }; q.RecalculateBounds();
            var r = B.Renderer(go, B.SaveMesh(q, "GlowQuad_" + name), m);
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        // ---------------------------------------------------------------- card foliage in distance-thinned chunks (same as the meadow grass)
        class CardField
        {
            public readonly Dictionary<Vector2Int, (MB.Builder b0, MB.Builder b1, Vector3 origin)> chunks = new Dictionary<Vector2Int, (MB.Builder, MB.Builder, Vector3)>();
            public float size = 8f; int k;
            public void Add(Vector3 rootW, MB.Card card, float h, float yaw, int planes, int segs, float phase, float stiff, Color tint, float glint, System.Random rnd, bool cap)
            {
                var key = new Vector2Int(Mathf.FloorToInt(rootW.x / size), Mathf.FloorToInt(rootW.z / size));
                if (!chunks.TryGetValue(key, out var ch))
                    ch = chunks[key] = (new MB.Builder(), new MB.Builder(), new Vector3((key.x + 0.5f) * size, rootW.y, (key.y + 0.5f) * size));
                k++;
                float rank = k % 3 == 0 ? (float)rnd.NextDouble() * 0.333f : 0.333f + (float)rnd.NextDouble() * 0.667f;
                var local = rootW - ch.origin;
                ch.b0.Tuft(local, card, h, yaw, planes, segs, phase, stiff, tint, glint, rnd, cap, rank);
                if (k % 3 == 0) ch.b1.Tuft(local, card, h, yaw, planes, 1, phase, stiff, tint, glint, rnd, cap, rank);
            }
            public int Emit(string name, Transform parent, Material mat)
            {
                var gr = B.Obj(name, parent).transform; int n = 0;
                foreach (var kv in chunks)
                {
                    var (b0, b1, o) = kv.Value; if (b0.v.Count == 0) continue;
                    string id = $"{name}_{kv.Key.x}_{kv.Key.y}";
                    var go = B.Obj(id, gr); go.transform.position = o;
                    var r0 = B.Renderer(B.Obj("LOD0", go.transform), B.SaveMesh(b0.Make(id + "_0"), id + "_0"), mat);
                    var lods = new List<LOD> { new LOD(0.13f, new Renderer[] { r0 }) };
                    if (b1.v.Count > 0) { var r1 = B.Renderer(B.Obj("LOD1", go.transform), B.SaveMesh(b1.Make(id + "_1"), id + "_1"), mat); lods.Add(new LOD(0.07f, new Renderer[] { r1 })); }
                    var lg = go.AddComponent<LODGroup>(); lg.SetLODs(lods.ToArray()); lg.fadeMode = LODFadeMode.None; lg.RecalculateBounds();
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
                    n++;
                }
                return n;
            }
        }

        // ================================================================ build
        public static void Build(Transform root, MeadowWorld world, AsthiPilgrimMotor motor, Transform staff, Camera cam)
        {
            var L = JsonUtility.FromJson<JLayout>(File.ReadAllText(A + "/Resources/Data/meadow_layout.json"));
            var j = B.Obj("Journey", root).transform;
            foreach (var k in new[] { "hedge_top", "hedge_side", "sand" }) { TexRepeat($"{W5}/{k}_albedo.png", true, false); TexRepeat($"{W5}/{k}_normal.png", false, true); }
            MB.Foliage(W5 + "/shrubs_atlas.png", 2048, TextureImporterFormat.ASTC_5x5, 0.45f);
            var grassAtlas = JsonUtility.FromJson<MB.Atlas>(File.ReadAllText(M + "/meadow_atlas.json"));
            var shrubAtlas = JsonUtility.FromJson<MB.Atlas>(File.ReadAllText(W5 + "/shrubs_atlas.json"));
            var grassMat = AssetDatabase.LoadAssetAtPath<Material>(A + "/Generated/M_meadow_grass.mat") ?? B.Mat("M_meadow_grass", "ASTHI/MeadowGrass");
            var shrubMat = B.Mat("M_shrubs", "ASTHI/MeadowGrass");
            shrubMat.SetTexture("_Atlas", B.T(W5 + "/shrubs_atlas.png")); shrubMat.SetFloat("_Cutoff", 0.45f); shrubMat.SetFloat("_Far", 60f); shrubMat.SetFloat("_Bright", 1f);
            EditorUtility.SetDirty(shrubMat);
            List<MB.Card> Kind(MB.Atlas at, params string[] kinds) { var l = new List<MB.Card>(); foreach (var c in at.cards) if (System.Array.IndexOf(kinds, c.kind) >= 0) l.Add(c); return l; }
            var rnd = new System.Random(505);
            float fy = L.forecourt_y; Vector3 S0 = L.shrine.V;

            // ============================================================ the shrine (image 20)
            var sh = B.Obj("Shrine", j).transform;
            var pillarMat = MB.PropMatFrom("M_shrine_pillar", SH + "/shrine_pillar_albedo.png", SH + "/shrine_pillar_normal.png");
            pillarMat.SetFloat("_NearFade", 0f); pillarMat.SetColor("_Tint", new Color(0.55f, 0.56f, 0.58f)); pillarMat.SetFloat("_Desat", 0.8f); EditorUtility.SetDirty(pillarMat);
            foreach (var path in new[] { SH + "/shrine_pillar_albedo.png", SH + "/shrine_pillar_normal.png" })
            {
                B.Tex(path, 2048, !path.Contains("normal"), true, TextureImporterFormat.ASTC_5x5, TextureImporterFormat.DXT5, false);
                if (path.Contains("normal")) { var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            }
            var mi = (ModelImporter)AssetImporter.GetAtPath(SH + "/shrine_pillar.fbx"); mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport();
            var pillarSrc = AssetDatabase.LoadAssetAtPath<GameObject>(SH + "/shrine_pillar.fbx");
            float[] prot = { 0f, 90f, 180f, 270f, 90f, 0f };
            for (int i = 0; i < L.pillars.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pillarSrc, sh);
                go.name = "Pillar" + i;
                go.transform.position = new Vector3(L.pillars[i], fy - 0.06f, S0.z + 0.05f);
                go.transform.rotation = Quaternion.Euler(0, prot[i % prot.Length], (i == 0 ? 1.2f : i == 5 ? -0.8f : 0f)) * pillarSrc.transform.localRotation;
                go.transform.localScale = Vector3.one;
                var rr = go.GetComponentInChildren<Renderer>();
                float hNow = rr ? rr.bounds.size.y : PillarH;
                go.transform.localScale = Vector3.one * (PillarH / Mathf.Max(hNow, 0.1f));
                var b = go.GetComponentInChildren<Renderer>().bounds;
                go.transform.position += new Vector3(0, fy - 0.06f - b.min.y, 0);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = pillarMat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            }
            var stone = RockMat("M_shrine_stone", "rock_boulder_dry", new Color(0.34f, 0.34f, 0.34f));
            var lin = new MeshAcc();
            float span = (L.pillars[L.pillars.Length - 1] - L.pillars[0]) + 2.4f;
            AddSlab(lin, new Vector3(S0.x, fy + PillarH + 0.30f, S0.z + 0.05f), new Vector3(span, 0.62f, 1.05f), 0.035f, 3);
            AddSlab(lin, new Vector3(S0.x + 0.6f, fy + PillarH + 0.82f, S0.z + 0.65f), new Vector3(span - 1.2f, 0.45f, 1.3f), 0.05f, 7);    // packed stone behind/over the beam
            lin.Emit("Lintel", sh, stone, true);
            // the portico hall under the hill (image 20: darkness and foliage behind the pillars, the golden cross within)
            {
                var hall = new MeshAcc(); var C = L.court; float hy = fy, top = fy + PillarH + 0.05f;
                var hallMat = RockMat("M_hall", "castle_wall_slates", new Color(0.10f, 0.097f, 0.094f));
                AddSlab(hall, new Vector3(S0.x, top + 0.35f, (C.z0 + C.z1) * 0.5f + 0.3f), new Vector3(C.x1 - C.x0 + 0.6f, 0.7f, C.z1 - C.z0 + 0.6f), 0.05f, 21);    // ceiling
                AddSlab(hall, new Vector3(C.x0 - 0.3f, hy + 2f, (C.z0 + C.z1) * 0.5f + 0.3f), new Vector3(0.6f, 4.4f, C.z1 - C.z0 + 0.6f), 0.06f, 23);           // side walls
                AddSlab(hall, new Vector3(C.x1 + 0.3f, hy + 2f, (C.z0 + C.z1) * 0.5f + 0.3f), new Vector3(0.6f, 4.4f, C.z1 - C.z0 + 0.6f), 0.06f, 25);
                float tw = L.tunnel != null ? L.tunnel.w * 0.5f + 0.05f : 1.45f;
                AddSlab(hall, new Vector3((C.x0 + S0.x - tw) * 0.5f, hy + 2f, C.z1 + 0.3f), new Vector3((S0.x - tw) - C.x0, 4.4f, 0.6f), 0.06f, 27);               // back wall, with the tunnel's mouth
                AddSlab(hall, new Vector3((C.x1 + S0.x + tw) * 0.5f, hy + 2f, C.z1 + 0.3f), new Vector3(C.x1 - (S0.x + tw), 4.4f, 0.6f), 0.06f, 29);
                AddSlab(hall, new Vector3(S0.x, hy + 3.75f, C.z1 + 0.3f), new Vector3(tw * 2f + 0.2f, 0.9f, 0.6f), 0.05f, 31);
                AddSlab(hall, new Vector3(S0.x, hy - 0.1f, (C.z0 + C.z1) * 0.5f), new Vector3(C.x1 - C.x0, 0.2f, C.z1 - C.z0), 0.02f, 33);                  // worn floor
                hall.Emit("Hall", sh, hallMat, true);
            }
            // the tunnel through the hill: an arched passage of laid slate, carved stone portals at both mouths
            var Tn = L.tunnel;
            if (Tn != null && Tn.w > 0)
            {
                var tun = new MeshAcc(); var tfl = new MeshAcc();
                float hw = Tn.w * 0.5f, wallH = Tn.h - hw;
                var prof = new List<Vector2>();
                prof.Add(new Vector2(hw, 0f)); prof.Add(new Vector2(hw, wallH * 0.5f)); prof.Add(new Vector2(hw, wallH));
                for (int k = 1; k <= 6; k++) { float a = k / 6f * Mathf.PI * 0.5f; prof.Add(new Vector2(Mathf.Cos(a) * hw, wallH + Mathf.Sin(a) * hw)); }
                var full = new List<Vector2>(); for (int k = prof.Count - 1; k >= 0; k--) full.Add(new Vector2(-prof[k].x, prof[k].y)); for (int k = 1; k < prof.Count; k++) full.Add(prof[k]);
                float z0 = Tn.z0 - 0.5f, z1 = Tn.z1 + 0.5f; int nzs = Mathf.CeilToInt((z1 - z0) / 0.5f);
                var len = new float[full.Count]; for (int k = 1; k < full.Count; k++) len[k] = len[k - 1] + Vector2.Distance(full[k], full[k - 1]);
                for (int zi = 0; zi <= nzs; zi++)
                    for (int k = 0; k < full.Count; k++)
                    {
                        float z = Mathf.Lerp(z0, z1, zi / (float)nzs);
                        var q = full[k]; Vector3 inward = new Vector3(-q.x, -(q.y - wallH), 0).normalized; if (q.y < wallH) inward = new Vector3(-Mathf.Sign(q.x), 0, 0);
                        float nse = (VNoise(q.x * 3f + z * 2.1f, q.y * 3f) - 0.5f) * 0.09f;
                        float cxz = Tn.bend * Mathf.Sin(Mathf.PI * Mathf.Clamp01((z - Tn.z0) / (Tn.z1 - Tn.z0)));
                        var pos = new Vector3(Tn.x + cxz + q.x, Tn.y + q.y, z) - inward * nse;
                        tun.v.Add(pos); tun.n.Add(inward); tun.c.Add(Color.white); tun.uv.Add(new Vector2(len[k] / 1.6f, z / 1.6f));
                    }
                int pw = full.Count;
                for (int zi = 0; zi < nzs; zi++) for (int k = 0; k < pw - 1; k++)
                { int a = zi * pw + k; tun.t.AddRange(new[] { a, a + pw + 1, a + 1, a, a + pw, a + pw + 1 }); }
                tun.Emit("Tunnel", sh, RockMat("M_tunnel", "castle_wall_slates", new Color(0.42f, 0.41f, 0.40f)), true);
                for (float fz0 = z0; fz0 < z1; fz0 += 2f)
                {
                    float zc = Mathf.Min(fz0 + 1f, z1), cxz = Tn.bend * Mathf.Sin(Mathf.PI * Mathf.Clamp01((zc - Tn.z0) / (Tn.z1 - Tn.z0)));
                    AddSlab(tfl, new Vector3(Tn.x + cxz, Tn.y - 0.12f, zc), new Vector3(Tn.w + 0.6f, 0.24f, 2.1f), 0.015f, 77 + (int)fz0);
                }
                foreach (var mz0 in new[] { Tn.z0 - 0.15f, Tn.z1 + 0.15f })
                {
                    AddSlab(tfl, new Vector3(Tn.x - hw - 0.4f, Tn.y + 1.8f, mz0), new Vector3(0.85f, 3.9f, 1.0f), 0.04f, (int)mz0);
                    AddSlab(tfl, new Vector3(Tn.x + hw + 0.4f, Tn.y + 1.8f, mz0), new Vector3(0.85f, 3.9f, 1.0f), 0.04f, (int)mz0 + 3);
                    AddSlab(tfl, new Vector3(Tn.x, Tn.y + Tn.h + 0.45f, mz0), new Vector3(Tn.w + 2.4f, 0.95f, 1.1f), 0.05f, (int)mz0 + 5);
                }
                tfl.Emit("TunnelStone", sh, RockMat("M_tunnel_portal", "rock_boulder_dry", new Color(0.12f, 0.12f, 0.12f)), true);
            }
            // the court behind the pillars: dark trees and shrubs (the foliage seen between the pillars)
            var shrubF = new CardField { size = 8f };
            var bushes = Kind(shrubAtlas, "bush"); var mounds = Kind(shrubAtlas, "mound"); var plumes = Kind(shrubAtlas, "plume");
            Color dim = new Color(1.8f, 1.85f, 1.8f), hillT = new Color(4.6f, 4.75f, 4.6f);     // calibrated: lit shrubs ~ image 20's moonlit hill
            foreach (var ct in L.court_trees)
            {
                var card = bushes[rnd.Next(bushes.Count)];
                shrubF.Add(new Vector3(ct.x, fy - 0.05f, ct.z), card, 4.2f * ct.s / 0.6f, (float)rnd.NextDouble() * 3.14f, 3, 2, (float)rnd.NextDouble(), 2.5f, dim * 0.75f, 0.2f, rnd, false);
            }
            // big dark bush in the foreground left (image 20), and shrubs along the colonnade foot
            shrubF.Add(new Vector3(S0.x - 8.6f, fy - 0.05f, S0.z - 1.6f), bushes[0], 1.9f, 0.4f, 3, 2, 0.3f, 2f, dim * 0.8f, 0.2f, rnd, false);
            shrubF.Add(new Vector3(S0.x - 7.4f, fy - 0.05f, S0.z - 0.4f), bushes[1 % bushes.Count], 1.5f, 1.4f, 3, 2, 0.6f, 2f, dim * 0.8f, 0.2f, rnd, false);
            // dark bushes spill over both ends of the colonnade (image 20), closing the bank against the sky
            foreach (float sx in new[] { -1f, 1f })
                for (int k = 0; k < 4; k++)
                    shrubF.Add(new Vector3(S0.x + sx * (8.3f + k * 0.55f), fy + 3.9f + k * 0.35f, S0.z + 0.4f + k * 0.5f), bushes[k % bushes.Count], 2.4f - k * 0.2f,
                               (float)rnd.NextDouble() * 3.14f, 3, 2, (float)rnd.NextDouble(), 2.2f, dim * 0.9f, 0.3f, rnd, false);
            // shrubs and grass on the lintel
            for (float x = L.pillars[0] - 1f; x < L.pillars[L.pillars.Length - 1] + 1f; x += 0.7f + (float)rnd.NextDouble() * 0.9f)
            {
                var card = rnd.NextDouble() < 0.7 ? mounds[rnd.Next(mounds.Count)] : bushes[rnd.Next(bushes.Count)];
                shrubF.Add(new Vector3(x, fy + PillarH + 1.0f, S0.z + 0.35f + (float)rnd.NextDouble() * 0.7f), card, 0.45f + (float)rnd.NextDouble() * 0.5f,
                           (float)rnd.NextDouble() * 3.14f, 2, 1, (float)rnd.NextDouble(), 1.6f, hillT, 0.5f, rnd, true);
            }
            // the hill: covered in heather mounds, dark bushes and feathery grass (image 20)
            var gorge = new List<Vector3>(); foreach (var g in L.gorge) gorge.Add(g.V);
            float GorgeDist(float x, float z)
            {
                float d = 1e9f;
                for (int i = 0; i < gorge.Count - 1; i++)
                {
                    Vector2 a = new Vector2(gorge[i].x, gorge[i].z), c = new Vector2(gorge[i + 1].x, gorge[i + 1].z), q = new Vector2(x, z);
                    Vector2 ab = c - a; float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    d = Mathf.Min(d, Vector2.Distance(q, a + ab * t));
                }
                return d;
            }
            int hillShrubs = 0;
            for (float z = S0.z - 7f; z < L.ledge.z + 2f; z += 0.5f)
                for (float x = S0.x - 38f; x < S0.x + 38f; x += 0.5f)
                {
                    float px = x + ((float)rnd.NextDouble() - 0.5f) * 0.8f, pz = z + ((float)rnd.NextDouble() - 0.5f) * 0.8f;
                    float y = MeadowWorld.Height(px, pz);
                    if (y < fy + 0.35f) continue;                                    // forecourt, hall, ledge: not here
                    if (pz > L.ledge.z - 2.5f) continue;                             // the hill ends at the ledge
                    if (pz < S0.z + 0.3f && Mathf.Abs(px - S0.x) < 9.2f) continue;   // the colonnade's own face
                    if (px > L.court.x0 - 0.4f && px < L.court.x1 + 0.4f && pz > L.court.z0 - 0.5f && pz < L.court.z1 + 0.5f && y < fy + 4.7f) continue;
                    if (L.tunnel != null && Mathf.Abs(px - L.tunnel.x) < L.tunnel.w * 0.5f + 1.6f && y < L.tunnel.y + L.tunnel.h + 1.6f) continue;
                    float slope = Mathf.Max(Mathf.Abs(MeadowWorld.Height(px + 0.5f, pz) - MeadowWorld.Height(px - 0.5f, pz)), Mathf.Abs(MeadowWorld.Height(px, pz + 0.5f) - MeadowWorld.Height(px, pz - 0.5f)));
                    if (slope > 3.2f) continue;
                    float dens = 0.8f;
                    if (rnd.NextDouble() > dens) continue;
                    double r = rnd.NextDouble();
                    var card = r < 0.62 ? mounds[rnd.Next(mounds.Count)] : bushes[rnd.Next(bushes.Count)];
                    float hgt = Mathf.Lerp(card.height_m[0], card.height_m[1], (float)rnd.NextDouble()) * (r < 0.62 ? 0.8f : 0.75f);
                    shrubF.Add(new Vector3(px, y - 0.08f, pz), card, hgt, (float)rnd.NextDouble() * 3.14f, 2, 1, (float)rnd.NextDouble(), 2.0f,
                               hillT * (0.8f + 0.35f * (float)rnd.NextDouble()), 0.6f, rnd, r < 0.55);
                    hillShrubs++;
                }
            // the far tower on the hill (image 20, upper left): black against the sky, two faint windows
            var tower = new MeshAcc(); var tp = L.tower.V;
            AddSlab(tower, tp + new Vector3(0, 13f, 0), new Vector3(3.4f, 28f, 3.4f), 0.08f, 11);
            AddSlab(tower, tp + new Vector3(0, 27.2f, 0), new Vector3(4.0f, 1.0f, 4.0f), 0.08f, 13);
            tower.Emit("Tower", sh, StoneMat("M_tower", new Color(0.05f, 0.05f, 0.055f)), true);
            GlowQuad("TowerWin1", sh, new Color(1f, 0.62f, 0.32f), 0.55f, 2, tp + new Vector3(-0.6f, 22.0f, -1.76f), new Vector3(0.28f, 0.9f, 1f), Quaternion.identity);
            GlowQuad("TowerWin2", sh, new Color(1f, 0.62f, 0.32f), 0.45f, 2, tp + new Vector3(0.5f, 22.4f, -1.76f), new Vector3(0.28f, 0.9f, 1f), Quaternion.identity);
            Debug.Log($"[ASTHI] shrine: {L.pillars.Length} pillars, {hillShrubs} hill shrubs");

            // ============================================================ the stairs down the cliff
            var st = new MeshAcc(); var S = L.stairs;
            int steps = Mathf.RoundToInt((S.y0 - S.y1) / 0.2f);
            for (int i = 0; i < steps; i++)
            {
                float t0 = i / (float)steps, t1 = (i + 1) / (float)steps;
                float z0 = Mathf.Lerp(S.z0, S.z1, t0), z1 = Mathf.Lerp(S.z0, S.z1, t1);
                float top = Mathf.Lerp(S.y0, S.y1, t1) + 0.02f;
                float w = S.w + ((float)rnd.NextDouble() - 0.5f) * 0.15f;
                AddSlab(st, new Vector3(S.x + ((float)rnd.NextDouble() - 0.5f) * 0.06f, top - 0.25f, (z0 + z1) * 0.5f + 0.04f), new Vector3(w, 0.5f, (z1 - z0) + 0.1f), 0.02f, i);
            }
            st.Emit("Stairs", j, RockMat("M_stairs", "rock_boulder_dry", new Color(0.5f, 0.5f, 0.5f)), true);

            // ============================================================ the basin floor (frozen soil -> the sand of the plain)
            var Bs = L.basin; var mz = L.maze;
            var groundMat = B.Mat("M_basin_ground", "ASTHI/MeadowGround5");
            groundMat.SetTexture("_Frost", B.T(W5 + "/hedge_top_albedo.png")); groundMat.SetTexture("_FrostN", B.T(W5 + "/hedge_top_normal.png"));
            groundMat.SetTexture("_Sand", B.T(W5 + "/sand_albedo.png")); groundMat.SetTexture("_SandN", B.T(W5 + "/sand_normal.png"));
            float exitZ = mz.z0 + mz.size;
            groundMat.SetVector("_SandZ", new Vector4(exitZ + 2f, exitZ + 9f, 0, 0));
            groundMat.SetColor("_FrostTint", new Color(0.17f, 0.165f, 0.17f)); groundMat.SetColor("_SandTint", new Color(0.56f, 0.48f, 0.37f));
            groundMat.SetFloat("_TileFrost", 1.3f); groundMat.SetFloat("_TileSand", 1.6f); groundMat.SetFloat("_SandBump", 2.4f);
            EditorUtility.SetDirty(groundMat);
            var gacc = new MeshAcc();
            float gstep = 2f;
            int gnx = Mathf.CeilToInt((Bs.x1 - Bs.x0) / gstep), gnz = Mathf.CeilToInt((Bs.z1 - Bs.z0) / gstep);
            for (int zi = 0; zi <= gnz; zi++) for (int xi = 0; xi <= gnx; xi++)
            {
                float x = Bs.x0 + xi * gstep, z = Bs.z0 + zi * gstep;
                gacc.v.Add(new Vector3(x, Bs.floor + 0.01f + (VNoise(x * 0.3f, z * 0.3f) - 0.5f) * 0.08f, z)); gacc.n.Add(Vector3.up);
            }
            for (int zi = 0; zi < gnz; zi++) for (int xi = 0; xi < gnx; xi++)
            { int a = zi * (gnx + 1) + xi; gacc.t.AddRange(new[] { a, a + gnx + 1, a + gnx + 2, a, a + gnx + 2, a + 1 }); }
            gacc.Emit("BasinFloor", j, groundMat, true);

            // ============================================================ the maze: frosted clipped hedges (image 21)
            var hedgeMat = B.Mat("M_maze_hedge", "ASTHI/MeadowHedge");
            var fuzzMat = B.Mat("M_maze_hedge_fuzz", "ASTHI/MeadowHedge");
            foreach (var hm in new[] { hedgeMat, fuzzMat })
            {
                hm.SetTexture("_Top", B.T(W5 + "/hedge_top_albedo.png")); hm.SetTexture("_TopN", B.T(W5 + "/hedge_top_normal.png"));
                hm.SetTexture("_Side", B.T(W5 + "/hedge_side_albedo.png")); hm.SetTexture("_SideN", B.T(W5 + "/hedge_side_normal.png"));
                hm.SetFloat("_TileTop", 2.6f); hm.SetFloat("_TileSide", 1.25f); hm.SetFloat("_Floor", mz.floor); hm.SetFloat("_Height", mz.height);
                hm.SetFloat("_Frost", 2.7f); hm.SetFloat("_Bump", 1.5f); hm.SetColor("_Tint", hm == fuzzMat ? new Color(1.4f, 1.42f, 1.5f) : new Color(0.92f, 0.93f, 1.0f));
                hm.SetFloat("_Mode", hm == fuzzMat ? 1f : 0f); hm.SetFloat("_Cut", 0.42f);
                EditorUtility.SetDirty(hm);
            }
            var mzT = B.Obj("Maze", j).transform;
            var bodies = new Dictionary<Vector2Int, MeshAcc>(); var fuzz = new Dictionary<Vector2Int, MeshAcc>();
            MeshAcc Acc(Dictionary<Vector2Int, MeshAcc> d, float x, float z)
            {
                var k = new Vector2Int(Mathf.FloorToInt((x - mz.x0) / 14f), Mathf.FloorToInt((z - mz.z0) / 14f));
                if (!d.TryGetValue(k, out var a)) a = d[k] = new MeshAcc();
                return a;
            }
            const float R = 0.34f;             // rounded clip of the top edges
            foreach (var bl in mz.blocks)
            {
                float x0 = bl.x0, x1 = bl.x1, z0 = bl.z0, z1 = bl.z1, H = mz.height + (Hash(x0, z0) - 0.5f) * 0.1f;
                var body = Acc(bodies, (x0 + x1) * 0.5f, (z0 + z1) * 0.5f); var fz = Acc(fuzz, (x0 + x1) * 0.5f, (z0 + z1) * 0.5f);
                float TopY(float x, float z)
                {
                    float e = Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(z - z0, z1 - z));
                    float k = Mathf.Clamp01(1f - e / R);
                    float round = R - Mathf.Sqrt(Mathf.Max(0f, R * R - (k * R) * (k * R)));        // circular profile into the edge
                    return mz.floor + H - round * 0.95f + (VNoise(x * 0.75f, z * 0.75f) - 0.5f) * 0.28f + (VNoise(x * 2.4f, z * 2.4f) - 0.5f) * 0.1f + (VNoise(x * 7f, z * 7f) - 0.5f) * 0.025f;
                }
                // top grid (shared vertices: smooth normals over the rounded clip)
                int nx = Mathf.Max(2, Mathf.CeilToInt((x1 - x0) / 0.42f)), nz = Mathf.Max(2, Mathf.CeilToInt((z1 - z0) / 0.42f));
                int tb = body.v.Count, sb = fz.v.Count;
                for (int zi = 0; zi <= nz; zi++) for (int xi = 0; xi <= nx; xi++)
                {
                    float x = Mathf.Lerp(x0, x1, xi / (float)nx), z = Mathf.Lerp(z0, z1, zi / (float)nz);
                    // the clipped edge bulges out a touch (no razor-straight walls)
                    float ex = Mathf.Min(xi, nx - xi) == 0 ? (xi == 0 ? -0.03f : 0.03f) : 0f, ez = Mathf.Min(zi, nz - zi) == 0 ? (zi == 0 ? -0.03f : 0.03f) : 0f;
                    var p = new Vector3(x + ex, TopY(x, z), z + ez);
                    body.v.Add(p); body.n.Add(Vector3.up); body.c.Add(Color.white); body.uv.Add(new Vector2(-5, -5));
                    fz.v.Add(p + Vector3.up * 0.06f); fz.n.Add(Vector3.up); fz.c.Add(new Color((float)rnd.NextDouble(), 0, 0, 1f)); fz.uv.Add(new Vector2(-5, -5));
                }
                int sb2 = fz.v.Count;
                for (int zi = 0; zi <= nz; zi++) for (int xi = 0; xi <= nx; xi++) { var p = body.v[tb + zi * (nx + 1) + xi]; fz.v.Add(p + Vector3.up * 0.13f); fz.n.Add(Vector3.up); fz.c.Add(new Color((float)rnd.NextDouble(), 0, 0, 0.75f)); fz.uv.Add(new Vector2(-5, -5)); }
                for (int zi = 0; zi < nz; zi++) for (int xi = 0; xi < nx; xi++) { int a2 = zi * (nx + 1) + xi; fz.t.AddRange(new[] { sb2 + a2, sb2 + a2 + nx + 1, sb2 + a2 + nx + 2, sb2 + a2, sb2 + a2 + nx + 2, sb2 + a2 + 1 }); }
                for (int zi = 0; zi < nz; zi++) for (int xi = 0; xi < nx; xi++)
                {
                    int a = zi * (nx + 1) + xi;
                    body.t.AddRange(new[] { tb + a, tb + a + nx + 1, tb + a + nx + 2, tb + a, tb + a + nx + 2, tb + a + 1 });
                    fz.t.AddRange(new[] { sb + a, sb + a + nx + 1, sb + a + nx + 2, sb + a, sb + a + nx + 2, sb + a + 1 });
                }
                // sides: from the floor up to the rounded edge, gently bulging; fringe cards along every top edge
                void Side(Vector3 a, Vector3 b, Vector3 outN)
                {
                    float len = Vector3.Distance(a, b); int ns = Mathf.Max(1, Mathf.CeilToInt(len / 0.6f));
                    int rows = 4; int b0 = body.v.Count;
                    for (int r = 0; r <= rows; r++)
                        for (int s = 0; s <= ns; s++)
                        {
                            var q = Vector3.Lerp(a, b, s / (float)ns);
                            float topY = TopY(Mathf.Clamp(q.x, x0 + 0.001f, x1 - 0.001f), Mathf.Clamp(q.z, z0 + 0.001f, z1 - 0.001f));
                            float fr = r / (float)rows;
                            float y = Mathf.Lerp(mz.floor - 0.05f, topY, fr);
                            float bulge = Mathf.Sin(fr * Mathf.PI) * 0.06f + (VNoise(q.x * 1.3f + q.z * 1.2f, y * 1.5f) - 0.5f) * 0.16f + (VNoise(q.x * 4f + q.z * 3.7f, y * 4f) - 0.5f) * 0.05f - (1f - fr) * 0.06f;
                            body.v.Add(new Vector3(q.x, y, q.z) + outN * (0.03f + bulge)); body.n.Add(outN); body.c.Add(Color.white); body.uv.Add(new Vector2(-5, -5));
                        }
                    for (int r = 0; r < rows; r++)
                        for (int s = 0; s < ns; s++)
                        {
                            int i0 = b0 + r * (ns + 1) + s;
                            body.t.AddRange(new[] { i0, i0 + ns + 1, i0 + ns + 2, i0, i0 + ns + 2, i0 + 1 });
                        }
                    // a frost-fuzz shell over the face (the hedge's silhouette is soft, like image 21)
                    int f0 = fz.v.Count;
                    for (int r = 0; r <= rows; r++) for (int s = 0; s <= ns; s++) { var bv = body.v[b0 + r * (ns + 1) + s]; fz.v.Add(bv + outN * 0.07f); fz.n.Add(outN); fz.c.Add(new Color((float)rnd.NextDouble(), 0, 0, 0.6f)); fz.uv.Add(new Vector2(-5, -5)); }
                    for (int r = 0; r < rows; r++) for (int s = 0; s < ns; s++) { int i0 = f0 + r * (ns + 1) + s; fz.t.AddRange(new[] { i0, i0 + ns + 1, i0 + ns + 2, i0, i0 + ns + 2, i0 + 1 }); }
                    // fringe: bristly cards leaning out over the corridor, rooted just below the clipped edge
                    int nf = Mathf.Max(1, Mathf.CeilToInt(len / 0.55f));
                    for (int s = 0; s < nf; s++)
                    {
                        var qa = Vector3.Lerp(a, b, s / (float)nf); var qb = Vector3.Lerp(a, b, (s + 1) / (float)nf);
                        float ya = TopY(Mathf.Clamp(qa.x, x0 + 0.01f, x1 - 0.01f), Mathf.Clamp(qa.z, z0 + 0.01f, z1 - 0.01f));
                        float yb = TopY(Mathf.Clamp(qb.x, x0 + 0.01f, x1 - 0.01f), Mathf.Clamp(qb.z, z0 + 0.01f, z1 - 0.01f));
                        float h = 0.27f + (float)rnd.NextDouble() * 0.1f;
                        Vector3 lean = (outN * 0.6f + Vector3.up).normalized * h;
                        Vector3 baseOff = outN * 0.02f - Vector3.up * 0.14f;
                        float u0 = s * 0.55f, u1 = (s + 1) * 0.55f; float ph = (float)rnd.NextDouble();
                        int i0 = fz.v.Count;
                        fz.v.Add(new Vector3(qa.x, ya, qa.z) + baseOff); fz.v.Add(new Vector3(qb.x, yb, qb.z) + baseOff);
                        fz.v.Add(new Vector3(qb.x, yb, qb.z) + baseOff + lean); fz.v.Add(new Vector3(qa.x, ya, qa.z) + baseOff + lean);
                        for (int q = 0; q < 4; q++) fz.n.Add((outN + Vector3.up * 0.6f).normalized);
                        fz.c.Add(new Color(ph, 0, 0, 0)); fz.c.Add(new Color(ph, 0, 0, 0)); fz.c.Add(new Color(ph, 0, 0, 1)); fz.c.Add(new Color(ph, 0, 0, 1));
                        fz.uv.Add(new Vector2(u0, 0)); fz.uv.Add(new Vector2(u1, 0)); fz.uv.Add(new Vector2(u1, 1)); fz.uv.Add(new Vector2(u0, 1));
                        fz.t.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                    }
                }
                Side(new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), Vector3.back);
                Side(new Vector3(x1, 0, z1), new Vector3(x0, 0, z1), Vector3.forward);
                Side(new Vector3(x0, 0, z1), new Vector3(x0, 0, z0), Vector3.left);
                Side(new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), Vector3.right);
            }
            int hb = 0;
            foreach (var kv in bodies) { kv.Value.Emit($"Hedge_{kv.Key.x}_{kv.Key.y}", mzT, hedgeMat, true); hb++; }
            foreach (var kv in fuzz) kv.Value.Emit($"HedgeFuzz_{kv.Key.x}_{kv.Key.y}", mzT, fuzzMat, false);
            var mazeGrass = new CardField { size = 8f };
            int mgc = mazeGrass.Emit("MazeGrass", mzT, grassMat);
            var mistMat = B.Mat("M_maze_mist", "ASTHI/MeadowMist"); mistMat.SetTexture("_Noise", WB.WT("noise_rgba"));
            mistMat.SetColor("_Color", new Color(0.30f, 0.17f, 0.15f)); mistMat.SetFloat("_Intensity", 0.3f); mistMat.SetFloat("_Scale", 9f); EditorUtility.SetDirty(mistMat);
            foreach (float hgt in new[] { 0.45f, 1.35f })
            {
                var mist = new MeshAcc(); float m0x = mz.x0 - 8f, m0z = mz.z0 - 4f, ms = mz.size + 16f; int mn = 12;
                for (int zi = 0; zi <= mn; zi++) for (int xi = 0; xi <= mn; xi++) { mist.v.Add(new Vector3(m0x + ms * xi / mn, mz.floor + hgt, m0z + ms * zi / mn)); mist.n.Add(Vector3.up); }
                for (int zi = 0; zi < mn; zi++) for (int xi = 0; xi < mn; xi++) { int a = zi * (mn + 1) + xi; mist.t.AddRange(new[] { a, a + mn + 1, a + mn + 2, a, a + mn + 2, a + 1 }); }
                mist.Emit($"Mist_{hgt:F1}", mzT, mistMat);
            }
            int shc = shrubF.Emit("ShrineShrubs", sh, shrubMat);
            Debug.Log($"[ASTHI] maze: {mz.blocks.Length} hedge blocks in {hb} chunks, grass chunks {mgc}; shrub chunks {shc}");

            // ============================================================ the red pillar of light at the maze entrance (image 21)
            var beamPos = L.beam.V;
            var beam = GlowQuad("RedBeam", mzT, new Color(1f, 0.12f, 0.035f), 1.5f, 0, beamPos, new Vector3(3.2f, 170f, 1f), Quaternion.identity);
            beam.gameObject.AddComponent<MeadowYawFace>();
            var beamGround = GlowQuad("RedBeamGround", mzT, new Color(1f, 0.16f, 0.04f), 0.9f, 1, beamPos + new Vector3(0, 0.05f, -2.5f), new Vector3(5f, 5f, 1f), Quaternion.Euler(90, 0, 0));
            beamGround.transform.position = beamPos + new Vector3(0, 0.06f, -2.5f);

            // ============================================================ the door of light (image 29)
            var door = L.door.V; door.y = Bs.floor;
            var wallM = new MeshAcc();
            const float DW = 3.4f, DH = 9.6f;
            AddBox(wallM, door + new Vector3(-(DW / 2 + 110f), 45f, 0.6f), new Vector3(220f, 90f, 1.2f), Quaternion.identity, 4f);
            AddBox(wallM, door + new Vector3(DW / 2 + 110f, 45f, 0.6f), new Vector3(220f, 90f, 1.2f), Quaternion.identity, 4f);
            AddBox(wallM, door + new Vector3(0f, DH + (90f - DH) / 2f, 0.6f), new Vector3(DW, 90f - DH, 1.2f), Quaternion.identity, 4f);
            var wallGo = wallM.Emit("DoorWall", j, StoneMat("M_door_wall", new Color(0.004f, 0.004f, 0.004f)));
            var doorGlow = GlowQuad("DoorLight", j, new Color(1f, 0.86f, 0.62f), 1.0f, 2, door + new Vector3(0, 0, 0.75f), new Vector3(DW, DH, 1f), Quaternion.identity);
            var beyond = GlowQuad("DoorBeyond", j, new Color(1f, 0.80f, 0.52f), 0.7f, 2, door + new Vector3(0, -1f, 6f), new Vector3(14f, 18f, 1f), Quaternion.identity);
            var doorHalo = GlowQuad("DoorHalo", j, new Color(1f, 0.62f, 0.26f), 0.35f, 1, door + new Vector3(0, -2.6f, -0.4f), new Vector3(15f, 15f, 1f), Quaternion.identity);
            var doorFloor = GlowQuad("DoorFloor", j, new Color(1f, 0.68f, 0.34f), 0.22f, 1, door + new Vector3(0, 0.04f, -0.2f), new Vector3(7f, 22f, 1f), Quaternion.Euler(90, 0, 0));
            doorFloor.transform.position = door + new Vector3(0, 0.05f, -10.8f);
            beyond.gameObject.SetActive(true);
            var carpet = GlowQuad("DoorCarpet", j, new Color(1f, 0.74f, 0.42f), 0.55f, 3, door + new Vector3(0, 0.04f, -0.15f), new Vector3(15f, 36f, 1f), Quaternion.Euler(-90, 0, 0));
            var air = GlowQuad("DoorAir", j, new Color(1f, 0.66f, 0.32f), 0.13f, 1, door + new Vector3(0, -17f, -1.0f), new Vector3(46f, 46f, 1f), Quaternion.identity);

            // ============================================================ cairns on the moor (the way is findable, not given)
            var cairn = new MeshAcc();
            foreach (var c in L.cairns)
            {
                var p = new Vector3(c.x, MeadowWorld.Height(c.x, c.z), c.z); float y = p.y - 0.05f;
                int n = 3 + rnd.Next(3);
                for (int k = 0; k < n; k++)
                {
                    float s = c.s * Mathf.Lerp(0.55f, 0.28f, k / (float)n);
                    var sz = new Vector3(s * (1.1f + (float)rnd.NextDouble() * 0.4f), s * 0.55f, s * (0.9f + (float)rnd.NextDouble() * 0.4f));
                    AddSlab(cairn, new Vector3(p.x + ((float)rnd.NextDouble() - 0.5f) * 0.08f, y + sz.y * 0.5f, p.z + ((float)rnd.NextDouble() - 0.5f) * 0.08f), sz, s * 0.12f, k + (int)(c.x * 10));
                    y += sz.y * 0.85f;
                }
            }
            cairn.Emit("Cairns", j, RockMat("M_cairn", "rock_boulder_dry", new Color(0.55f, 0.55f, 0.55f)), true);

            // ============================================================ the golden bees (rare guides for those running out of night)
            var beeGo = B.Obj("Bees", j); beeGo.transform.position = Vector3.zero;
            var beeMat = B.Mat("M_bees", "ASTHI/MeadowGlow"); beeMat.SetColor("_Color", new Color(1f, 0.74f, 0.24f)); beeMat.SetFloat("_Intensity", 3.2f); beeMat.SetFloat("_Mode", 1); EditorUtility.SetDirty(beeMat);
            beeGo.AddComponent<MeshFilter>(); var bmr = beeGo.AddComponent<MeshRenderer>(); bmr.sharedMaterial = beeMat; bmr.shadowCastingMode = ShadowCastingMode.Off;
            var bees = beeGo.AddComponent<MeadowBees>();
            bees.pilgrim = motor.transform; bees.n = mz.n; bees.x0 = mz.x0; bees.z0 = mz.z0; bees.pitch = mz.cell; bees.thick = mz.thick; bees.corridor = mz.corridor;
            bees.wallsH = mz.wallsH; bees.wallsV = mz.wallsV; bees.exitCol = mz.exitCol; bees.floor = mz.floor;

            var staffGlow = GlowQuad("StaffGlow", staff, new Color(1f, 0.72f, 0.34f), 1.1f, 1, Vector3.zero, new Vector3(1.6f, 1.6f, 1f), Quaternion.identity);
            staffGlow.gameObject.AddComponent<MeadowYawFace>();
            var hold5 = staff.GetComponent<AsthiStaffHold>(); if (hold5) { hold5.glow = staffGlow; hold5.glowHeight = 2.05f; }
            staffGlow.enabled = false;

            // ============================================================ light 2, subtitles, fade
            var l2 = B.Obj("Light2", j).transform; l2.position = L.plant.V + Vector3.up * 2.2f;
            world.light2 = l2;
            var plate = new GameObject("SubtitlePlate").transform; plate.SetParent(j, false);
            var subs = new List<MeadowDirector.Sub>();
            foreach (var id in new[] { "sub_oj1", "sub_oj2", "sub_oj3", "sub_oj4", "sub_oj5", "sub_oj6", "sub_och2", "sub_ol1", "sub_on1", "sub_on2" })
            {
                if (!File.Exists($"{A}/Art/Text/{id}.png")) continue;
                var r = WB.TextQuad(id, plate, id, id == "sub_och2" ? 0.0012f : 0.00062f, B.Bone, B.BoneDim, new Color(0.9f, 0.3f, 0.1f));
                subs.Add(new MeadowDirector.Sub { id = id, r = r });
            }
            var fadeGo = B.Obj("Fade", j); fadeGo.transform.localScale = new Vector3(3f, 3f, 1f);
            var fm = B.Mat("M_fade", "ASTHI/ScreenFade"); fm.SetColor("_Color", Color.black); fm.SetFloat("_Alpha", 1f); EditorUtility.SetDirty(fm);
            var fq = B.Renderer(fadeGo, B.Quad("Quad"), fm);

            // ============================================================ the director
            var dir = root.gameObject.AddComponent<MeadowDirector>();
            dir.world = world; dir.motor = motor; dir.head = cam; dir.staff = staff; dir.light2 = l2; dir.subtitlePlate = plate;
            dir.beam = beam; dir.beamGround = beamGround; dir.doorGlow = doorGlow; dir.doorHalo = doorHalo; dir.doorFloor = doorFloor; dir.doorBeyond = beyond;
            dir.fade = fq; dir.bees = bees; dir.subtitles = subs.ToArray(); dir.doorWall = wallGo ? wallGo.GetComponent<Renderer>() : null; dir.doorCarpet = carpet; dir.doorAir = air;
            dir.start = L.pilgrim_start.V; dir.plantSpot = L.plant.V; dir.shrineFront = S0;
            var gp = new List<Vector3>(); foreach (var g in L.gorge) gp.Add(g.V);
            dir.gorge = gp.ToArray(); dir.ledge = L.ledge.V;
            dir.stairTop = new Vector3(S.x, S.y0, S.z0); dir.stairBottom = new Vector3(S.x, S.y1, S.z1);
            dir.mazeGate = mz.gate.V; dir.exitPos = mz.exit.V; dir.doorPos = door; dir.beamPos = beamPos;
            dir.mazeMin = new Vector3(mz.x0, mz.floor, mz.z0); dir.mazeMax = new Vector3(mz.x0 + mz.size, mz.floor, mz.z0 + mz.size);
            var trail = new List<Vector3>(); foreach (var p in L.path) trail.Add(p.V);
            dir.trail = trail.ToArray(); dir.bound = L.bound;
            Debug.Log($"[ASTHI] journey v5 built: forecourt y {fy:F2}, maze floor {mz.floor:F2}, solution {mz.solution.Length} cells, door {door}");
        }
    }
}
