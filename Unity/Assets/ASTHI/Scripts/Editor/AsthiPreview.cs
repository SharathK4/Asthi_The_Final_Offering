// Offline preview: renders each scene's sequence to JPG frames with a virtual head following the natural gaze path.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Asthi;

namespace Asthi.EditorTools
{
    public static class AsthiPreview
    {
        public static string OutDir = "C:/Dev/work/preview";

        [MenuItem("ASTHI/Preview/Render Frames")]
        public static void RenderAll()
        {
            Render("Title", 40f, 24f);
            Render("Story", 63f, 24f);
        }

        public static void BuildAndRender()
        {
            AsthiSceneBuilder.BuildAll();
            RenderAll();
        }

        // ---------------------------------------------------------------- interactive chapters
        public static void BuildWorldAndRender()
        {
            AsthiWorldBuilder.BuildAll();
            RenderWorld();
        }

        [MenuItem("ASTHI/Preview/Render World Frames")]
        public static void RenderWorld()
        {
            RenderMenu(14f, 24f);
            RenderChapter("Journey", 104f, 24f, 1f, 0f);
            RenderChapter("Maze", 92f, 24f, 2.4f, 95f);
        }

        public static void BuildWorldAndRenderMaze()
        {
            AsthiWorldBuilder.BuildAll();
            RenderChapter("Maze", 92f, 24f, 2.4f, 95f);
        }

