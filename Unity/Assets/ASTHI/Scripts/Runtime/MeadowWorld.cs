using UnityEngine;

namespace Asthi
{
    /// The walkable meadow's shared world state, pushed to every meadow shader as globals each frame:
    /// fog, night ambient, the lantern (the only light), one wind with travelling gust fronts, the pilgrim's trail,
    /// and the photo plate (projected from its eye, fading out as the viewer walks away from where the photo was taken).
    [ExecuteAlways]
    public class MeadowWorld : MonoBehaviour
    {
        [Header("Fog & ambient (matched to image 18)")]
        public Color fogColor = new Color(0.100f, 0.100f, 0.103f);      // linear (~sRGB 0.35 neutral grey, the photo's mist)
        public float fogDensity = 0.030f, fogHeightFalloff = 0.06f, fogBase = 0f, fogMax = 0.93f, fogStart = 6f;
        public Color ambient = new Color(0.155f, 0.16f, 0.17f);
        [Range(0, 1)] public float bounce = 0.35f;

        [Header("Lantern (the only light)")]
        public Transform lantern;
        public Color lanternColor = new Color(1f, 0.062f, 0.013f);     // linear: the photo's glow is sRGB ~(255, 70, 30)
        public float lanternIntensity = 17f, lanternRadius = 5f;
        [Range(0, 1.5f)] public float lanternLevel = 1f;   // 0 = dark, 1 = lit, >1 raised

        [Header("Second light (shrine staff / red pillar / door)")]
        public Transform light2;
        public Color light2Color = new Color(1f, 0.45f, 0.12f);
        public float light2Intensity = 0f, light2Radius = 14f;
        [Header("Red sky")]
        public Color redSky = new Color(0.22f, 0.006f, 0.004f);
        [Range(0, 1)] public float redSkyLevel = 0f;
        public Vector3 redSkyDir = new Vector3(0.35f, 0.25f, 1f);

        [Header("The moon (the only clock)")]
        public Vector3 moonDir = new Vector3(-0.29f, 0.55f, 0.78f);
        [Range(0, 1)] public float moonDread = 0f;
        public float moonRadiusDeg = 2.6f, moonBrightness = 0.55f, moonVeil = 0.6f;
        [Range(0, 1)] public float moonVisible = 1f;
        public float moonLight = 0.55f;                 // key light from the moon, relative to the ambient
        [Range(0, 1)] public float moonLightRedCap = 1f;  // the frost stays silver under the blood ring

        [Header("Wind")]
        public Vector2 windDir = new Vector2(0.82f, 0.57f);
        public float windStrength = 0.55f;
        public float gustEveryMin = 9f, gustEveryMax = 16f, gustSpeed = 7f, gustWidth = 9f;

        [Header("Pilgrim trail")]
        public Transform pilgrim;
        public float trailRadius = 0.85f;

        [Header("Photo plate")]
        public Texture plate;
        public Vector3 eye = new Vector3(0f, 1.6f, 0f);
        public float plateFadeNear = 0.6f, plateFadeFar = 6f;     // the photo only holds at its own eye (the opening)
        [Range(0, 1)] public float plateOverride = -1f;

        [Header("Grade")]
        public Vector4 grade = new Vector4(0.10f, 1.0f, 0.3f, 1.6f);

        public bool externalClock;
        public float Time { get; private set; }
        public float Gust { get; private set; }          // 0..1 current gust strength (audio follows it)
        public float GustFront { get; private set; }     // position of the gust front along the wind
        public float PlateFade { get; private set; } = 1f;
        public event System.Action<float> OnGust;         // fired when a new gust starts (strength)

        float nextGust = 6f, gustT = -1f, gustPeak;
        public static MeadowWorld Instance { get; private set; }

        void OnEnable() { Instance = this; Push(); }
        void Update() { if (!externalClock) Tick(Application.isPlaying ? UnityEngine.Time.deltaTime : 0f); }

        public void Tick(float dt)
        {
            Time += dt;
            // gust fronts roll across the meadow along the wind
            nextGust -= dt;
            if (nextGust <= 0f)
            {
                gustT = 0f; gustPeak = Random.Range(0.55f, 1f);
                nextGust = Random.Range(gustEveryMin, gustEveryMax);
                Vector3 c = Camera.main ? Camera.main.transform.position : Vector3.zero;
                GustFront = Vector2.Dot(new Vector2(c.x, c.z), windDir.normalized) - 40f;
                OnGust?.Invoke(gustPeak);
            }
            if (gustT >= 0f)
            {
                gustT += dt;
                GustFront += gustSpeed * dt;
                float env = Mathf.Clamp01(gustT / 1.5f) * Mathf.Clamp01((8f - gustT) / 3f);
                Gust = env * gustPeak;
                if (gustT > 8f) { gustT = -1f; Gust = 0f; }
            }
            Push();
        }

