using UnityEngine;

namespace Asthi
{
    /// Pushes the night-world lighting globals (lantern, secondary light, beam, fog, wind) consumed by every ASTHI world shader.
    [ExecuteAlways]
    public class AsthiWorldLighting : MonoBehaviour
    {
        public static AsthiWorldLighting Instance { get; private set; }

        [Header("Lantern")]
        public Transform lantern;
        public float lanternIntensity;
        public Color lanternColor = new Color(1f, 0.30f, 0.09f);
        public float lanternRadius = 6f;
        [Header("Secondary light (bees / checkpoint / door)")]
        public Vector3 light2Pos;
        public float light2Intensity;
        public Color light2Color = new Color(1f, 0.75f, 0.3f);
        public float light2Radius = 4f;
        [Header("Beam")]
        public Vector3 beamPos = new Vector3(0, -999, 0);
        public float beamIntensity;
        public Color beamColor = new Color(1f, 0.08f, 0.03f);
        public float beamRadius = 10f;
        [Header("Atmosphere")]
        public Color ambient = new Color(0.030f, 0.033f, 0.036f);
        public Color fogColor = new Color(0.115f, 0.12f, 0.125f);
        [Range(0, 1)] public float fogMax = 0.97f;
        public float fogDensity = 0.07f;
        public float fogHeightFalloff = 0.18f;
        public float fogBase = 0f;
        public float fogNearClear = 2.0f;
        [Header("Wind / player")]
        public Transform player;
        public float trampleRadius = 0.8f;
        public Vector2 windDir = new Vector2(1f, 0.35f);
        public float windStrength = 1f;
        [Tooltip("Preview rendering drives time explicitly; <0 = use Time.time.")]
        public float timeOverride = -1f;

        void OnEnable() { Instance = this; Push(); }
        void Update() { Push(); }

        public void Push()
        {
            float t = timeOverride >= 0f ? timeOverride : Time.time;
            Vector3 lp = lantern ? lantern.position : Vector3.zero;
            Shader.SetGlobalVector("_AsthiLantern", new Vector4(lp.x, lp.y, lp.z, lanternIntensity));
            Shader.SetGlobalVector("_AsthiLanternColor", new Vector4(lanternColor.r, lanternColor.g, lanternColor.b, Mathf.Max(0.1f, lanternRadius)));
            Shader.SetGlobalVector("_AsthiLight2", new Vector4(light2Pos.x, light2Pos.y, light2Pos.z, light2Intensity));
            Shader.SetGlobalVector("_AsthiLight2Color", new Vector4(light2Color.r, light2Color.g, light2Color.b, Mathf.Max(0.1f, light2Radius)));
            Shader.SetGlobalVector("_AsthiBeam", new Vector4(beamPos.x, beamPos.y, beamPos.z, beamIntensity));
            Shader.SetGlobalVector("_AsthiBeamColor", new Vector4(beamColor.r, beamColor.g, beamColor.b, Mathf.Max(0.1f, beamRadius)));
            Shader.SetGlobalVector("_AsthiAmbient", new Vector4(ambient.r, ambient.g, ambient.b, 1f));
            Shader.SetGlobalVector("_AsthiFogColor", new Vector4(fogColor.r, fogColor.g, fogColor.b, fogMax));
            Shader.SetGlobalVector("_AsthiFogParams", new Vector4(fogDensity, fogHeightFalloff, fogBase, fogNearClear));
            Vector3 pp = player ? player.position : new Vector3(0, -999, 0);
            Shader.SetGlobalVector("_AsthiPlayerPos", new Vector4(pp.x, pp.y, pp.z, trampleRadius));
            Shader.SetGlobalVector("_AsthiWind", new Vector4(windDir.x, windDir.y, windStrength, t));
        }
    }
}
