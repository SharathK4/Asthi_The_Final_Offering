// ASTHI — builds the Title and Story scenes from generated assets (idempotent; safe to re-run).
// Headless:  Unity.exe -batchmode -projectPath <proj> -executeMethod Asthi.EditorTools.AsthiSceneBuilder.BuildAll -quit
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Asthi;

namespace Asthi.EditorTools
{
    public static class AsthiSceneBuilder
    {
        const string A = "Assets/ASTHI";
        const string ART = A + "/Art";
        const string GEN = A + "/Generated";
        internal static Dictionary<string, Vector2Int> textSize = new Dictionary<string, Vector2Int>();

        [MenuItem("ASTHI/Build/All Scenes")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(GEN);
            ImportSettings();
            AssetDatabase.Refresh();
            BuildTitle();
            BuildStory();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(A + "/Scenes/Title.unity", true),
                new EditorBuildSettingsScene(A + "/Scenes/Story.unity", true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("[ASTHI] Scenes built.");
        }

        // ------------------------------------------------------------------ import settings
        internal static void Tex(string path, int max, bool srgb, bool mips, TextureImporterFormat android, TextureImporterFormat standalone, bool alpha = true,
                        TextureImporterNPOTScale npot = TextureImporterNPOTScale.ToLarger)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[ASTHI] no texture " + path); return; }
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.mipmapEnabled = mips;
            // Unity silently refuses block compression for mipmapped NPOT textures kept at native size,
            // so mipmapped textures are resampled to POT (all mapping is normalised UV, aspect lives in the meshes).
            ti.npotScale = mips ? npot : TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear;
            ti.anisoLevel = mips ? 8 : 1;
            ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.maxTextureSize = max;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = max, format = android });
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Standalone", overridden = true, maxTextureSize = max, format = standalone });
            ti.SaveAndReimport();
        }

        internal static void ImportSettings()
        {
            Tex(ART + "/Title/title_albedo.png", 8192, true, true, TextureImporterFormat.ASTC_6x6, TextureImporterFormat.DXT1, false);
            Tex(ART + "/Title/title_masks.png", 2048, false, true, TextureImporterFormat.ASTC_5x5, TextureImporterFormat.DXT5);
            Tex(ART + "/Title/title_reveal.png", 2048, false, false, TextureImporterFormat.RGBA32, TextureImporterFormat.RGBA32);
            foreach (var p in Directory.GetFiles(ART + "/Story", "story_*.png").Select(x => x.Replace('\\', '/')))
            {
                if (p.EndsWith("_reveal.png")) Tex(p, 2048, false, false, TextureImporterFormat.RGBA32, TextureImporterFormat.RGBA32);
                else Tex(p, 4096, true, true, TextureImporterFormat.ASTC_5x5, TextureImporterFormat.DXT1, false, TextureImporterNPOTScale.ToNearest);
            }
            foreach (var p in Directory.GetFiles(ART + "/Text", "*.png").Select(x => x.Replace('\\', '/')))
            {
                Tex(p, 4096, false, true, TextureImporterFormat.ASTC_4x4, TextureImporterFormat.DXT5);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                ti.GetSourceTextureWidthAndHeight(out int sw, out int sh);   // true aspect, not the POT-resampled size
                textSize[Path.GetFileNameWithoutExtension(p)] = new Vector2Int(sw, sh);
            }
            foreach (var p in Directory.GetFiles(A + "/Resources/Audio", "*.wav").Select(x => x.Replace('\\', '/')))
            {
                var ai = AssetImporter.GetAtPath(p) as AudioImporter; if (ai == null) continue;
                bool music = Path.GetFileName(p).StartsWith("mus_");
                bool loop = Path.GetFileName(p).StartsWith("amb_") || Path.GetFileName(p).StartsWith("drone_");
                ai.forceToMono = false;
                ai.loadInBackground = false;
                ai.defaultSampleSettings = new AudioImporterSampleSettings
                {
                    loadType = music || loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                    compressionFormat = AudioCompressionFormat.Vorbis,
                    quality = music ? 0.8f : 0.7f,
                    sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate,
                };
                ai.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ helpers
        internal static Material Mat(string name, string shader)
        {
            string path = GEN + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError("[ASTHI] shader missing " + shader); sh = Shader.Find("Hidden/InternalErrorShader"); }
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            m.enableInstancing = true;
            return m;
        }

        internal static Texture2D T(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        internal static Mesh SaveMesh(Mesh m, string name)
        {
            string path = GEN + "/" + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        internal static Mesh Quad(string name)
        {
            string path = GEN + "/" + name + ".asset";
            var q = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (q != null) return q;
            q = new Mesh { name = name };
            q.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0) };
            q.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            q.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            q.RecalculateBounds();
            AssetDatabase.CreateAsset(q, path);
            return q;
        }

        internal static GameObject Obj(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        internal static MeshRenderer Renderer(GameObject go, Mesh mesh, Material mat)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        /// A quad facing the origin at (az, el, dist) with the given angular height; width follows the texture aspect.
        internal static MeshRenderer Facing(string name, Transform parent, Material mat, float az, float el, float dist, float angH, float aspect, Quaternion? frame = null)
        {
            var go = Obj(name, parent);
            var rot = frame ?? Quaternion.identity;
            var dir = rot * Sph.Dir(az, el);
            go.transform.localPosition = dir * dist;
            go.transform.localRotation = Quaternion.LookRotation(dir, rot * Vector3.up);
            float h = 2f * dist * Mathf.Tan(angH * 0.5f * Mathf.Deg2Rad);
            go.transform.localScale = new Vector3(h * aspect, h, 1f);
            return Renderer(go, Quad("Quad"), mat);
        }

        internal static Material TextMat(string tex, Color top, Color bottom, Color glow)
        {
            var m = Mat("M_" + tex, "ASTHI/Text");
            m.SetTexture("_MainTex", T(ART + "/Text/" + tex + ".png"));
            m.SetColor("_ColorTop", top); m.SetColor("_ColorBottom", bottom); m.SetColor("_GlowColor", glow);
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static float Aspect(string tex) => textSize.TryGetValue(tex, out var s) ? s.x / (float)s.y : 4f;

        internal static TextFx Text(string name, Transform parent, string tex, Color top, Color bottom, Color glow, float az, float el, float dist, float angH, Quaternion? frame = null)
        {
            var r = Facing(name, parent, TextMat(tex, top, bottom, glow), az, el, dist, angH, Aspect(tex), frame);
            r.enabled = false;
            return new TextFx { r = r };
        }

        internal static Material HaloMat(string name, Color c, float falloff, float core = 0f)
        {
            var m = Mat("M_halo_" + name, "ASTHI/Halo");
            m.SetColor("_Color", c); m.SetFloat("_Falloff", falloff); m.SetFloat("_Core", core);
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static HaloFx Halo(string name, Transform parent, Material m, float az, float el, float dist, float angSize, Quaternion? frame = null)
        {
            var r = Facing(name, parent, m, az, el, dist, angSize, 1f, frame);
            r.enabled = false;
            return new HaloFx { r = r };
        }

        internal static readonly Color Gold = new Color(1.0f, 0.83f, 0.55f), Bronze = new Color(0.66f, 0.40f, 0.18f), Ember = new Color(1.0f, 0.42f, 0.12f);
        internal static readonly Color Bone = new Color(0.94f, 0.90f, 0.82f), BoneDim = new Color(0.70f, 0.64f, 0.56f), Crimson = new Color(0.86f, 0.08f, 0.06f);

        internal static ParticleSystem Particles(string name, Transform parent, Material mat, int max, Vector2 life, Vector2 size, Vector2 speed,
                                        Color c0, Color c1, float gravity, float noise, ParticleSystemShapeType shape, Vector3 shapeScale, float rate)
        {
            var go = Obj(name, parent);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = shape; sh.scale = shapeScale;
            if (shape == ParticleSystemShapeType.Cone) { sh.angle = 35f; sh.radius = 0.05f; }
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            if (noise > 0f) { var n = ps.noise; n.enabled = true; n.strength = noise; n.frequency = 0.35f; n.scrollSpeed = 0.2f; n.quality = ParticleSystemNoiseQuality.Medium; }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = 0.035f;
            return ps;
        }

        internal static Material ParticleMat(string name, Color c, float intensity)
        {
            var m = HaloMat("p_" + name, c, 1.6f, 0.6f); m.SetFloat("_Intensity", intensity); return m;
        }

        // ------------------------------------------------------------------ rig
        internal static Camera Rig(Scene scene, out AsthiRig rig)
        {
            var origin = new GameObject("XR Origin");
            SceneManager.MoveGameObjectToScene(origin, scene);
            var offset = Obj("Camera Offset", origin.transform);
            var camGo = Obj("Main Camera", offset.transform);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.03f; cam.farClipPlane = 300f;
            cam.allowHDR = false; cam.allowMSAA = true;
            cam.fieldOfView = 90f;
            camGo.AddComponent<AudioListener>();
            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("HeadPos", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("HeadRot", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            rig = origin.AddComponent<AsthiRig>();
            rig.head = cam;
            var emberMat = HaloMat("hand", new Color(1f, 0.5f, 0.18f), 2.0f, 1.2f);
            emberMat.SetFloat("_Intensity", 0.9f);
            foreach (var side in new[] { "Left", "Right" })
            {
                var hand = Obj(side + " Hand", offset.transform);
                var htpd = hand.AddComponent<TrackedPoseDriver>();
                htpd.positionInput = new InputActionProperty(new InputAction(side + "Pos", InputActionType.Value, "<XRController>{" + side + "Hand}/devicePosition", expectedControlType: "Vector3"));
                htpd.rotationInput = new InputActionProperty(new InputAction(side + "Rot", InputActionType.Value, "<XRController>{" + side + "Hand}/deviceRotation", expectedControlType: "Quaternion"));
                hand.transform.localPosition = new Vector3(side == "Left" ? -0.2f : 0.2f, -0.45f, 0.3f);
                var glow = Obj("Ember", hand.transform);
                glow.transform.localScale = Vector3.one * 0.07f;
                Renderer(glow, Quad("Quad"), emberMat);
                glow.AddComponent<AsthiBillboard>();
                if (side == "Left") rig.leftHand = hand.transform; else rig.rightHand = hand.transform;
            }
            return cam;
        }

        internal static Scene NewScene(string name)
        {
            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            s.name = name;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            return s;
        }

        internal static void Director(Transform root, out AsthiAudioDirector audio, out AsthiHaptics haptics, out GameObject go)
        {
            go = new GameObject("Director");
            audio = go.AddComponent<AsthiAudioDirector>();
            audio.sceneRoot = root;
            haptics = go.AddComponent<AsthiHaptics>();
        }

        // ------------------------------------------------------------------ TITLE
        const float T_AZ = 150f, T_ELTOP = 52f, T_ELSPAN = 84f;
        internal static Vector2 TitleDir(float u, float v) => new Vector2((u - 0.5f) * T_AZ, T_ELTOP - v * T_ELSPAN);
        internal static float DepthToDist(float dn) => 1f / (1f / 30f + dn * (1f / 4.5f - 1f / 30f));

        internal static Mesh DioramaMesh()
        {
            var bytes = Resources.Load<TextAsset>("Data/title_depth").bytes;
            int w = System.BitConverter.ToInt32(bytes, 0), h = System.BitConverter.ToInt32(bytes, 4);
            float D(float u, float v)
            {
                float x = Mathf.Clamp(u * (w - 1), 0, w - 1), y = Mathf.Clamp(v * (h - 1), 0, h - 1);
                int x0 = (int)x, y0 = (int)y, x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
                float fx = x - x0, fy = y - y0;
                float S(int xx, int yy) => System.BitConverter.ToSingle(bytes, 8 + (yy * w + xx) * 4);
                return Mathf.Lerp(Mathf.Lerp(S(x0, y0), S(x1, y0), fx), Mathf.Lerp(S(x0, y1), S(x1, y1), fx), fy);
            }
            int NU = 220, NV = 124;
            var verts = new Vector3[NU * NV]; var uvs = new Vector2[NU * NV]; var tris = new List<int>();
            for (int j = 0; j < NV; j++)
                for (int i = 0; i < NU; i++)
                {
                    float u = i / (float)(NU - 1), v = j / (float)(NV - 1);
                    var d = TitleDir(u, v);
                    verts[j * NU + i] = Sph.Pos(d.x, d.y, DepthToDist(D(u, v)));
                    uvs[j * NU + i] = new Vector2(u, 1f - v);
                }
            for (int j = 0; j < NV - 1; j++)
                for (int i = 0; i < NU - 1; i++)
                {
                    int a = j * NU + i, b = a + 1, c = a + NU, e = c + 1;
                    tris.AddRange(new[] { a, b, c, b, e, c });
                }
            var m = new Mesh { name = "TitleDiorama", indexFormat = IndexFormat.UInt32 };
            m.vertices = verts; m.uv = uvs; m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return SaveMesh(m, "TitleDiorama");
        }

        internal static void BuildTitle()
        {
            var scene = NewScene("Title");
            var cam = Rig(scene, out var rig);
            var root = new GameObject("SceneRoot").transform;
            Director(root, out var audio, out var hap, out var dirGo);

            var dm = Mat("M_TitleDiorama", "ASTHI/TitleDiorama");
            dm.SetTexture("_MainTex", T(ART + "/Title/title_albedo.png"));
            dm.SetTexture("_Masks", T(ART + "/Title/title_masks.png"));
            dm.SetTexture("_RevealTex", T(ART + "/Title/title_reveal.png"));
            dm.SetFloat("_RevealT", 20f);
            dm.SetVector("_Eclipse", new Vector4(0.501f, 0.158f, 0, 0));
            EditorUtility.SetDirty(dm);
            var dio = Obj("Diorama", root);
            var dioR = Renderer(dio, DioramaMesh(), dm);

            var seq = dirGo.AddComponent<TitleSequence>();
            seq.sceneRoot = root; seq.audioDirector = audio; seq.haptics = hap; seq.diorama = dioR;

            var meta = JsonUtility.FromJson<TitleMetaJson>(File.ReadAllText(ART + "/Title/title_meta.json"));
            var halos = Obj("Glows", root).transform;
            var moonMat = HaloMat("moon", new Color(1f, 0.78f, 0.48f), 2.4f, 0.5f);
            seq.moons = new HaloFx[5];
            for (int i = 0; i < 5; i++)
            {
                var d = TitleDir(meta.moons[i * 2], meta.moons[i * 2 + 1]);
                seq.moons[i] = Halo("Moon" + i, halos, moonMat, d.x, d.y, 21f, 7.5f);
            }
            var ec = TitleDir(0.501f, 0.15f);
            seq.eclipse = Halo("Eclipse", halos, HaloMat("eclipse", new Color(1f, 0.55f, 0.2f), 2.0f, 0.4f), ec.x, ec.y, 21f, 16f);
            var sd = TitleDir(0.5f, 0.66f);
            seq.sun = Halo("Sun", halos, HaloMat("sun", new Color(0.85f, 0.16f, 0.05f), 1.6f), sd.x, sd.y, 10.5f, 34f);
            var vd = TitleDir(meta.vajra[0], meta.vajra[1]);
            seq.vajra = Halo("Vajra", halos, HaloMat("vajra", new Color(1f, 0.75f, 0.45f), 3.0f, 2.0f), vd.x, vd.y, 9.5f, 3.2f);

            // title group: floats ~1.2 m in front of the painted rock it used to be painted on
            var text = Obj("Title", root).transform;
            float TD = 4.5f;
            seq.lotus = Text("Lotus", text, "txt_lotus", Gold, Bronze, Ember, 0f, -12.4f, TD, 2.5f);
            seq.ornTop = Text("OrnamentTop", text, "txt_orn_top", Gold, Bronze, Ember, 0f, -15.9f, TD, 1.25f);
            seq.asthi = Text("ASTHI", text, "txt_asthi", Gold, Bronze, Ember, 0f, -20.2f, TD, 5.6f);
            seq.ornBottom = Text("OrnamentBottom", text, "txt_orn_bottom", Gold, Bronze, Ember, 0f, -25.5f, TD, 0.95f);
            seq.deva = Text("Devanagari", text, "txt_deva", Gold, Bronze, Ember, 0f, -25.3f, TD, 3.1f);
            seq.subtitle = Text("Subtitle", text, "txt_subtitle", Gold, Bronze, Ember, 0f, -30.0f, TD, 1.45f);
            seq.prompt = Text("Prompt", text, "txt_prompt", Bone, BoneDim, Ember, 0f, -34.0f, TD, 1.7f);

            var fx = Obj("Particles", root).transform;
            seq.embers = Particles("Embers", fx, ParticleMat("ember", new Color(1f, 0.45f, 0.15f), 2.2f), 500,
                new Vector2(6f, 11f), new Vector2(0.025f, 0.07f), new Vector2(0.15f, 0.45f),
                new Color(1f, 0.55f, 0.2f, 0.9f), new Color(1f, 0.25f, 0.08f, 0.6f), -0.03f, 0.35f, ParticleSystemShapeType.Box, new Vector3(18f, 1f, 8f), 0f);
            seq.embers.transform.localPosition = new Vector3(0f, -3.2f, 9f);
            seq.embers.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            seq.dust = Particles("Dust", fx, ParticleMat("dust", new Color(1f, 0.8f, 0.6f), 0.5f), 300,
                new Vector2(8f, 14f), new Vector2(0.008f, 0.018f), new Vector2(0.01f, 0.05f),
                new Color(1f, 0.85f, 0.7f, 0.5f), new Color(1f, 0.6f, 0.4f, 0.3f), 0f, 0.15f, ParticleSystemShapeType.Sphere, new Vector3(5f, 5f, 5f), 2f);

            EditorSceneManager.SaveScene(scene, A + "/Scenes/Title.unity");
        }

        [System.Serializable] class TitleMetaJson { public float[] moons; public float[] vajra; }

        // ------------------------------------------------------------------ STORY
        internal static Mesh PanelMesh(string name, float widthDeg, float dist)
        {
            float hw = widthDeg * 0.5f, hh = hw / 1.6f;
            int NU = 56, NV = 36;
            var verts = new Vector3[NU * NV]; var uvs = new Vector2[NU * NV]; var tris = new List<int>();
            for (int j = 0; j < NV; j++)
                for (int i = 0; i < NU; i++)
                {
                    float u = i / (float)(NU - 1), v = j / (float)(NV - 1);
                    verts[j * NU + i] = Sph.Pos(Mathf.Lerp(-hw, hw, u), Mathf.Lerp(-hh, hh, v), dist);
                    uvs[j * NU + i] = new Vector2(u, v);
                }
            for (int j = 0; j < NV - 1; j++)
                for (int i = 0; i < NU - 1; i++)
                {
                    int a = j * NU + i, b = a + 1, c = a + NU, e = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, e });
                }
            var m = new Mesh { name = name };
            m.vertices = verts; m.uv = uvs; m.SetTriangles(tris, 0); m.RecalculateBounds();
            return SaveMesh(m, name);
        }

        [System.Serializable] class PanelJson { public string name; public float az, el, dist, width, start, end; }
        [System.Serializable] class StoryJson { public PanelJson[] panels; }

        internal static void BuildStory()
        {
            var scene = NewScene("Story");
            Rig(scene, out var rig);
            var root = new GameObject("SceneRoot").transform;
            Director(root, out var audio, out var hap, out var dirGo);
            var seq = dirGo.AddComponent<StorySequence>();
            seq.sceneRoot = root; seq.audioDirector = audio; seq.haptics = hap;

            var tl = JsonUtility.FromJson<StoryJson>(Resources.Load<TextAsset>("Data/story_timeline").text);
            var list = new List<StoryPanel>();
            var fx = Obj("Particles", root).transform;
            foreach (var p in tl.panels)
            {
                var frame = Quaternion.Euler(-p.el, p.az, 0f);
                var go = Obj("Panel_" + p.name, root);
                go.transform.localRotation = frame;
                var mat = Mat("M_story_" + p.name, "ASTHI/RevealPanel");
                mat.SetTexture("_MainTex", T(ART + "/Story/story_" + p.name + ".png"));
                mat.SetTexture("_RevealTex", T(ART + "/Story/story_" + p.name + "_reveal.png"));
                mat.SetFloat("_RevealT", 16f);
                if (p.name == "giving") mat.SetColor("_SpotColor1", new Color(0.75f, 0.85f, 1f));
                if (p.name == "river") mat.SetColor("_SpotColor0", new Color(0.85f, 0.92f, 1f));
                if (p.name == "vritra") mat.SetColor("_SpotColor0", new Color(1f, 0.35f, 0.25f));
                if (p.name == "forge") mat.SetColor("_SpotColor0", new Color(1f, 0.55f, 0.25f));
                mat.SetColor("_FrontColor", new Color(1f, 0.80f, 0.62f));
                mat.SetFloat("_FrontIntensity", 0.55f);
                EditorUtility.SetDirty(mat);
                var r = Renderer(go, PanelMesh("Panel_" + p.name, p.width, p.dist), mat);
                r.enabled = false;

                float hw = p.width * 0.5f, hh = hw / 1.6f;
                bool above = p.name == "river";
                float td = p.dist * 0.96f;
                float scale = Mathf.Clamp(5.5f / p.dist, 0.75f, 1.2f);
                float labelH = 2.4f * scale, ulH = 1.0f * scale, loreH = 4.0f * scale;
                float labelEl, ulEl, loreEl;
                if (above) { loreEl = hh + 1.2f + loreH * 0.5f; ulEl = loreEl + loreH * 0.5f + 0.9f * scale; labelEl = ulEl + 2.4f * scale; }
                else { labelEl = -hh - 1.0f - labelH * 0.5f; ulEl = labelEl - 2.4f * scale; loreEl = ulEl - 0.6f * scale - loreH * 0.5f; }
                var sp = new StoryPanel { name = p.name, r = r };
                sp.label = Text("Label_" + p.name, root, "txt_label_" + p.name, Bone, BoneDim, Crimson, 0f, labelEl, td, labelH, frame);
                sp.underline = Text("Underline_" + p.name, root, "txt_underline", Crimson, new Color(0.6f, 0.03f, 0.02f), Crimson, 0f, ulEl, td, ulH, frame);
                sp.lore = Text("Lore_" + p.name, root, "txt_line_" + p.name, Bone, BoneDim, Ember, 0f, loreEl, td, loreH, frame);

                Vector3 At(float u, float v, float dd) => frame * Sph.Pos((u - 0.5f) * 2f * hw, (0.5f - v) * 2f * hh, dd);
                switch (p.name)
                {
                    case "drought":
                        sp.particles = Particles("Dust_drought", fx, ParticleMat("drought", new Color(1f, 0.7f, 0.5f), 0.9f), 300,
                            new Vector2(5f, 8f), new Vector2(0.02f, 0.05f), new Vector2(0.05f, 0.25f), new Color(1f, 0.75f, 0.6f, 0.7f), new Color(0.9f, 0.4f, 0.3f, 0.5f),
                            0f, 0.4f, ParticleSystemShapeType.Box, new Vector3(5f, 2.5f, 2f), 0f);
                        sp.particles.transform.localPosition = At(0.5f, 0.55f, p.dist * 0.75f);
                        break;
                    case "dadhichi":
                        sp.particles = Particles("Ash_dadhichi", fx, ParticleMat("ash", new Color(1f, 0.85f, 0.75f), 0.6f), 200,
                            new Vector2(6f, 9f), new Vector2(0.01f, 0.03f), new Vector2(0.03f, 0.12f), new Color(1f, 0.9f, 0.8f, 0.6f), new Color(1f, 0.4f, 0.3f, 0.5f),
                            -0.01f, 0.25f, ParticleSystemShapeType.Box, new Vector3(2.5f, 1.6f, 1.2f), 0f);
                        sp.particles.transform.localPosition = At(0.5f, 0.6f, p.dist * 0.8f);
                        break;
                    case "giving":
                        sp.particles = Particles("Motes_giving", fx, ParticleMat("motes", new Color(1f, 0.95f, 0.88f), 0.8f), 200,
                            new Vector2(4f, 7f), new Vector2(0.008f, 0.025f), new Vector2(0.05f, 0.18f), new Color(1f, 0.95f, 0.9f, 0.8f), new Color(0.8f, 0.85f, 1f, 0.6f),
                            -0.02f, 0.2f, ParticleSystemShapeType.Box, new Vector3(1.8f, 0.4f, 0.6f), 0f);
                        sp.particles.transform.localPosition = At(0.5f, 0.7f, p.dist * 0.85f);
                        sp.particles.transform.localRotation = frame * Quaternion.Euler(-90f, 0f, 0f);
                        break;
                    case "forge":
                        sp.particles = Particles("Sparks_forge", fx, ParticleMat("sparks", new Color(1f, 0.6f, 0.25f), 3.0f), 600,
                            new Vector2(0.5f, 1.4f), new Vector2(0.012f, 0.035f), new Vector2(1.5f, 4.0f), new Color(1f, 0.85f, 0.5f, 1f), new Color(1f, 0.3f, 0.08f, 1f),
                            0.35f, 0.15f, ParticleSystemShapeType.Cone, Vector3.one, 0f);
                        sp.particles.transform.localPosition = At(0.62f, 0.80f, p.dist - 0.15f);
                        sp.particles.transform.localRotation = Quaternion.LookRotation(-(frame * Sph.Dir(0, 0)) + Vector3.up * 0.7f);
                        break;
                    case "vritra":
                        sp.particles = Particles("Embers_vritra", fx, ParticleMat("vritra", new Color(1f, 0.45f, 0.18f), 3.0f), 400,
                            new Vector2(0.8f, 2.2f), new Vector2(0.008f, 0.022f), new Vector2(2.5f, 6.5f), new Color(1f, 0.85f, 0.6f, 1f), new Color(1f, 0.25f, 0.08f, 1f),
                            0.25f, 0.3f, ParticleSystemShapeType.Sphere, new Vector3(0.3f, 0.3f, 0.3f), 0f);
                        sp.particles.transform.localPosition = At(0.405f, 0.48f, p.dist * 0.9f);
                        break;
                    case "river":
                        sp.particles = Particles("Mist_river", fx, ParticleMat("mist", new Color(0.85f, 0.9f, 1f), 0.5f), 250,
                            new Vector2(5f, 9f), new Vector2(0.02f, 0.05f), new Vector2(0.03f, 0.12f), new Color(0.9f, 0.95f, 1f, 0.6f), new Color(0.7f, 0.8f, 1f, 0.4f),
                            -0.01f, 0.3f, ParticleSystemShapeType.Box, new Vector3(3f, 0.5f, 2f), 0f);
                        sp.particles.transform.localPosition = At(0.5f, 0.6f, p.dist * 0.85f);
                        break;
                }
                list.Add(sp);
            }
            seq.panels = list.ToArray();

            var text = Obj("Text", root).transform;
            seq.epigraph = Text("Epigraph", text, "txt_line_epigraph", Bone, BoneDim, Ember, 0f, 0f, 3.6f, 3.6f);
            seq.title = Text("FinaleTitle", text, "txt_asthi", Gold, Bronze, Ember, 0f, 6.5f, 3.0f, 5.6f);
            seq.subtitle = Text("FinaleSubtitle", text, "txt_subtitle", Gold, Bronze, Ember, 0f, 1.6f, 3.0f, 1.5f);
            seq.tagline = Text("Tagline", text, "txt_line_tagline", Bone, BoneDim, Ember, 0f, 1.0f, 3.0f, 2.3f);
            seq.prompt = Text("Prompt", text, "txt_prompt", Bone, BoneDim, Ember, 0f, -6f, 3.0f, 1.8f);
            var guideMat = HaloMat("guide", new Color(1f, 0.62f, 0.28f), 2.2f, 1.5f);
            var guide = Obj("GuideEmber", root);
            guide.transform.localScale = Vector3.one * 0.14f;
            seq.guide = Renderer(guide, Quad("Quad"), guideMat);
            guide.AddComponent<AsthiBillboard>();
            var gs = guide.AddComponent<AudioSource>();
            gs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(A + "/Resources/Audio/shimmer_gold.wav");
            gs.loop = true; gs.playOnAwake = false; gs.spatialize = true; gs.spatialBlend = 1f; gs.volume = 0f;
            gs.minDistance = 2.5f; gs.maxDistance = 50f; gs.dopplerLevel = 0f;
            seq.guideAudio = gs;
            seq.titleEmbers = Particles("TitleEmbers", fx, ParticleMat("title", new Color(1f, 0.7f, 0.3f), 2.4f), 400,
                new Vector2(2.5f, 5f), new Vector2(0.01f, 0.03f), new Vector2(0.05f, 0.35f), new Color(1f, 0.85f, 0.5f, 1f), new Color(1f, 0.35f, 0.1f, 0.8f),
                -0.05f, 0.4f, ParticleSystemShapeType.Box, new Vector3(1.3f, 0.25f, 0.1f), 0f);
            seq.titleEmbers.transform.localPosition = Sph.Pos(0f, 6.5f, 2.95f);

            EditorSceneManager.SaveScene(scene, A + "/Scenes/Story.unity");
        }
    }
}