        public void Push()
        {
            Vector3 cam = Camera.main ? Camera.main.transform.position : eye;
            float d = Vector3.Distance(new Vector3(cam.x, 0, cam.z), new Vector3(eye.x, 0, eye.z));
            PlateFade = plateOverride >= 0f ? plateOverride : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(plateFadeNear, plateFadeFar, d));
            Shader.SetGlobalVector("_MW_FogColor", new Vector4(fogColor.r, fogColor.g, fogColor.b, fogDensity));
            Shader.SetGlobalVector("_MW_FogParams", new Vector4(fogHeightFalloff, fogBase, fogMax, fogStart));
            Shader.SetGlobalVector("_MW_Ambient", new Vector4(ambient.r, ambient.g, ambient.b, bounce));
            Vector3 lp = lantern ? lantern.position : new Vector3(0, -100, 0);
            Shader.SetGlobalVector("_MW_LanternPos", new Vector4(lp.x, lp.y, lp.z, lanternRadius * Mathf.Lerp(0.6f, 1.15f, Mathf.Clamp01(lanternLevel))));
            float flick = 1f + 0.05f * Mathf.Sin(Time * 13.1f) + 0.035f * Mathf.Sin(Time * 7.3f + 1.7f);
            Shader.SetGlobalVector("_MW_LanternColor", new Vector4(lanternColor.r, lanternColor.g, lanternColor.b, lanternIntensity * lanternLevel * flick));
            Shader.SetGlobalVector("_MW_Wind", new Vector4(windDir.x, windDir.y, windStrength, Time));
            Shader.SetGlobalVector("_MW_Gust", new Vector4(Gust, GustFront, gustWidth, 0));
            Vector3 pp = pilgrim ? pilgrim.position : new Vector3(0, -100, 0);
            Shader.SetGlobalVector("_MW_Pilgrim", new Vector4(pp.x, pp.y, pp.z, trailRadius));
            Shader.SetGlobalVector("_MW_Eye", new Vector4(eye.x, eye.y, eye.z, PlateFade));
            Shader.SetGlobalVector("_MW_Grade", grade);
            Vector3 l2 = light2 ? light2.position : new Vector3(0, -100, 0);
            Shader.SetGlobalVector("_MW_Light2Pos", new Vector4(l2.x, l2.y, l2.z, light2Radius));
            Shader.SetGlobalVector("_MW_Light2Color", new Vector4(light2Color.r, light2Color.g, light2Color.b, light2Intensity));
            Shader.SetGlobalVector("_MW_RedSky", new Vector4(redSky.r * redSkyLevel, redSky.g * redSkyLevel, redSky.b * redSkyLevel, 0));
            Shader.SetGlobalVector("_MW_RedSkyDir", redSkyDir);
            Vector3 md = moonDir.normalized;
            Shader.SetGlobalVector("_MW_Moon", new Vector4(md.x, md.y, md.z, moonDread));
            Shader.SetGlobalVector("_MW_MoonParams", new Vector4(moonRadiusDeg * Mathf.Deg2Rad, moonBrightness, moonVeil, moonVisible));
            Shader.SetGlobalVector("_MW_MoonDir", new Vector4(md.x, Mathf.Max(md.y, 0.15f), md.z, 0));
            float aL = ambient.r * 0.3f + ambient.g * 0.59f + ambient.b * 0.11f;
            Color mc = Color.Lerp(new Color(0.78f, 0.82f, 0.92f), new Color(1f, 0.22f, 0.1f), Mathf.Min(moonDread, moonLightRedCap));
            Shader.SetGlobalVector("_MW_MoonColor", new Vector4(mc.r, mc.g, mc.b, aL * moonLight * moonVisible * Mathf.Clamp01(md.y * 6f + 0.3f)));
            if (plate) Shader.SetGlobalTexture("_MW_Plate", plate);
        }

