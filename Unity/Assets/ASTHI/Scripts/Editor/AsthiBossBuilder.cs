// ASTHI — the boss fight scene (Boss.unity): the frozen lake under the red moon, Vritra, the warrior's bow and blade.
// Headless: Unity -batchmode -executeMethod Asthi.EditorTools.AsthiBossBuilder.Build | RenderTest | RenderFull | BuildAndRender
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using B = Asthi.EditorTools.AsthiSceneBuilder;
using WB = Asthi.EditorTools.AsthiWorldBuilder;

namespace Asthi.EditorTools
{
    public static class AsthiBossBuilder
    {
        const string A = "Assets/ASTHI";
        const string BA = A + "/Art/Boss";
        const string GEN = A + "/Generated";
        const float DAIS = 0.35f;

        // ------------------------------------------------------------------ import
        static void Import()
        {
            foreach (var n in new[] { "scales", "ice", "wood", "leather", "steel", "bone", "stone" })
                foreach (var k in new[] { "albedo", "normal" })
                {
                    var p = $"{BA}/{n}_{k}.png"; if (!File.Exists(p)) continue;
                    B.Tex(p, n == "scales" || n == "ice" || n == "stone" ? 2048 : 1024, k == "albedo", true, TextureImporterFormat.ASTC_6x6, TextureImporterFormat.DXT5, false);
                    var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.wrapMode = TextureWrapMode.Repeat; ti.SaveAndReimport();
                }
            foreach (var k in new[] { "albedo", "normal", "ao" })
                B.Tex($"{BA}/Head/serpent_head_{k}.png", 2048, k == "albedo", true, TextureImporterFormat.ASTC_5x5, TextureImporterFormat.DXT5, false);
            B.Tex(BA + "/mountains.png", 4096, true, true, TextureImporterFormat.ASTC_6x6, TextureImporterFormat.DXT5, true);
            { var ti = (TextureImporter)AssetImporter.GetAtPath(BA + "/mountains.png"); ti.wrapModeU = TextureWrapMode.Mirror; ti.wrapModeV = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            B.Tex(BA + "/mane.png", 2048, true, true, TextureImporterFormat.ASTC_5x5, TextureImporterFormat.DXT5, true);
            if (File.Exists(BA + "/desert_plate.png")) { B.Tex(BA + "/desert_plate.png", 2048, true, true, TextureImporterFormat.ASTC_4x4, TextureImporterFormat.DXT1, false); }
            foreach (var p in Directory.GetFiles(A + "/Art/Text", "*.png").Select(x => x.Replace('\\', '/')).Where(x => Path.GetFileName(x).StartsWith("bt_") || Path.GetFileName(x).StartsWith("sub_b")))
            {
                B.Tex(p, 4096, false, true, TextureImporterFormat.ASTC_4x4, TextureImporterFormat.DXT5);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter; ti.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                B.textSize[Path.GetFileNameWithoutExtension(p)] = new Vector2Int(sw, sh);
            }
            foreach (var f in new[] { BA + "/Head/serpent_head.fbx", BA + "/Props/Boss_Bow.fbx", BA + "/Props/Boss_Arrow.fbx", BA + "/Props/Boss_Sword.fbx" })
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(f);
                mi.isReadable = true; mi.importAnimation = false; mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.animationType = ModelImporterAnimationType.None; mi.importNormals = ModelImporterNormals.Import; mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.SaveAndReimport();
            }
            foreach (var f in Directory.GetFiles(BA + "/Anim", "*.fbx"))
            {
                var path = f.Replace("\\", "/");
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = true; mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport();
                string nm = Path.GetFileNameWithoutExtension(path);
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = nm; c.loopTime = nm == "Warrior_Idle" || nm == "Walk"; c.loopPose = c.loopTime;
                    c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
                    if (nm == "Walk") c.lockRootPositionXZ = false;       // in place: the hero controller moves him
                }
                mi.clipAnimations = clips; mi.SaveAndReimport();
            }
            AssetDatabase.Refresh();
            // the boss cues
            foreach (var p in Directory.GetFiles(A + "/Resources/Audio", "*.wav").Select(x => x.Replace('\\', '/')).Where(x => { var n = Path.GetFileName(x); return n.StartsWith("bx_") || n.StartsWith("jm_boss") || n.StartsWith("jv_b"); }))
            {
                var ai = AssetImporter.GetAtPath(p) as AudioImporter; if (ai == null) continue;
                bool longClip = Path.GetFileName(p).StartsWith("jm_") || p.Contains("blizzard");
                ai.forceToMono = false; ai.loadInBackground = false;
                ai.defaultSampleSettings = new AudioImporterSampleSettings
                {
                    loadType = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                    compressionFormat = AudioCompressionFormat.Vorbis, quality = longClip ? 0.8f : 0.7f, sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                };
                ai.SaveAndReimport();
            }
        }