        static void Shot(Camera cam, RenderTexture rt, Texture2D tex, string path, int w, int h)
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToJPG(90));
        }

        public static void RenderChapter(string sceneName, float length, float fps, float previewSpeed, float previewDuration, int w = 1280, int h = 720)
        {
            EditorSceneManager.OpenScene($"Assets/ASTHI/Scenes/{sceneName}.unity", OpenSceneMode.Single);
            var dir = Object.FindObjectOfType<AsthiChapter>();
            dir.preview = true;
            dir.head = dir.rig.head;
            if (dir.narrator) dir.narrator.head = dir.head;
            if (dir.moon) dir.moon.head = dir.head;
            if (previewSpeed != 1f) dir.pilgrim.speed *= previewSpeed;
            if (dir is MazeDirector md && previewDuration > 0f) md.duration = previewDuration;
            Random.InitState(11);
            AsthiSfx.PreviewMode = true; AsthiSfx.ResetLog();
            AsthiHaptic.Log.Clear(); AsthiHaptic.Logging = true;
            foreach (var hnd in new[] { dir.rig.leftHand, dir.rig.rightHand }) if (hnd) hnd.gameObject.SetActive(false);
            dir.Begin();
            var cam = dir.head;
            cam.fieldOfView = 80f;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var particles = Object.FindObjectsOfType<ParticleSystem>();
            foreach (var ps in particles) ps.Simulate(0f, true, true, false);
            var boards = Object.FindObjectsOfType<AsthiBillboard>();
            var sky = Object.FindObjectsOfType<FollowCamera>();
            string outDir = $"{OutDir}/{sceneName}";
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            float dt = 1f / fps;
            int n = Mathf.CeilToInt(length * fps);
            Quaternion look = Quaternion.LookRotation(dir.PreviewLookTarget() - cam.transform.position);
            for (int i = 0; i < n; i++)
            {
                dir.Tick(dt);
                var target = Quaternion.LookRotation(dir.PreviewLookTarget() - cam.transform.position);
                look = Quaternion.Slerp(look, target, 1f - Mathf.Exp(-dt * 2.2f));
                cam.transform.rotation = look;
                foreach (var ps in particles) if (ps) ps.Simulate(dt, true, false, false);
                foreach (var b in boards) if (b) b.Face(cam.transform);
                foreach (var s in sky) if (s) s.transform.position = cam.transform.position;
                if (dir.world) dir.world.Push();
                Shot(cam, rt, tex, $"{outDir}/f_{i:D5}.jpg", w, h);
            }
            RenderTexture.active = null;
            AsthiSfx.SaveLog($"{OutDir}/{sceneName}_audio.log");
            File.WriteAllLines($"{OutDir}/{sceneName}_haptics.log", AsthiHaptic.Log);
            AsthiSfx.PreviewMode = false; AsthiInput.PreviewOverride = false; AsthiHaptic.Logging = false;
            Debug.Log($"[ASTHI] preview {sceneName}: {n} frames, {AsthiSfx.Log.Count} audio events, final state {(dir is JourneyDirector j ? j.state : (dir as MazeDirector).state)}");
        }

        public static void RenderMenu(float length, float fps, int w = 1280, int h = 720)
        {
            EditorSceneManager.OpenScene("Assets/ASTHI/Scenes/StartMenu.unity", OpenSceneMode.Single);
            var md = Object.FindObjectOfType<MenuDirector>();
            md.preview = true;
            md.head = md.rig.head;
            AsthiSfx.PreviewMode = true; AsthiSfx.ResetLog();
            PlayerPrefs.SetInt("asthi_best_maze", 63);
            var cam = md.head; cam.fieldOfView = 80f;
            cam.transform.rotation = Quaternion.LookRotation(Sph.Dir(-1f, 1f));
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var particles = Object.FindObjectsOfType<ParticleSystem>();
            foreach (var ps in particles) ps.Simulate(0f, true, true, false);
            string outDir = $"{OutDir}/StartMenu";
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            float dt = 1f / fps; int n = Mathf.CeilToInt(length * fps);
            for (int i = 0; i < n; i++)
            {
                float t = i * dt;
                md.previewHover = t < 4.2f ? -1 : t < 5.6f ? 0 : t < 7.0f ? 1 : t < 10.5f ? 2 : t < 12f ? 3 : 0;
                md.PreviewShowBest(t > 8.0f && t < 10.5f);
                md.Tick(dt);
                foreach (var ps in particles) if (ps) ps.Simulate(dt, true, false, false);
                Shot(cam, rt, tex, $"{outDir}/f_{i:D5}.jpg", w, h);
            }
            PlayerPrefs.DeleteKey("asthi_best_maze");
            RenderTexture.active = null;
            AsthiSfx.PreviewMode = false;
            Debug.Log($"[ASTHI] preview StartMenu: {n} frames");
        }

        public static void Render(string sceneName, float length, float fps, int w = 1280, int h = 720)
        {
            EditorSceneManager.OpenScene($"Assets/ASTHI/Scenes/{sceneName}.unity", OpenSceneMode.Single);
            var seq = Object.FindObjectOfType<AsthiSequence>();
            seq.externalClock = true;
            if (seq is TitleSequence ts) ts.Configure();
            if (seq is StorySequence ss) ss.Load();
            foreach (var b in Object.FindObjectsOfType<AsthiBillboard>()) b.gameObject.SetActive(false);

            var camGo = new GameObject("PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.fieldOfView = 68f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 300f;
            cam.allowHDR = false; cam.allowMSAA = true;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var particles = Object.FindObjectsOfType<ParticleSystem>();
            foreach (var ps in particles) ps.Simulate(0f, true, true, false);

            string dir = $"{OutDir}/{sceneName}";
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            int n = Mathf.CeilToInt(length * fps);
            float dt = 1f / fps;
            Vector2 look = seq.PreviewLook(0f);
            for (int i = 0; i < n; i++)
            {
                float t = i * dt;
                seq.Evaluate(t);
                foreach (var ps in particles) ps.Simulate(dt, true, false, false);
                var target = seq.PreviewLook(t);
                look = Vector2.Lerp(look, target, 1f - Mathf.Exp(-dt * 2.6f));
                cam.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(-look.y, look.x, 0f));
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                tex.Apply(false);
                File.WriteAllBytes($"{dir}/f_{i:D5}.jpg", tex.EncodeToJPG(90));
            }
            RenderTexture.active = null;
            Object.DestroyImmediate(camGo);
            Debug.Log($"[ASTHI] preview {sceneName}: {n} frames -> {dir}");
        }
    }

    public static class AsthiBuild
    {
        [MenuItem("ASTHI/Build/Quest APK")]
        static string[] WithMeadow(string[] sc)
        {
            var l = new System.Collections.Generic.List<string>(sc);
            const string m = "Assets/ASTHI/Scenes/Meadow.unity";
            if (!l.Contains(m) && File.Exists(m)) l.Add(m);                 // the chapter must always ship (the opening loads it)
            const string bs = "Assets/ASTHI/Scenes/Boss.unity";
            if (!l.Contains(bs) && File.Exists(bs)) l.Add(bs);              // the first gate opens onto the boss lake
            return l.ToArray();
        }

        public static void BuildQuestApk()
        {
            Directory.CreateDirectory("Builds");
            var opts = new BuildPlayerOptions
            {
                scenes = WithMeadow(System.Array.ConvertAll(System.Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path)),
                locationPathName = "Builds/ASTHI_TheLastOffering.apk",
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            Debug.Log("[ASTHI] APK scenes: " + string.Join(", ", opts.scenes));
            var report = UnityEditor.BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[ASTHI] APK build: {report.summary.result}  size {report.summary.totalSize / (1024f * 1024f):F1} MB  errors {report.summary.totalErrors}");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