        // ---------------------------------------------------------------- ground height (Resources/Data/meadow_height.bytes)
        static float[] heights; static int hn; static float hcell, hx0, hz0;
        static void LoadHeights()
        {
            if (heights != null) return;
            var ta = Resources.Load<TextAsset>("Data/meadow_height");
            if (ta == null) { heights = new float[1]; hn = 1; hcell = 1; return; }
            var b = ta.bytes;
            hn = System.BitConverter.ToInt32(b, 0); hcell = System.BitConverter.ToSingle(b, 4);
            hx0 = System.BitConverter.ToSingle(b, 8); hz0 = System.BitConverter.ToSingle(b, 12);
            heights = new float[hn * hn];
            System.Buffer.BlockCopy(b, 16, heights, 0, hn * hn * 4);
        }
        public static float? FlatY;                     // a flat world (the boss lake): every height query returns this
        public static float Height(float x, float z)
        {
            if (FlatY.HasValue) return FlatY.Value;
            LoadHeights();
            if (hn < 2) return 0f;
            float gx = Mathf.Clamp((x - hx0) / hcell, 0, hn - 1.001f), gz = Mathf.Clamp((z - hz0) / hcell, 0, hn - 1.001f);
            int i = (int)gx, j = (int)gz; float fx = gx - i, fz = gz - j;
            float h00 = heights[j * hn + i], h10 = heights[j * hn + i + 1], h01 = heights[(j + 1) * hn + i], h11 = heights[(j + 1) * hn + i + 1];
            return Mathf.Lerp(Mathf.Lerp(h00, h10, fx), Mathf.Lerp(h01, h11, fx), fz);
        }
        public static void ReloadHeights() { heights = null; tunnelLoaded = false; blocksLoaded = false; }

        // ---------------------------------------------------------------- walking height: the surface, except inside the tunnel under the hill
        [System.Serializable] class TunnelInfo { public float x, z0, z1, w, h, y, bend; }
        [System.Serializable] class TunnelWrap { public TunnelInfo tunnel; }
        static bool tunnelLoaded; static TunnelInfo tun;
        public static bool InTunnel(float x, float z, float margin = 0f)
        {
            if (!tunnelLoaded)
            {
                tunnelLoaded = true;
                var ta = Resources.Load<TextAsset>("Data/meadow_layout");
                if (ta != null) { var w = JsonUtility.FromJson<TunnelWrap>(ta.text); tun = w != null && w.tunnel != null && w.tunnel.w > 0 ? w.tunnel : null; }
            }
            if (tun == null) return false;
            float cx = tun.x + tun.bend * Mathf.Sin(Mathf.PI * Mathf.Clamp01((z - tun.z0) / Mathf.Max(tun.z1 - tun.z0, 0.1f)));
            return Mathf.Abs(x - cx) < tun.w * 0.5f + margin && z > tun.z0 - 0.4f - margin && z < tun.z1 + 0.4f + margin;
        }
        public static float Ground(float x, float z)
        {
            float h = Height(x, z);
            if (InTunnel(x, z)) return Mathf.Min(h, tun.y);
            return h;
        }
        public static float TunnelCeiling => tun != null ? tun.y + tun.h : 1e9f;

        // ---------------------------------------------------------------- the maze hedges are solid
        [System.Serializable] class BlockR { public float x0, z0, x1, z1; }
        [System.Serializable] class MazeB { public BlockR[] blocks; }
        [System.Serializable] class MazeWrap { public MazeB maze; }
        static BlockR[] blocks; static bool blocksLoaded;
        public static Vector3 Collide(Vector3 p, float r)
        {
            if (!blocksLoaded)
            {
                blocksLoaded = true;
                var ta = Resources.Load<TextAsset>("Data/meadow_layout");
                if (ta != null) { var w = JsonUtility.FromJson<MazeWrap>(ta.text); blocks = w != null && w.maze != null ? w.maze.blocks : null; }
            }
            if (blocks == null) return p;
            for (int it = 0; it < 2; it++)
                foreach (var b in blocks)
                {
                    if (p.x <= b.x0 - r || p.x >= b.x1 + r || p.z <= b.z0 - r || p.z >= b.z1 + r) continue;
                    float dl = p.x - (b.x0 - r), dr = (b.x1 + r) - p.x, dd = p.z - (b.z0 - r), du = (b.z1 + r) - p.z;
                    float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(dd, du));
                    if (m == dl) p.x -= dl; else if (m == dr) p.x += dr; else if (m == dd) p.z -= dd; else p.z += du;
                }
            return p;
        }
    }
}