        static AnimationClip BossClip(string name) => AssetDatabase.LoadAllAssetsAtPath($"{BA}/Anim/{name}.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        static AnimationClip PilgrimClip(string name) => AssetDatabase.LoadAllAssetsAtPath($"{A}/Art/Pilgrim/Anim/{name}.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));

        static AnimatorController WarriorController()
        {
            string path = GEN + "/Warrior.controller";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ctrl.layers[0].stateMachine;
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var idle = sm.AddState("Idle"); idle.motion = BossClip("Warrior_Idle");
            var move = ctrl.CreateBlendTreeInController("Move", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(PilgrimClip("Idle"), 0f); tree.AddChild(BossClip("Walk"), 1.1f); tree.AddChild(BossClip("Walk"), 2.4f);
            var tch = tree.children; tch[2].timeScale = 1.55f; tree.children = tch;
            var slash = sm.AddState("Slash"); slash.motion = BossClip("Slash"); var ts = slash.AddTransition(move); ts.hasExitTime = true; ts.exitTime = 0.85f; ts.duration = 0.2f;
            var dodge = sm.AddState("Dodge"); dodge.motion = BossClip("Dodge"); var td = dodge.AddTransition(move); td.hasExitTime = true; td.exitTime = 0.8f; td.duration = 0.2f;
            sm.AddState("Draw").motion = BossClip("Draw_Arrow");
            sm.AddState("Jump").motion = BossClip("Jump_Attack");
            sm.AddState("Power").motion = BossClip("Power_Up");
            sm.AddState("Kneel").motion = PilgrimClip("Kneel_Idle");
            sm.AddState("Stand").motion = PilgrimClip("Idle");
            sm.defaultState = idle;
            EditorUtility.SetDirty(ctrl);
            Debug.Log($"[ASTHI] warrior clips: jump {BossClip("Jump_Attack").length:F2}s draw {BossClip("Draw_Arrow").length:F2}s");
            return ctrl;
        }

        // ------------------------------------------------------------------ materials
        static Material Blade(string name, string tex, Color tint, float metal, float gloss, float tile = 1f)
        {
            var m = B.Mat("M_boss_" + name, "ASTHI/BossBlade");
            m.SetTexture("_MainTex", B.T($"{BA}/{tex}_albedo.png")); m.SetTexture("_BumpMap", B.T($"{BA}/{tex}_normal.png"));
            m.SetColor("_Tint", tint); m.SetFloat("_Metal", metal); m.SetFloat("_Gloss", gloss); m.SetFloat("_Tile", tile); m.SetFloat("_Ember", 0f);
            EditorUtility.SetDirty(m); return m;
        }
        static Material Glow(string name, Color c, float mode, float intensity)
        {
            var m = B.Mat("M_boss_" + name, "ASTHI/MeadowGlow");
            m.SetColor("_Color", c); m.SetFloat("_Mode", mode); m.SetFloat("_Intensity", intensity); m.SetFloat("_Breathe", 0f);
            EditorUtility.SetDirty(m); return m;
        }

        static GameObject Model(string path, Transform parent, System.Func<string, Material> mat)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            if (path.Contains("/Props/"))
            {
                // the weapon sheets were authored +Y up / +Z forward; the importer lands them a quarter turn about X
                var fix = Quaternion.Euler(90f, 0f, 0f);
                foreach (Transform c in go.transform) { c.localPosition = fix * c.localPosition; c.localRotation = fix * c.localRotation; }
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = mat(r.name); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            return go;
        }

        // ------------------------------------------------------------------ meshes
        static Mesh Sphere(string name, int seg)
        {
            var m = new Mesh { name = name }; var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++) for (int j = 0; j <= seg * 2; j++)
                {
                    float th = Mathf.PI * i / seg, ph = Mathf.PI * j / seg;
                    v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)));
                }
            int W = seg * 2 + 1;
            for (int i = 0; i < seg; i++) for (int j = 0; j < seg * 2; j++) { int a = i * W + j; t.AddRange(new[] { a, a + 1, a + W, a + 1, a + W + 1, a + W }); }
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateBounds(); return B.SaveMesh(m, name);
        }

        static Mesh Ring(string name, float r, float y0, float y1, int seg, float uRepeat)
        {
            var m = new Mesh { name = name }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v.Add(d * r + Vector3.up * y0); v.Add(d * r + Vector3.up * y1);
                uv.Add(new Vector2(i / (float)seg * uRepeat, 0)); uv.Add(new Vector2(i / (float)seg * uRepeat, 1)); n.Add(-d); n.Add(-d);
                if (i < seg) { int b = i * 2; t.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 }); }
            }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); return B.SaveMesh(m, name);
        }

        /// A cylinder arc (inside-facing) for a painted plate: spanDeg wide, centred on +Z.
        static Mesh Arc(string name, float r, float y0, float y1, float spanDeg, int seg)
        {
            var m = new Mesh { name = name }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg, a = (u - 0.5f) * spanDeg * Mathf.Deg2Rad; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v.Add(d * r + Vector3.up * y0); v.Add(d * r + Vector3.up * y1); uv.Add(new Vector2(u, 0)); uv.Add(new Vector2(u, 1)); n.Add(-d); n.Add(-d);
                if (i < seg) { int b = i * 2; t.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 }); }
            }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); return B.SaveMesh(m, name);
        }

        static Mesh Plane(string name, float size, float y)
        {
            var m = new Mesh { name = name };
            m.vertices = new[] { new Vector3(-size, y, -size), new Vector3(size, y, -size), new Vector3(-size, y, size), new Vector3(size, y, size) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.tangents = Enumerable.Repeat(new Vector4(1, 0, 0, 1), 4).ToArray();
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 }; m.bounds = new Bounds(new Vector3(0, y, 0), new Vector3(size * 2, 1, size * 2));
            return B.SaveMesh(m, name);
        }

        /// The stone dais: a round platform of fitted slabs, a worn lower step, its foot lost under the lake.
        static Mesh Dais(string name)
        {
            var m = new Mesh { name = name }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var t = new List<int>(); var tg = new List<Vector4>();
            void Ringed(float r0, float r1, float y0, float y1, int seg, bool cap)
            {
                int b = v.Count;
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    float wob = 1f + 0.015f * Mathf.Sin(a * 7f) + 0.01f * Mathf.Sin(a * 13f + 1f);
                    v.Add(d * r0 * wob + Vector3.up * y0); v.Add(d * r1 * wob + Vector3.up * y1);
                    float u = a * (r0 + r1) * 0.5f / 2.2f; uv.Add(new Vector2(u, y0 / 2.2f)); uv.Add(new Vector2(u, y1 / 2.2f));
                    var nn = (d + Vector3.up * (r0 - r1) / Mathf.Max(0.01f, y1 - y0) * 0.5f).normalized; n.Add(nn); n.Add(nn);
                    var tt = new Vector3(d.z, 0, -d.x); tg.Add(new Vector4(tt.x, 0, tt.z, 1)); tg.Add(new Vector4(tt.x, 0, tt.z, 1));
                    if (i < seg) { int k = b + i * 2; t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
                }
                if (!cap) return;
                int c = v.Count; v.Add(Vector3.up * y1); uv.Add(Vector2.zero); n.Add(Vector3.up); tg.Add(new Vector4(1, 0, 0, 1));
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f; var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r1 * (1f + 0.015f * Mathf.Sin(a * 7f) + 0.01f * Mathf.Sin(a * 13f + 1f));
                    v.Add(p + Vector3.up * y1); uv.Add(new Vector2(p.x, p.z) / 2.2f); n.Add(Vector3.up); tg.Add(new Vector4(1, 0, 0, 1));
                    if (i < seg) t.AddRange(new[] { c, c + 1 + i, c + 2 + i });
                }
            }
            Ringed(4.4f, 4.25f, -2.5f, 0.06f, 96, false);      // the worn lower step
            Ringed(4.25f, 3.95f, 0.06f, 0.10f, 96, true);
            Ringed(3.4f, 3.3f, 0.08f, DAIS - 0.02f, 96, false); // the platform
            Ringed(3.3f, 3.22f, DAIS - 0.02f, DAIS, 96, true);
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTangents(tg); m.SetTriangles(t, 0); m.RecalculateBounds();
            return B.SaveMesh(m, name);
        }

        /// A jagged spire of rock and ice rising out of the lake (noise-displaced cone).
        static Mesh Spire(string name, int seed, float radius, float height)
        {
            var rnd = new System.Random(seed);
            var m = new Mesh { name = name }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int seg = 14, rings = 12; float ph = (float)rnd.NextDouble() * 10f;
            for (int i = 0; i <= rings; i++)
            {
                float h = i / (float)rings, y = -6f + h * (height + 6f);
                float r = radius * Mathf.Pow(1f - h, 1.3f) * (0.85f + 0.3f * Mathf.PerlinNoise(ph, h * 3f)) + 0.05f;
                var lean = new Vector3(Mathf.PerlinNoise(ph + 3f, h) - 0.5f, 0, Mathf.PerlinNoise(ph + 7f, h) - 0.5f) * radius * 1.4f * h;
                for (int j = 0; j <= seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2f;
                    float k = 0.7f + 0.6f * Mathf.PerlinNoise(Mathf.Cos(a) * 1.7f + ph, Mathf.Sin(a) * 1.7f + h * 4f) + 0.25f * Mathf.PerlinNoise(a * 3f + ph, h * 11f);
                    v.Add(new Vector3(Mathf.Cos(a) * r * k, y, Mathf.Sin(a) * r * k) + lean);
                    uv.Add(new Vector2(a * radius / 8f, y / 8f));
                }
            }
            int W = seg + 1;
            for (int i = 0; i < rings; i++) for (int j = 0; j < seg; j++) { int a = i * W + j; t.AddRange(new[] { a, a + W, a + 1, a + 1, a + W, a + W + 1 }); }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return B.SaveMesh(m, name);
        }

        static Mesh Dunes(string name)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int n = 160; float size = 520f, step = size / n;
            for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++)
                {
                    float x = -size / 2 + i * step, z = -size / 2 + j * step, r = Mathf.Sqrt(x * x + z * z);
                    float h = 3.2f * Mathf.Sin(x * 0.045f + z * 0.018f) + 1.8f * Mathf.Sin(x * 0.11f - z * 0.05f + 1.3f) + 0.9f * Mathf.Sin(z * 0.17f + x * 0.03f)
                            + 4f * (Mathf.PerlinNoise(x * 0.012f + 7f, z * 0.012f + 3f) - 0.5f);
                    h = Mathf.Lerp(0.1f * Mathf.Sin(x * 0.3f) * Mathf.Sin(z * 0.27f), h + 2.2f, Mathf.SmoothStep(0f, 1f, (r - 22f) / 30f)) - 0.05f;
                    v.Add(new Vector3(x, h, z)); uv.Add(new Vector2(x, z) / 5f);
                }
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int a = j * (n + 1) + i; t.AddRange(new[] { a, a + n + 1, a + 1, a + 1, a + n + 1, a + n + 2 }); }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return B.SaveMesh(m, name);
        }

        static Mesh SnowMesh(int n)
        {
            var m = new Mesh { name = "BossSnow" }; var rnd = new System.Random(5);
            var v = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var seed = new Vector4[n * 4]; var t = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                var s = new Vector4((float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble());
                for (int k = 0; k < 4; k++) { seed[i * 4 + k] = s; v[i * 4 + k] = Vector3.zero; }
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                t[i * 6] = i * 4; t[i * 6 + 1] = i * 4 + 2; t[i * 6 + 2] = i * 4 + 1; t[i * 6 + 3] = i * 4; t[i * 6 + 4] = i * 4 + 3; t[i * 6 + 5] = i * 4 + 2;
            }
            m.vertices = v; m.uv = uv; m.SetUVs(1, seed.ToList()); m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            return B.SaveMesh(m, "BossSnow");
        }

        static Mesh Crystal(string name)
        {
            var m = new Mesh { name = name }; var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            int seg = 6; float L = 2.1f, R = 0.14f;
            for (int j = 0; j < seg; j++)
            {
                float a0 = j / (float)seg * Mathf.PI * 2f, a1 = (j + 1) / (float)seg * Mathf.PI * 2f;
                var p0 = new Vector3(Mathf.Cos(a0) * R, Mathf.Sin(a0) * R, 0.15f * L); var p1 = new Vector3(Mathf.Cos(a1) * R, Mathf.Sin(a1) * R, 0.15f * L);
                var tip = new Vector3(0, 0, L * 0.62f); var tail = new Vector3(0, 0, -L * 0.38f);
                int b = v.Count; v.AddRange(new[] { tip, p0, p1, tail, p1, p0 });
                uv.AddRange(new[] { new Vector2(0.5f, 1), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0), new Vector2(1, 0.5f), new Vector2(0, 0.5f) });
                t.AddRange(new[] { b, b + 2, b + 1, b + 3, b + 5, b + 4 });
            }
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return B.SaveMesh(m, name);
        }

        // a depth card: the painting on a grid displaced by its depth map (the transparent cells are dropped)
        static Mesh CardMesh(string name, string grid, float hm, float aspect, float depthS, float sandV, out System.Func<float, float, Vector3> anchor)
        {
            var br = new BinaryReader(new MemoryStream(File.ReadAllBytes(grid)));
            int gw = br.ReadInt32(), gh = br.ReadInt32(); float dref = br.ReadSingle();
            var d = new float[gw * gh]; var a = new float[gw * gh];
            for (int i = 0; i < gw * gh; i++) { d[i] = br.ReadSingle(); a[i] = br.ReadSingle(); }
            float W = hm * aspect;
            System.Func<float, float, float, Vector3> P = (u, vt, dd) => new Vector3((u - 0.5f) * W, (sandV - vt) * hm, -(dd - dref) * depthS);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++) { float u = x / (float)(gw - 1), vt = y / (float)(gh - 1); v.Add(P(u, vt, d[y * gw + x])); uv.Add(new Vector2(u, 1f - vt)); }
            for (int y = 0; y < gh - 1; y++) for (int x = 0; x < gw - 1; x++)
            {
                int i0 = y * gw + x, i1 = i0 + 1, i2 = i0 + gw, i3 = i2 + 1;
                if (Mathf.Max(Mathf.Max(a[i0], a[i1]), Mathf.Max(a[i2], a[i3])) < 0.03f) continue;
                tri.Add(i0); tri.Add(i2); tri.Add(i1); tri.Add(i1); tri.Add(i2); tri.Add(i3);
            }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            anchor = (u, vt) => { int x = Mathf.Clamp(Mathf.RoundToInt(u * (gw - 1)), 0, gw - 1), y = Mathf.Clamp(Mathf.RoundToInt(vt * (gh - 1)), 0, gh - 1); return P(u, vt, d[y * gw + x]); };
            return B.SaveMesh(m, name);
        }

        static Transform Bone(Transform root, string n) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == "mixamorig:" + n);

        // ------------------------------------------------------------------ the scene
        [MenuItem("ASTHI/Build/Boss")]
        public static void Build()
        {
            Import();
            var scene = B.NewScene("Boss");
            var cam = B.Rig(scene, out var rig);
            cam.farClipPlane = 1400f;
            foreach (var hand in new[] { rig.leftHand, rig.rightHand })
                if (hand) foreach (Transform c in hand) if (c.name == "Ember") Object.DestroyImmediate(c.gameObject);
            rig.transform.position = new Vector3(0, DAIS, 0);
            var root = new GameObject("Boss").transform;

            // ---- the world: cold fog, a blood moon low over the lake
            var world = new GameObject("MeadowWorld").AddComponent<MeadowWorld>();
            world.externalClock = true;
            world.fogColor = new Color(0.25f, 0.115f, 0.035f); world.fogDensity = 0.011f; world.fogHeightFalloff = 0.07f; world.fogStart = 4f; world.fogMax = 0.985f;
            world.ambient = new Color(0.1f, 0.065f, 0.04f); world.bounce = 0.2f;
            world.moonDir = new Vector3(0.12f, 0.2f, 1f).normalized; world.moonDread = 0.45f; world.moonLight = 1.7f; world.moonLightRedCap = 0.45f; world.moonVisible = 1f;
            world.redSky = new Color(0.3f, 0.12f, 0.03f); world.redSkyLevel = 0.4f; world.redSkyDir = world.moonDir;
            world.lanternColor = new Color(1f, 0.3f, 0.08f); world.lanternIntensity = 14f; world.lanternRadius = 3.8f; world.lanternLevel = 0.2f;
            world.light2Color = new Color(1f, 0.42f, 0.1f); world.light2Radius = 18f; world.light2Intensity = 0f;
            world.windDir = new Vector2(0.95f, 0.3f); world.windStrength = 1.1f; world.plateOverride = 0f;
            world.eye = new Vector3(0, DAIS + 1.6f, 0);
            cam.backgroundColor = world.fogColor;
            var ember = B.Obj("EmberLight", root.transform).transform; world.lantern = ember;
            var frost = B.Obj("FrostLight", root.transform).transform; world.light2 = frost; frost.position = new Vector3(0, -100, 0);

            // ---- sky, lake, mountains, spires, ruins, mist, snow
            var sky = B.Obj("Sky", root); B.Renderer(sky, Sphere("BossSkySphere", 32), B.Mat("M_boss_sky", "ASTHI/BossSky")); sky.transform.localScale = Vector3.one * 1200f;
            B.Mat("M_boss_sky", "ASTHI/BossSky").SetFloat("_MoonSize", 0.5f);
            var waterMat = B.Mat("M_boss_water", "ASTHI/BossWater");
            waterMat.SetTexture("_Ice", B.T(BA + "/ice_albedo.png")); waterMat.SetTexture("_IceN", B.T(BA + "/ice_normal.png")); waterMat.SetTexture("_Noise", WB.WT("noise_rgba"));
            waterMat.SetFloat("_IceAmount", 0.3f); waterMat.SetFloat("_Thaw", 0f); waterMat.SetColor("_WaterTint", new Color(0.006f, 0.004f, 0.004f)); EditorUtility.SetDirty(waterMat);
            var sandMat = B.Mat("M_boss_sand2", "ASTHI/BossSand"); sandMat.SetColor("_Tint", Color.white); sandMat.SetFloat("_Ripple", 3.4f); sandMat.SetFloat("_Green", 0f); EditorUtility.SetDirty(sandMat);
            B.Renderer(B.Obj("Dunes", root), Dunes("BossDunes"), sandMat);
            var mtMat = B.Mat("M_boss_mountains", "ASTHI/BossBackdrop");
            mtMat.SetTexture("_MainTex", B.T(BA + "/mountains.png")); mtMat.SetFloat("_Mode", 0f); mtMat.SetFloat("_Fog", 0.55f); mtMat.SetColor("_Tint", new Color(0.32f, 0.2f, 0.11f)); EditorUtility.SetDirty(mtMat);
            // the painted horizon: the generated desert art itself, wrapped behind the arena around the sun
            var plateMat = B.Mat("M_boss_plate", "ASTHI/BossBackdrop"); plateMat.SetTexture("_MainTex", B.T(BA + "/desert_plate.png")); plateMat.SetFloat("_Mode", 2f);
            plateMat.SetFloat("_Fog", 0.08f); plateMat.SetColor("_Tint", Color.white); EditorUtility.SetDirty(plateMat);
            var plateGo = B.Obj("DesertPlate", root); B.Renderer(plateGo, Arc("BossPlateArc", 470f, -14f, 470f * 0.5f, 150f, 96), plateMat);
            plateGo.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(0.12f, 1f) * Mathf.Rad2Deg, 0); plateGo.SetActive(false);
            var mtGo = B.Obj("Mountains", root); B.Renderer(mtGo, Ring("BossMountainRing", 560f, -10f, 290f, 160, 5f), mtMat); mtGo.SetActive(false);
            var stoneMat = Blade("stone", "stone", new Color(0.055f, 0.05f, 0.05f), 0.2f, 70f, 0.45f); stoneMat.SetFloat("_Wet", 1f); stoneMat.SetFloat("_ClipSide", 1f);
            var rockMat = Blade("rock", "stone", new Color(0.42f, 0.45f, 0.5f), 0f, 10f, 0.35f);

            var mistMat = B.Mat("M_boss_mist", "ASTHI/MeadowMist"); mistMat.SetTexture("_Noise", WB.WT("noise_rgba"));
            mistMat.SetColor("_Color", new Color(0.62f, 0.42f, 0.22f)); mistMat.SetFloat("_Intensity", 0.16f); mistMat.SetFloat("_Scale", 34f); EditorUtility.SetDirty(mistMat);
            float[] mistY = { 0.22f, 0.8f, 1.9f, 4.2f };
            for (int i = 0; i < mistY.Length; i++) B.Renderer(B.Obj("Mist" + i, root), Plane("BossMist" + i, 480f, mistY[i]), mistMat);
            Material snowMat = null;

            // ---- Vritra
            var vr = B.Obj("Vritra", root);
            var serpent = vr.AddComponent<BossSerpent>();
            var headPivot = B.Obj("Head", vr.transform).transform; serpent.head = headPivot;
            var headMat = B.Mat("M_boss_head", "ASTHI/BossSerpent");
            headMat.SetFloat("_Mode", 1f); headMat.SetTexture("_Head", B.T(BA + "/Head/serpent_head_albedo.png")); headMat.SetTexture("_HeadN", B.T(BA + "/Head/serpent_head_normal.png"));
            headMat.SetTexture("_Scales", B.T(BA + "/scales_albedo.png")); headMat.SetTexture("_ScalesN", B.T(BA + "/scales_normal.png"));
            headMat.SetColor("_Tint", new Color(0.16f, 0.13f, 0.12f)); headMat.SetFloat("_Frost", 0f); headMat.SetFloat("_ClipSide", 1f); headMat.SetFloat("_Rim", 0.8f); headMat.SetVector("_Mist", new Vector4(170f, 320f, 0, 0)); EditorUtility.SetDirty(headMat);
            var bodyMat = B.Mat("M_boss_body", "ASTHI/BossSerpent");
            bodyMat.SetFloat("_Mode", 0f); bodyMat.SetTexture("_Scales", B.T(BA + "/scales_albedo.png")); bodyMat.SetTexture("_ScalesN", B.T(BA + "/scales_normal.png"));
            bodyMat.SetColor("_Tint", new Color(0.11f, 0.09f, 0.08f)); bodyMat.SetColor("_Belly", new Color(0.32f, 0.28f, 0.28f)); bodyMat.SetFloat("_Frost", 0.0f); bodyMat.SetFloat("_ClipSide", 1f); bodyMat.SetFloat("_Rim", 0.7f); bodyMat.SetVector("_Mist", new Vector4(170f, 320f, 0, 0)); EditorUtility.SetDirty(bodyMat);
            var headModel = Model(BA + "/Head/serpent_head.fbx", headPivot, _ => headMat); headModel.name = "HeadMesh";
            // find the neck base and the snout in the mesh, put the pivot at the neck base, face +Z
            var mf0 = headModel.GetComponentInChildren<MeshFilter>(); var mv = mf0.sharedMesh.vertices.Select(p => headPivot.InverseTransformPoint(mf0.transform.TransformPoint(p))).ToArray();
            {
                // the tallest extent is up (neck cut .. horn tips); the neck end is the broad one; forward is the longer of the others,
                // toward the end farther from the neck
                var lo = new Vector3(mv.Min(p => p.x), mv.Min(p => p.y), mv.Min(p => p.z)); var hi = new Vector3(mv.Max(p => p.x), mv.Max(p => p.y), mv.Max(p => p.z));
                var ext = hi - lo; int ua = ext.x >= ext.y && ext.x >= ext.z ? 0 : ext.y >= ext.z ? 1 : 2;
                // the neck cut is a dense closed ring; the horn tips are two thin spikes: count the vertices near each end
                float aLo = mv.Count(p => p[ua] < lo[ua] + 0.06f * ext[ua]), aHi = mv.Count(p => p[ua] > hi[ua] - 0.06f * ext[ua]);
                var up = Vector3.zero; up[ua] = Mathf.Abs(lo[ua]) < Mathf.Abs(hi[ua]) ? 1f : -1f;     // the bake puts the neck cut on 0: up runs from it to the horns
                int fa = Enumerable.Range(0, 3).Where(i => i != ua).OrderByDescending(i => ext[i]).First();
                float neckEnd = up[ua] > 0 ? lo[ua] : hi[ua];
                var neckPts0 = mv.Where(p => Mathf.Abs(p[ua] - neckEnd) < 0.04f * ext[ua]).ToArray();
                float neckF = neckPts0.Average(p => p[fa]);
                var midPts0 = mv.Where(p => { float h = Mathf.Abs(p[ua] - neckEnd) / ext[ua]; return h > 0.25f && h < 0.42f; }).ToArray();
                float fMin = midPts0.Min(p => p[fa]), fMax = midPts0.Max(p => p[fa]);
                var fwd = Vector3.zero; fwd[fa] = Mathf.Abs(fMax - neckF) > Mathf.Abs(fMin - neckF) ? 1f : -1f;
                var q0 = Quaternion.Inverse(Quaternion.LookRotation(fwd, up));
                headModel.transform.localRotation = q0 * headModel.transform.localRotation; headModel.transform.localPosition = q0 * headModel.transform.localPosition;
                mv = mv.Select(p => q0 * p).ToArray();
                Debug.Log($"[ASTHI] serpent head axes: lo {lo:F3} hi {hi:F3} counts lo {aLo} hi {aHi} neckF {neckF:F3} fmin {fMin:F3} fmax {fMax:F3} up {up} fwd {fwd}");
            }
            float ymin = mv.Min(p => p.y), ymax = mv.Max(p => p.y), H = ymax - ymin;
            var neck = mv.Where(p => p.y < ymin + 0.04f * H).ToArray(); var nc = new Vector3(neck.Average(p => p.x), ymin, neck.Average(p => p.z));
            bool snoutPlus = true;
            headModel.transform.localPosition -= nc;
            mv = mv.Select(p => p - nc).ToArray();
            var mid2 = mv.Where(p => p.y > 0.25f * H && p.y < 0.42f * H).ToArray();
            var snout = mid2.OrderByDescending(p => p.z).First();
            var neckPts = mv.Where(p => p.y > 0.03f * H && p.y < 0.1f * H).ToArray();
            float nr = neckPts.Length > 0 ? neckPts.Average(p => new Vector2(p.x, p.z).magnitude) : 0.12f;
            serpent.snoutLocal = snout; serpent.mouthLocal = snout + new Vector3(0, -0.05f * H, -0.05f * H);
            var eyes = mv.Where(p => p.y > snout.y + 0.06f * H && p.y < snout.y + 0.14f * H && p.z < snout.z - 0.08f * H && p.z > snout.z - 0.2f * H).ToArray();
            float eyeY = snout.y + 0.093f * H, eyeZ = snout.z - 0.115f * H;
            float eyeX = 0.068f * H / 0.994f;
            if (eyes.Length > 20) { var e2 = eyes.Where(p => Mathf.Abs(p.y - eyeY) < 0.03f * H && Mathf.Abs(p.z - eyeZ) < 0.04f * H).ToArray(); if (e2.Length > 4) eyeX = e2.Max(p => Mathf.Abs(p.x)) * 0.92f; }
            serpent.eyeLocalL = new Vector3(eyeX, eyeY, eyeZ + 0.01f); serpent.eyeLocalR = new Vector3(-eyeX, eyeY, eyeZ + 0.01f);
            serpent.headScale = 22f; serpent.neckRadius = 2.7f; serpent.maxRadius = 3.9f; serpent.neckLen = 18f; serpent.neckDrop = 9f; 
            Debug.Log($"[ASTHI] serpent head: H {H:F3} snoutPlus {snoutPlus} snout {snout} neckR {nr:F3} eye ({eyeX:F3},{eyeY:F3},{eyeZ:F3})");
            serpent.headR = headModel.GetComponentInChildren<Renderer>();
            GameObject Dyn(string n, Material mat) { var g = B.Obj(n, vr.transform); var mf = g.AddComponent<MeshFilter>(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return g; }
            var bodyGo = Dyn("Body", bodyMat); serpent.body = bodyGo.GetComponent<MeshFilter>(); serpent.bodyR = bodyGo.GetComponent<MeshRenderer>();
            var maneMat = B.Mat("M_boss_mane", "ASTHI/BossBackdrop"); maneMat.SetTexture("_MainTex", B.T(BA + "/mane.png")); maneMat.SetFloat("_Mode", 1f); maneMat.SetFloat("_Cut", 0.18f); maneMat.SetColor("_Tint", new Color(0.12f, 0.1f, 0.09f)); maneMat.SetFloat("_ClipSide", 1f); EditorUtility.SetDirty(maneMat);
            var maneGo = Dyn("Mane", maneMat); serpent.mane = maneGo.GetComponent<MeshFilter>(); serpent.maneR = maneGo.GetComponent<MeshRenderer>();
            var whiskMat = Blade("whisker", "bone", new Color(0.32f, 0.33f, 0.36f), 0f, 30f, 1f);
            serpent.whiskers = Dyn("Whiskers", whiskMat).GetComponent<MeshFilter>();
            var eyeMat = Glow("eye", new Color(1f, 0.6f, 0.2f), 1f, 1.3f); var woundMat = Glow("wound", new Color(1f, 0.16f, 0.05f), 1f, 1f); var mouthMat = Glow("mouth", new Color(1f, 0.45f, 0.1f), 1f, 1.2f);
            Renderer GlowQuad(string n, Material mat, float size) { var g = B.Obj(n, vr.transform); g.transform.localScale = Vector3.one * size; var r = B.Renderer(g, B.Quad("Quad"), mat); g.AddComponent<AsthiBillboard>(); return r; }
            serpent.eyeL = GlowQuad("EyeL", eyeMat, 1.5f); serpent.eyeR = GlowQuad("EyeR", eyeMat, 1.5f);
            serpent.woundL = GlowQuad("WoundL", woundMat, 1.3f); serpent.woundR = GlowQuad("WoundR", woundMat, 1.3f);
            serpent.mouthGlow = GlowQuad("MouthGlow", mouthMat, 4.5f);

            // ---- the lances and the spray
            var lances = B.Obj("Lances", root).transform;
            var lance = B.Obj("LanceProto", lances);
            B.Renderer(lance, Crystal("BossLance"), Glow("fireball_core", new Color(1f, 0.55f, 0.15f), 1f, 2.5f)); lance.transform.localScale = new Vector3(1.6f, 1.6f, 1.2f);
            var lh = B.Obj("Halo", lance.transform); lh.transform.localScale = Vector3.one * 1.6f; B.Renderer(lh, B.Quad("Quad"), Glow("lance_halo", new Color(1f, 0.42f, 0.1f), 1f, 2.0f)); lh.transform.localScale = Vector3.one * 3.2f; lh.AddComponent<AsthiBillboard>();
            lance.SetActive(false);
            var sprayGo = B.Obj("Spray", root); var smf = sprayGo.AddComponent<MeshFilter>(); var smr = sprayGo.AddComponent<MeshRenderer>();
            smr.sharedMaterial = Glow("spray", new Color(0.55f, 0.42f, 0.4f), 5f, 0.35f); smr.shadowCastingMode = ShadowCastingMode.Off;
            var spray = sprayGo.AddComponent<BossSpray>(); spray.mf = smf;

            // ---- the arsenal (first person)
            var wood = Blade("wood", "wood", new Color(0.85f, 0.8f, 0.75f), 0f, 26f, 1f);
            var leather = Blade("leather", "leather", new Color(0.7f, 0.68f, 0.66f), 0f, 14f, 1f);
            var bone = Blade("bone", "bone", new Color(0.92f, 0.9f, 0.86f), 0f, 34f, 1f);
            var steel = Blade("steel", "steel", new Color(0.82f, 0.84f, 0.88f), 1f, 140f, 1f);
            var iron = Blade("iron", "steel", new Color(0.4f, 0.4f, 0.42f), 0.8f, 60f, 1f);
            var feather = Blade("feather", "bone", new Color(0.26f, 0.25f, 0.24f), 0f, 8f, 1f);
            Material PropMat(string n) => n.Contains("Wood") ? wood : n.Contains("Leather") ? leather : n.Contains("Bone") ? bone : n.Contains("Steel") ? steel : n.Contains("Iron") ? iron : n.Contains("Feather") ? feather : bone;
            var ars = B.Obj("Arsenal", root);
            var arsenal = ars.AddComponent<BossArsenal>();
            arsenal.leftHand = rig.leftHand; arsenal.rightHand = rig.rightHand;
            arsenal.bow = Model(BA + "/Props/Boss_Bow.fbx", ars.transform, PropMat).transform; arsenal.bow.name = "Bow";
            arsenal.sword = Model(BA + "/Props/Boss_Sword.fbx", ars.transform, PropMat).transform; arsenal.sword.name = "Sword";
            arsenal.bladeR = arsenal.sword.GetComponentsInChildren<Renderer>().Where(r => r.name.Contains("Steel")).ToArray();
            foreach (var pr in new[] { arsenal.bow, arsenal.sword })
                foreach (var mfp in pr.GetComponentsInChildren<MeshFilter>())
                {
                    var vs = mfp.sharedMesh.vertices.Select(v => pr.InverseTransformPoint(mfp.transform.TransformPoint(v))).ToArray();
                    Debug.Log($"[ASTHI] prop {mfp.name}: lo ({vs.Min(v => v.x):F3},{vs.Min(v => v.y):F3},{vs.Min(v => v.z):F3}) hi ({vs.Max(v => v.x):F3},{vs.Max(v => v.y):F3},{vs.Max(v => v.z):F3}) childRot {mfp.transform.localEulerAngles}");
                }
            arsenal.nocked = Model(BA + "/Props/Boss_Arrow.fbx", ars.transform, PropMat).transform; arsenal.nocked.name = "Nocked";
            arsenal.arrowProto = Model(BA + "/Props/Boss_Arrow.fbx", ars.transform, PropMat).transform; arsenal.arrowProto.name = "ArrowProto"; arsenal.arrowProto.gameObject.SetActive(false);
            var str = B.Obj("String", ars.transform).AddComponent<LineRenderer>();
            str.sharedMaterial = Blade("string", "leather", new Color(0.35f, 0.33f, 0.3f), 0f, 10f, 4f); str.widthMultiplier = 0.0045f; str.useWorldSpace = true; str.generateLightingData = true;
            str.shadowCastingMode = ShadowCastingMode.Off; str.receiveShadows = false; str.positionCount = 3; arsenal.bowString = str;
            arsenal.trailMat = Glow("arrow_trail", new Color(0.75f, 0.8f, 0.9f), 4f, 0.5f);
            arsenal.emberTrailMat = Glow("ember_trail", new Color(1f, 0.42f, 0.12f), 4f, 1.6f);

            // ---- the warrior (seen in the cinematics)
            if (File.Exists(GEN + "/M_warrior_robe.mat")) AssetDatabase.DeleteAsset(GEN + "/M_warrior_robe.mat");
            var lanDummy = B.Obj("LanternDummy", root).transform;
            var motor = AsthiPilgrimBuilder.CreatePilgrim(root, lanDummy, null);
            var wgo = motor.gameObject; wgo.name = "Warrior";
            var anim = motor.animator; var cloak = motor.cloak;
            Object.DestroyImmediate(motor); Object.DestroyImmediate(lanDummy.gameObject);
            anim.runtimeAnimatorController = WarriorController();
            var warrior = wgo.AddComponent<BossWarrior>();
            warrior.animator = anim; warrior.cloak = cloak; cloak.enabled = false;
            warrior.handL = Bone(wgo.transform, "LeftHand"); warrior.handR = Bone(wgo.transform, "RightHand"); warrior.back = Bone(wgo.transform, "Spine2");
            warrior.idxL = Bone(wgo.transform, "LeftHandIndex1"); warrior.thumbL = Bone(wgo.transform, "LeftHandThumb1"); warrior.armL = Bone(wgo.transform, "LeftArm");
            warrior.idxR = Bone(wgo.transform, "RightHandIndex1"); warrior.thumbR = Bone(wgo.transform, "RightHandThumb1"); warrior.armR = Bone(wgo.transform, "RightForeArm");
            // a warrior, not a pilgrim: the robe hem cut higher (boots and shins show)
            foreach (var mr in wgo.GetComponentsInChildren<MeshRenderer>()) if (mr.sharedMaterial && mr.sharedMaterial.shader.name.Contains("Robe"))
            { var wm = new Material(mr.sharedMaterial) { name = "M_warrior_robe" }; if (wm.HasProperty("_HemCut")) wm.SetFloat("_HemCut", 0.36f); AssetDatabase.CreateAsset(wm, GEN + "/M_warrior_robe.mat"); mr.sharedMaterial = wm; }
            warrior.bowProp = Model(BA + "/Props/Boss_Bow.fbx", root, PropMat).transform; warrior.bowProp.name = "WarriorBow";
            warrior.swordProp = Model(BA + "/Props/Boss_Sword.fbx", root, PropMat).transform; warrior.swordProp.name = "WarriorSword";
            warrior.bladeR = warrior.swordProp.GetComponentsInChildren<Renderer>().Where(r => r.name.Contains("Steel")).ToArray();
            wgo.transform.position = new Vector3(0, 0, -14f);
            world.pilgrim = wgo.transform;

            // ---- overlays: subtitles, titles, fades
            var plate = B.Obj("SubtitlePlate", root).transform;
            var ids = new[] { "sub_b1", "sub_b2", "sub_b3", "sub_b4", "sub_b5" };
            var subs = ids.Select(id => WB.TextQuad(id, plate, id, 0.00062f, B.Bone, B.BoneDim, new Color(0.9f, 0.3f, 0.1f))).ToArray();
            var titleRoot = B.Obj("TitleRoot", root).transform;
            Renderer Title(string id, float mpp, float y) { var r = WB.TextQuad(id, titleRoot, id, mpp, B.Bone, new Color(0.62f, 0.66f, 0.72f), new Color(0.5f, 0.75f, 1f)); r.transform.localPosition = new Vector3(0, y, 0); return r; }
            var tV = Title("bt_vritra", 0.0042f, 0.5f); var tVs = Title("bt_vritra_sub", 0.0030f, -0.55f);
            var tA = Title("bt_again", 0.0036f, 0f); var tR = Title("bt_rivers", 0.0038f, 0.45f); var tC = Title("bt_ch1", 0.0028f, -0.4f);
            var fm = B.Mat("M_boss_fade", "ASTHI/ScreenFade"); fm.SetColor("_Color", Color.black); fm.SetFloat("_Alpha", 1f); EditorUtility.SetDirty(fm);
            var fadeGo = B.Obj("Fade", root); fadeGo.transform.localScale = new Vector3(3f, 3f, 1f); var fq = B.Renderer(fadeGo, B.Quad("Quad"), fm);
            var hm = B.Mat("M_boss_hit", "ASTHI/ScreenFade"); hm.SetColor("_Color", new Color(0.9f, 0.4f, 0.15f)); hm.SetFloat("_Alpha", 0f); EditorUtility.SetDirty(hm);
            var hitGo = B.Obj("HitFlash", root); hitGo.transform.localScale = new Vector3(3f, 3f, 1f); var hq = B.Renderer(hitGo, B.Quad("Quad"), hm); hq.enabled = false;


            // ---- the still lake mirrors the world: copies under a (1, -1, 1) root, clipped below the water line
            var mirGo = B.Obj("Mirror", root); var mirRoot = B.Obj("MirrorRoot", mirGo.transform).transform; mirRoot.localScale = new Vector3(1f, -1f, 1f);
            var mirror = mirGo.AddComponent<BossMirror>(); mirror.root = mirRoot;
            var mirMats = new Dictionary<Material, Material>();
            Material MirMat(Material m)
            {
                if (!m) return m;
                if (mirMats.TryGetValue(m, out var mm)) return mm;
                if (!m.HasProperty("_ClipSide") && m.renderQueue < 2900) { mirMats[m] = m; return m; }
                string path = GEN + "/" + m.name + "_mirror.mat";
                if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
                mm = new Material(m) { name = m.name + "_mirror" }; mm.SetFloat("_ClipSide", -1f); if (m.renderQueue >= 2900) mm.renderQueue = 2850; AssetDatabase.CreateAsset(mm, path);
                mirMats[m] = mm; return mm;
            }
            void Mirror(Renderer r)
            {
                if (!r) return;
                var go = B.Obj(r.name + "_m", mirRoot);
                var mf = r.GetComponent<MeshFilter>(); MeshFilter dmf = null;
                if (mf) { dmf = go.AddComponent<MeshFilter>(); dmf.sharedMesh = mf.sharedMesh; }
                var dr = go.AddComponent<MeshRenderer>(); dr.sharedMaterials = r.sharedMaterials.Select(MirMat).ToArray();
                dr.shadowCastingMode = ShadowCastingMode.Off; dr.receiveShadows = false; dr.lightProbeUsage = LightProbeUsage.Off; dr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                mirror.pairs.Add(new BossMirror.Pair { src = r.transform, dst = go.transform, srcR = r, dstR = dr, srcF = mf, dstF = dmf });
            }
            if (false) foreach (var r in new Renderer[] { serpent.bodyR }) Mirror(r);
            var skins = new SkinnedMeshRenderer[0]; mirror.skins = skins; mirror.skinDst = new MeshFilter[0];
            for (int i = 0; i < skins.Length; i++)
            {
                var go = B.Obj(skins[i].name + "_m", mirRoot); mirror.skinDst[i] = go.AddComponent<MeshFilter>();
                var dr = go.AddComponent<MeshRenderer>(); dr.sharedMaterials = skins[i].sharedMaterials; dr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // ---- the director
            var dir = root.gameObject.AddComponent<BossDirector>();
            dir.world = world; dir.serpent = serpent; dir.arsenal = arsenal; dir.warrior = warrior; dir.rig = rig; dir.head = cam;
            dir.lanceProto = lance.transform; dir.subtitlePlate = plate; dir.titleRoot = titleRoot; dir.emberLight = ember; dir.frostLight = frost;
            dir.lanceTrail = Glow("lance_trail", new Color(1f, 0.38f, 0.08f), 4f, 2.2f); dir.emberTrail = arsenal.emberTrailMat;
            dir.waterMat = waterMat; dir.snowMat = snowMat; dir.spray = null; sprayGo.SetActive(false);     // no sparks, ever
            // ---- dust: veils over the dunes, billows where the dragon ploughs the sand
            var dustGo = B.Obj("Dust", root); var dmf = dustGo.AddComponent<MeshFilter>(); var dmr = dustGo.AddComponent<MeshRenderer>();
            var dustMat = B.Mat("M_boss_dust", "ASTHI/BossDust"); dustMat.SetFloat("_Bright", 1.0f); dustMat.SetFloat("_Soft", 1f); EditorUtility.SetDirty(dustMat);
            dmr.sharedMaterial = dustMat; dmr.shadowCastingMode = ShadowCastingMode.Off; dmr.receiveShadows = false;
            var dust = dustGo.AddComponent<BossDust>(); dust.mf = dmf;
            // ---- the dragon, faked: two depth cards cut from the reference paintings; the serpent fights on, unseen
            var cardRoot = B.Obj("DragonCards", root); var card = cardRoot.AddComponent<BossCard>();
            BossCard.Pose MakePose(string n, float hm, float sandV, Vector2 hu, Vector2 eu, Vector2 mu, Vector2 su, float reach, Vector4 headSh, Vector4 mouthSh, Vector4 wingSh)
            {
                string tp = BA + "/card" + n + ".png"; var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
                if (ti) { ti.wrapMode = TextureWrapMode.Clamp; ti.alphaIsTransparency = true; ti.sRGBTexture = true; ti.mipmapEnabled = true; ti.maxTextureSize = 2048;
                          ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_4x4 }); ti.SaveAndReimport(); }
                var mesh = CardMesh("BossCard" + n, BA + "/card" + n + "_grid.bytes", hm, 0.8f, 90f, sandV, out var anc);
                var mat = B.Mat("M_boss_card" + n, "ASTHI/BossCard"); mat.SetTexture("_MainTex", B.T(tp));
                mat.SetVector("_HeadUV", headSh); mat.SetVector("_MouthUV", mouthSh); mat.SetVector("_WingUV", wingSh); mat.SetFloat("_Fog", 0.4f); mat.SetFloat("_Bright", 1f); EditorUtility.SetDirty(mat);
                var go = B.Obj("Card" + n, cardRoot.transform); var r = B.Renderer(go, mesh, mat); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                return new BossCard.Pose { root = go.transform, r = r, head = anc(hu.x, hu.y), eye = anc(eu.x, eu.y), mouth = anc(mu.x, mu.y), snout = anc(su.x, su.y), reach = reach };
            }
            card.strike = MakePose("39", 62f, 0.825f, new Vector2(0.32f, 0.57f), new Vector2(0.224f, 0.537f), new Vector2(0.43f, 0.67f), new Vector2(0.21f, 0.70f), 12f, new Vector4(0.30f, 0.42f, 0.3f, 12f), new Vector4(0.43f, 0.33f, 0.07f, 0f), Vector4.zero);
            card.rear = MakePose("40", 72f, 0.70f, new Vector2(0.63f, 0.47f), new Vector2(0.69f, 0.44f), new Vector2(0.62f, 0.60f), new Vector2(0.72f, 0.53f), 8f, new Vector4(0.63f, 0.52f, 0.25f, 8f), new Vector4(0.62f, 0.40f, 0.06f, 0f), new Vector4(0.12f, 0.78f, 0.4f, 1.4f));
            card.headP = B.Obj("AimHead", cardRoot.transform).transform; card.eyeP = B.Obj("AimEye", cardRoot.transform).transform;
            card.mouthP = B.Obj("AimMouth", cardRoot.transform).transform; card.snoutP = B.Obj("AimSnout", cardRoot.transform).transform;
            card.sp = serpent; card.dust = dust;
            serpent.aHead = card.headP; serpent.aEye = card.eyeP; serpent.aMouth = card.mouthP; serpent.aSnout = card.snoutP;
            foreach (var r0 in new Renderer[] { serpent.bodyR, serpent.headR, serpent.maneR, serpent.whiskers ? serpent.whiskers.GetComponent<Renderer>() : null }) if (r0) r0.enabled = false;
            dir.fade = fq; dir.hitFlash = hq;
            dir.titleVritra = tV; dir.titleVritraSub = tVs; dir.titleAgain = tA; dir.titleRivers = tR; dir.titleCh1 = tC;
            dir.subtitles = subs; dir.subtitleIds = ids;
            dir.dais = 0f; dir.nextScene = "StartMenu"; dir.mirror = mirror; card.dir = dir; dir.card = card;
            var hero = wgo.AddComponent<DesertHero>(); hero.w = warrior; hero.dir = dir; hero.rig = rig; hero.head = cam;
            hero.arrowProto = arsenal.arrowProto; hero.trailMat = arsenal.emberTrailMat; dir.hero = hero; dir.sandMat = sandMat;
            rig.transform.position = new Vector3(0f, 0f, -20f);

            EditorSceneManager.SaveScene(scene, A + "/Scenes/Boss.unity");
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path.EndsWith("Boss.unity"))) list.Add(new EditorBuildSettingsScene(A + "/Scenes/Boss.unity", true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("[ASTHI] boss scene built");
        }

        // ------------------------------------------------------------------ preview: a scripted player fights in first person
        class Bot
        {
            public BossDirector dir; public BossArsenal ars; public BossSerpent sp; public AsthiRig rig; public Camera cam;
            public float yaw, pitch; float yawVel, pitchVel; public Vector3 headPos;
            Vector3 lPos, rPos; Quaternion lRot = Quaternion.identity, rRot = Quaternion.identity;
            float bowT = -1f, surfaceSeen = -1f, finalSwing = -1f; int shots, staggerShots; bool lungeSwing, released; float t;
            BossDirector.S lastState; BossDirector.A lastAct;
            public readonly HashSet<int> blockSerials = new HashSet<int> { 3 }, missSerials = new HashSet<int> { 7 };
            Vector3 lookSm; bool lookInit;

            Quaternion View => Quaternion.Euler(pitch, yaw, 0);
            public void Init() { yaw = 0f; pitch = -4f; headPos = new Vector3(0, DAIS + 1.62f, 0); lPos = headPos + new Vector3(-0.25f, -0.55f, 0.2f); rPos = headPos + new Vector3(0.26f, -0.45f, 0.3f); }

            public void Tick(float dt)
            {
                t += dt;
                if (dir.state != lastState) { lastState = dir.state; staggerShots = 0; }
                if (dir.act != lastAct) { if (dir.act == BossDirector.A.Surface) surfaceSeen = t; if (dir.act == BossDirector.A.Lunge) lungeSwing = false; lastAct = dir.act; }
                headPos = new Vector3(Mathf.Sin(t * 0.31f) * 0.04f, DAIS + 1.62f + Mathf.Sin(t * 0.47f) * 0.015f, Mathf.Sin(t * 0.23f) * 0.03f);
                // --- where to look
                Vector3 look = sp.HeadCenter;
                var incoming = dir.lances.Where(l => !l.dead && !l.reflected).OrderBy(l => Vector3.Distance(l.pos, headPos)).FirstOrDefault();
                if (dir.act == BossDirector.A.Charge || dir.act == BossDirector.A.Volley) look = Vector3.Lerp(sp.Mouth, incoming != null ? incoming.pos : sp.Mouth, incoming != null ? 0.35f : 0f);
                if (dir.act == BossDirector.A.Under || dir.act == BossDirector.A.Dive) look = lookInit ? lookSm : look;
                if (dir.act == BossDirector.A.Surface && t - surfaceSeen < 0.35f) look = lookSm;
                if (bowT >= 0f) look = Vector3.Lerp(sp.HeadCenter, TargetEye(), 0.8f);
                if (dir.act == BossDirector.A.Lunge || dir.act == BossDirector.A.FinalLunge) look = sp.Snout;
                if (!lookInit) { lookSm = look; lookInit = true; }
                lookSm = Vector3.Lerp(lookSm, look, 1f - Mathf.Exp(-dt * 6f));
                var d = lookSm - headPos;
                float wy = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, wp = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
                wp = Mathf.Clamp(wp * 0.85f - 3f, -45f, 30f);
                yaw = Mathf.SmoothDampAngle(yaw, wy, ref yawVel, 0.22f, 200f, dt);
                pitch = Mathf.SmoothDampAngle(pitch, wp, ref pitchVel, 0.25f, 120f, dt);
                var view = View; var flat = Quaternion.Euler(0, yaw, 0);
                // --- resting hands: blade up and forward on the right, the bow low on the left
                var rRest = headPos + flat * new Vector3(0.3f, -0.55f, 0.32f);
                var rBlade = (flat * new Vector3(0.22f, 0.32f, 0.92f)).normalized;
                var lRest = headPos + flat * new Vector3(-0.3f, -0.66f, 0.12f);
                var lRestRot = flat * Quaternion.Euler(10f, 0, 0);
                Vector3 rWant = rRest, bladeWant = rBlade; Vector3 lWant = lRest; Quaternion lWantRot = lRestRot;
                float lt = 0f, rt = 0f; bool swinging = false;
                // --- the sword meets each incoming lance: approach its line, then a real-time swing through the moment it arrives
                float ts = Mathf.Max(dir.TimeScale, 0.05f);
                BossDirector.Lance next = null; float nextEta = 9f; Vector3 nextAt = Vector3.zero;
                foreach (var l in dir.lances)
                {
                    if (l.dead || l.reflected) continue;
                    var dl = l.vel.normalized;
                    float s0 = Vector3.Dot(headPos - l.pos, dl) - 1.05f;
                    if (s0 < -0.3f) continue;
                    float eta = Mathf.Max(0f, s0) / Mathf.Max(l.vel.magnitude * ts, 0.5f);
                    if (eta < nextEta) { nextEta = eta; next = l; nextAt = l.pos + dl * Mathf.Max(0f, s0); }
                }
                if (next != null && nextEta < 0.55f)
                {
                    int kind = missSerials.Contains(next.serial) ? 2 : blockSerials.Contains(next.serial) ? 1 : 0;
                    var dl = next.vel.normalized;
                    var side = Vector3.Cross(Vector3.up, dl).normalized * (next.serial % 2 == 0 ? 1f : -1f);
                    var blade = (Vector3.up * 0.75f - dl * 0.55f + side * 0.2f).normalized;
                    if (kind != 2)
                    {
                        float off = kind == 0 ? Mathf.Clamp(nextEta / 0.12f, -1.4f, 1f) * 0.45f : 0.02f;
                        var hand = nextAt - blade * 0.62f + side * off;
                        float approach = Mathf.SmoothStep(0f, 1f, (0.55f - nextEta) / 0.3f);
                        rWant = Vector3.Lerp(rRest, hand, approach);
                        bladeWant = Vector3.Slerp(rBlade, blade, approach);
                        swinging = true;
                    }
                }
                // --- the lunge: a big diagonal cut across the snout
                if ((dir.act == BossDirector.A.Lunge) && dir.LungeEta < 0.4f && dir.LungeEta > -0.2f)
                {
                    var toS = (dir.LungeSnout - headPos).normalized; var side = Vector3.Cross(Vector3.up, toS).normalized;
                    float u = Mathf.Clamp01((0.4f - dir.LungeEta) / 0.4f);
                    rWant = headPos + toS * 0.55f + side * Mathf.Lerp(0.5f, -0.45f, u) + Vector3.up * Mathf.Lerp(0.15f, -0.25f, u);
                    bladeWant = (toS * 0.8f + Vector3.up * 0.35f - side * 0.3f).normalized;
                }
                // --- the final swing
                if (dir.state == BossDirector.S.Finale && dir.TimeScale < 0.2f)
                {
                    if (finalSwing < 0f) finalSwing = t + 1.2f;
                    float u = Mathf.Clamp01((t - finalSwing) / 0.25f);
                    var toS = (sp.Snout - headPos).normalized; var side = Vector3.Cross(Vector3.up, toS).normalized;
                    rWant = headPos + toS * 0.5f + side * Mathf.Lerp(0.4f, -0.3f, u) + Vector3.up * Mathf.Lerp(0.1f, -0.4f, u);
                    bladeWant = Vector3.Slerp((Vector3.up * 0.75f + side * 0.6f + toS * 0.1f).normalized, (-Vector3.up * 0.3f - side * 0.9f + toS * 0.2f).normalized, u);
                }
                // --- the bow: during a stagger (and for a sunfire shot), raise, draw, hold, loose
                bool wantShot = dir.state == BossDirector.S.Stagger && dir.StateTime > 1.7f && staggerShots < 2 && (sp.eyeLOut == false || sp.eyeROut == false);
                if (bowT < 0f && wantShot && (staggerShots == 0 || dir.StateTime > 4.6f)) { bowT = 0f; released = false; }
                if (bowT >= 0f)
                {
                    bowT += dt;
                    var eye = TargetEye();
                    bool miss = shots == 0;                                        // the first arrow of the fight glances off the brow
                    if (miss) eye += Vector3.up * sp.headScale * 0.075f + sp.head.right * sp.headScale * 0.02f;
                    var aim = (eye - headPos).normalized;
                    for (int k = 0; k < 3; k++)
                    {
                        var Lp = headPos + aim * 0.62f + Vector3.down * 0.06f + flat * Vector3.left * 0.04f;
                        var start = Lp + Vector3.up * 0.045f + aim * 0.15f;
                        float flight = Vector3.Distance(start, eye) / 82f;
                        var tgt = eye + Vector3.up * 0.5f * 9.81f * 0.55f * flight * flight;
                        aim = (tgt - start).normalized;
                    }
                    lt = 1f;
                    var Lw = headPos + aim * 0.62f + Vector3.down * 0.06f + flat * Vector3.left * 0.04f;
                    float raise = Mathf.SmoothStep(0, 1, bowT / 0.3f);
                    lWant = Vector3.Lerp(lRest, Lw, raise); lWantRot = Quaternion.Slerp(lRestRot, Quaternion.LookRotation(aim, Vector3.up), raise);
                    if (bowT > 0.35f)
                    {
                        rt = 1f;
                        float pull = Mathf.SmoothStep(0, 1, (bowT - 0.35f) / 0.6f);
                        rWant = Vector3.Lerp(rRest, Lw - aim * 0.70f, pull);
                    }
                    float releaseAt = 0.35f + 1.3f + (ars.embers > 0 ? 0.6f : 0.35f);
                    if (bowT > releaseAt) { rt = 0f; }
                    if (bowT > releaseAt && !released) { released = true; shots++; staggerShots++; }
                    if (bowT > releaseAt + 0.55f) bowT = -1f;
                }
                // --- move the hands (fast but not teleporting)
                float k1 = 1f - Mathf.Exp(-dt * 30f);
                lPos = Vector3.Lerp(lPos, lWant, k1); lRot = Quaternion.Slerp(lRot, lWantRot, k1);
                rPos = swinging || dir.act == BossDirector.A.Lunge || dir.state == BossDirector.S.Finale ? rWant : Vector3.Lerp(rPos, rWant, k1);
                var bw = bladeWant.normalized; var fw = Vector3.Cross(bw, Vector3.Cross(flat * Vector3.forward, bw)).normalized; if (fw.sqrMagnitude < 0.01f) fw = flat * Vector3.forward;
                var swordRot = Quaternion.LookRotation(Vector3.Cross(flat * Vector3.right, bw).normalized, bw);
                rRot = swordRot * Quaternion.Inverse(Quaternion.Euler(75f, 0f, 0f));
                rig.leftHand.SetPositionAndRotation(lPos, lRot); rig.rightHand.SetPositionAndRotation(rPos, rRot);
                AsthiInput.PreviewLeftTrigger = lt; AsthiInput.PreviewRightTrigger = rt;
                cam.transform.SetPositionAndRotation(headPos, view);
            }

            Vector3 TargetEye() => !sp.eyeLOut ? sp.EyeL : sp.EyeR;
        }


        // third-person desert player for previews: strafes the arena, slashes fire away, rolls under wing strikes, shoots the eyes in a stagger
        class HeroBot
        {
            public BossDirector dir; float t, bowT = -1f, slashCd, rollCd; int lunges;
            public void Tick(float dt)
            {
                t += dt; var h = dir.hero; var sp = dir.serpent;
                AsthiInput.PreviewMove = new Vector2(Mathf.Sin(t * 0.35f) * 0.8f, Mathf.Cos(t * 0.23f) * 0.25f);
                AsthiInput.PreviewRightTrigger = 0f; AsthiInput.PreviewButtonA = false;
                slashCd -= dt; rollCd -= dt;
                float ts = Mathf.Max(dir.TimeScale, 0.05f);
                foreach (var l in dir.lances)
                {
                    if (l.dead || l.reflected) continue;
                    float eta = (Vector3.Distance(l.pos, h.Chest) - 2.2f) / Mathf.Max(l.vel.magnitude * ts, 1f);
                    if (eta < 0.12f && slashCd <= 0f) { AsthiInput.PreviewRightTrigger = 1f; slashCd = 0.45f; }
                }
                if (dir.act == BossDirector.A.Lunge && dir.LungeEta < 0.35f && rollCd <= 0f)
                {
                    if (lunges++ % 2 == 0) { AsthiInput.PreviewButtonA = true; } else AsthiInput.PreviewRightTrigger = 1f;
                    rollCd = 1.2f;
                }
                if (dir.state == BossDirector.S.Finale && dir.TimeScale < 0.2f && t % 2f < dt * 2f) AsthiInput.PreviewRightTrigger = 1f;
                bool stagger = dir.state == BossDirector.S.Stagger && dir.StateTime > 1.6f;
                if (bowT < 0f && stagger) bowT = 0f;
                if (bowT >= 0f)
                {
                    bowT += dt; AsthiInput.PreviewMove = Vector2.zero;
                    AsthiInput.PreviewLeftTrigger = bowT < 1.3f ? 1f : 0f;
                    if (bowT > 1.8f) bowT = stagger ? 0f : -1f;
                }
                else AsthiInput.PreviewLeftTrigger = 0f;
            }
        }

        static Camera PrepCam(out MeadowWorld world)
        {
            world = Object.FindObjectOfType<MeadowWorld>(); world.externalClock = true;
            var rig = Object.FindObjectOfType<AsthiRig>();
            foreach (var mb in rig.GetComponentsInChildren<MonoBehaviour>(true)) if (mb.GetType().Name.Contains("TrackedPose")) mb.enabled = false;
            return rig.head;
        }

        public static void RenderTest() => Render(3f, 1280, 720, "BossTest");
        public static void RenderIntro() => Render(4f, 1920, 1080, "BossIntro", 15f);
        public static void RenderCards() => Render(8f, 1280, 720, "BossCards", 72f);
        public static void RenderFull() => Render(24f, 1920, 1080, "Boss");
        public static void BuildAndTest() { Build(); RenderTest(); }

        public static void Render(float fps, int w, int h, string name, float maxT = 420f)
        {
            EditorSceneManager.OpenScene(A + "/Scenes/Boss.unity", OpenSceneMode.Single);
            var cam = PrepCam(out var world);
            var dir = Object.FindObjectOfType<BossDirector>(); dir.preview = true;
            AsthiInput.PreviewOverride = true; AsthiInput.PreviewHandsValid = true;
            AsthiSfx.PreviewMode = true; AsthiSfx.ResetLog();
            Random.InitState(11);
            var bot = new Bot { dir = dir, ars = dir.arsenal, sp = dir.serpent, rig = dir.rig, cam = cam }; bot.Init();
            var hbot = new HeroBot { dir = dir };
            cam.transform.SetPositionAndRotation(bot.headPos, Quaternion.identity);
            dir.Begin();
            var rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32); var rt2 = new RenderTexture(w * 2, h * 2, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            string outDir = "C:/Dev/work/preview/" + name;
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            float dt = 1f / 24f, t = 0f, nextGrab = 0f; int frame = 0; var last = dir.state; Vector3 look = dir.CamLook;
            while (t < maxT)
            {
                t += dt;
                if (dir.state != last) { Debug.Log($"[ASTHI] boss t={t:F1}s -> {dir.state} (phase {dir.phase}, hits {dir.hits}, posture {dir.posture:F0})"); last = dir.state; }
                if (name == "BossIntro" && Mathf.Repeat(t, 1f) < dt) { var sp0 = dir.serpent; Debug.Log($"[ASTHI] dbg t={t:F1} head {sp0.HeadPos} r0 {sp0.RingCenter(0)} r8 {sp0.RingCenter(8)} r16 {sp0.RingCenter(16)} r30 {sp0.RingCenter(30)} r80 {sp0.RingCenter(80)} r150 {sp0.RingCenter(150)} cam {cam.transform.position}"); }
                bool heroPlay = dir.hero && dir.hero.active;
                if (heroPlay) hbot.Tick(dt);
                else if (!dir.ThirdPerson) bot.Tick(dt);
                else { AsthiInput.PreviewLeftTrigger = 0; AsthiInput.PreviewRightTrigger = 0; }
                dir.Tick(dt);
                if (heroPlay)
                {
                    cam.fieldOfView = 58f;
                    var focus = Vector3.Lerp(dir.hero.Chest, dir.serpent.HeadCenter, 0.35f);
                    cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(focus - cam.transform.position), 1f - Mathf.Exp(-dt * 5f));
                }
                else if (dir.ThirdPerson)
                {
                    look = Vector3.Lerp(look, dir.CamLook, 1f - Mathf.Exp(-dt * 4f));
                    var shake = dir.Shake * 0.6f * new Vector3(Mathf.PerlinNoise(t * 9f, 1f) - 0.5f, Mathf.PerlinNoise(t * 9f, 7f) - 0.5f, 0);
                    cam.fieldOfView = dir.CamFov;
                    cam.transform.SetPositionAndRotation(dir.CamEye, Quaternion.LookRotation(dir.CamLook - dir.CamEye) * Quaternion.Euler(shake.y * 4f, shake.x * 4f, 0));
                }
                else
                {
                    cam.fieldOfView = 78f;
                    if (dir.Shake > 0.01f) cam.transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(t * 11f, 3f) - 0.5f) * dir.Shake * 5f, (Mathf.PerlinNoise(t * 11f, 9f) - 0.5f) * dir.Shake * 5f, 0);
                }
                if (dir.state == BossDirector.S.Done) break;
                if (t + 1e-4f < nextGrab) continue;
                nextGrab += 1f / fps;
                // the overlays follow the camera (the director placed them against the head transform before the camera moved)
                if (dir.fade && dir.fade.enabled) dir.fade.transform.SetPositionAndRotation(cam.transform.position + cam.transform.forward * 0.25f, cam.transform.rotation);
                if (dir.hitFlash && dir.hitFlash.enabled) dir.hitFlash.transform.SetPositionAndRotation(cam.transform.position + cam.transform.forward * 0.24f, cam.transform.rotation);
                foreach (var bb in Object.FindObjectsOfType<AsthiBillboard>()) bb.Face(cam.transform);
                if (dir.card && dir.card.dust) dir.card.dust.Tick(0f, cam.transform, Vector2.zero);
                cam.targetTexture = rt2; cam.Render(); Graphics.Blit(rt2, rt);          // 2x supersampled
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); tex.Apply(false);
                File.WriteAllBytes($"{outDir}/f_{frame:D5}.jpg", tex.EncodeToJPG(95));
                frame++;
            }
            cam.targetTexture = null; RenderTexture.active = null;
            AsthiSfx.SaveLog($"C:/Dev/work/preview/{name}_audio.log");
            AsthiSfx.PreviewMode = false; AsthiInput.PreviewOverride = false;
            File.WriteAllText($"C:/Dev/work/preview/{name}_length.txt", t.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
            Debug.Log($"[ASTHI] boss preview: {frame} frames, {t:F1}s, hits {dir.hits}, state {dir.state}");
        }

        /// Look-dev stills: the serpent from the side and head-on, the weapons in first person, the warrior.
        public static void RenderLook()
        {
            EditorSceneManager.OpenScene(A + "/Scenes/Boss.unity", OpenSceneMode.Single);
            var cam = PrepCam(out var world);
            var dir = Object.FindObjectOfType<BossDirector>(); dir.preview = true;
            AsthiInput.PreviewOverride = true; AsthiSfx.PreviewMode = true; AsthiSfx.ResetLog();
            dir.Begin();
            var sp = dir.serpent; var ars = dir.arsenal; var rig = dir.rig;
            string outDir = "C:/Dev/work/preview/BossLook"; Directory.CreateDirectory(outDir);
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 }; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            void Shot(string n, Vector3 eye, Vector3 at, float fov)
            {
                cam.fieldOfView = fov; cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                foreach (var bb in Object.FindObjectsOfType<AsthiBillboard>()) bb.Face(cam.transform);
                cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0, false); tex.Apply(false);
                File.WriteAllBytes($"{outDir}/{n}.jpg", tex.EncodeToJPG(92));
            }
            void Run(float sec) { for (float t = 0; t < sec; t += 1f / 24f) { sp.Tick(1f / 24f, new Vector3(0, 2, 0)); world.Tick(1f / 24f); } }
            dir.warrior.gameObject.SetActive(false);
            dir.Tick(0.01f); dir.fade.gameObject.SetActive(false); dir.hitFlash.gameObject.SetActive(false);
            foreach (var r in dir.subtitles) r.gameObject.SetActive(false);
            // 1. circling: the coils around the dais
            sp.Init(new Vector3(-30f, 5f, 0f), Vector3.forward); sp.Circle(30f, 4f, 0.2f, 5.5f); Run(9f);
            Shot("1_circle_fp", new Vector3(0, 1.97f, 0), sp.HeadCenter, 78f);
            Shot("2_circle_wide", new Vector3(-14f, 9f, -46f), new Vector3(0, 4, 0), 55f);
            // 2. the head in profile and head-on (stagger distance)
            var d = new Vector3(0, 0, 1);
            sp.Glide(new Vector3(0, -1.5f, 12f), new Vector3(0, 2, 0), 1f); Run(5f);
            Shot("3_head_front", new Vector3(0, 1.97f, 0), sp.HeadCenter, 70f);
            Shot("4_head_side", sp.HeadCenter + new Vector3(16f, -2f, -3f), sp.HeadCenter + Vector3.down * 3f, 55f);
            Shot("5_head_close", sp.HeadCenter + new Vector3(5f, 1f, 6f), sp.HeadCenter, 50f);
            // 3. the weapons in first person
            sp.Glide(new Vector3(-8f, 4f, 26f), new Vector3(0, 2, 0), 1f); Run(3f);
            var head = new Vector3(0, 1.97f, 0);
            var flat = Quaternion.identity;
            rig.leftHand.SetPositionAndRotation(head + new Vector3(-0.24f, -0.52f, 0.24f), Quaternion.Euler(10f, 0, 0));
            var bw = new Vector3(0.12f, 0.62f, 0.78f).normalized;
            var swordRot = Quaternion.LookRotation(Vector3.Cross(Vector3.right, bw).normalized, bw);
            rig.rightHand.SetPositionAndRotation(head + new Vector3(0.24f, -0.42f, 0.36f), swordRot * Quaternion.Inverse(Quaternion.Euler(75f, 0f, 0f)));
            AsthiInput.PreviewLeftTrigger = 0; AsthiInput.PreviewRightTrigger = 0;
            for (int i = 0; i < 20; i++) ars.Tick(1f / 24f, 1f / 24f);
            Shot("6_fp_rest", head, head + new Vector3(0, -0.15f, 1f), 78f);
            var aim = (sp.EyeL - head).normalized;
            var L = head + aim * 0.62f + Vector3.down * 0.06f + Vector3.left * 0.04f;
            rig.leftHand.SetPositionAndRotation(L, Quaternion.LookRotation(aim, Vector3.up));
            rig.rightHand.SetPositionAndRotation(L - aim * 0.7f, Quaternion.LookRotation(aim, Vector3.up));
            AsthiInput.PreviewLeftTrigger = 1;
            for (int i = 0; i < 10; i++) ars.Tick(1f / 24f, 1f / 24f);
            AsthiInput.PreviewRightTrigger = 1;
            for (int i = 0; i < 40; i++) ars.Tick(1f / 24f, 1f / 24f);
            Shot("7_fp_draw", head, head + aim, 78f);
            Shot("8_bow_side", head + new Vector3(1.2f, 0.1f, 0.4f), head + aim * 0.3f, 50f);
            // 4. the warrior on the dais
            dir.warrior.gameObject.SetActive(true); dir.warrior.transform.SetPositionAndRotation(new Vector3(0, DAIS, 0), Quaternion.identity);
            dir.warrior.Snap(); dir.warrior.Play("Idle", 0f); for (int i = 0; i < 30; i++) dir.warrior.Tick(1f / 24f);
            Shot("9_warrior_back", new Vector3(1.4f, 1.3f, -3.6f), new Vector3(0, 1.1f, 0), 50f);
            Shot("10_warrior_front", new Vector3(-1.2f, 1.2f, 3.4f), new Vector3(0, 1.1f, 0), 50f);
            dir.warrior.Play("Jump", 0f, 1f); for (int i = 0; i < 32; i++) dir.warrior.Tick(1f / 24f);
            Shot("11_warrior_jump", new Vector3(4.5f, 1.0f, 1.5f), new Vector3(0, 1.4f, 1.5f), 50f);
            cam.targetTexture = null; RenderTexture.active = null;
            AsthiSfx.PreviewMode = false; AsthiInput.PreviewOverride = false;
            Debug.Log("[ASTHI] boss look done");
        }
    }
}
