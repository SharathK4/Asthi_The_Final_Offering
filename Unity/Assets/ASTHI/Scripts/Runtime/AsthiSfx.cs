using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// Spatial one-shots, loops and music beds for the interactive chapters (HRTF via Meta XR Audio).
    /// In preview mode nothing plays; every event is logged so Tools/preview_mix.py can render a stereo mix of the run.
    public static class AsthiSfx
    {
        public static bool PreviewMode;
        public static float Clock;                                     // driver time used for logging
        public static readonly List<string> Log = new List<string>();
        static int nextId = 1;
        static Transform root;

        public class LoopHandle
        {
            public int id; public AudioSource src; public string clip; public float vol; public Vector3 pos; public bool spatial; public Transform follow;
            public void SetVolume(float v)
            {
                vol = v;
                if (src) src.volume = v;
                if (PreviewMode) LogVol(this);
            }
            public void SetPosition(Vector3 p)
            {
                pos = p;
                if (src) src.transform.position = p;
            }
            public void Stop()
            {
                if (src) Object.Destroy(src.gameObject);
                if (PreviewMode) Log.Add($"stop|{Clock:F3}|{id}");
                src = null;
            }
        }
        static readonly List<LoopHandle> loops = new List<LoopHandle>();

        static Transform Root()
        {
            if (root == null) root = new GameObject("AsthiSfx").transform;
            return root;
        }

        static float Az(Vector3 p, bool spatial)
        {
            if (!spatial) return 0f;
            var cam = Camera.main; if (cam == null) return 0f;
            var d = cam.transform.InverseTransformPoint(p);
            return Mathf.Atan2(d.x, Mathf.Max(0.001f, d.z)) * Mathf.Rad2Deg;
        }
        static float Dist(Vector3 p, bool spatial)
        {
            if (!spatial) return 1f;
            var cam = Camera.main; return cam ? Vector3.Distance(cam.transform.position, p) : 3f;
        }

        static AudioSource Make(string clip, Vector3 pos, float vol, float pitch, bool spatial, float minDist)
        {
            var c = AsthiAudioDirector.Clip(clip); if (c == null) return null;
            var go = new GameObject("sfx_" + clip);
            go.transform.SetParent(Root(), false);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = c; s.volume = vol; s.pitch = pitch; s.playOnAwake = false; s.dopplerLevel = 0f;
            s.spatialize = spatial; s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = minDist; s.maxDistance = 120f;
            return s;
        }

        public static void Play(string clip, Vector3 pos, float vol = 1f, float pitch = 1f, bool spatial = true, float minDist = 2f)
        {
            if (PreviewMode) { Log.Add($"one|{Clock:F3}|{clip}|{vol:F3}|{Az(pos, spatial):F1}|{Dist(pos, spatial):F2}|{pitch:F3}"); return; }
            var s = Make(clip, pos, vol, pitch, spatial, minDist); if (s == null) return;
            s.Play();
            Object.Destroy(s.gameObject, s.clip.length / Mathf.Max(0.1f, pitch) + 0.3f);
        }

        public static void Play2D(string clip, float vol = 1f) => Play(clip, Vector3.zero, vol, 1f, false);

        public static LoopHandle Loop(string clip, Vector3 pos, float vol, bool spatial = true, float minDist = 3f, float startOffset = 0f)
        {
            var h = new LoopHandle { id = nextId++, clip = clip, vol = vol, pos = pos, spatial = spatial };
            if (PreviewMode)
            {
                Log.Add($"loop|{Clock:F3}|{h.id}|{clip}|{vol:F3}|{Az(pos, spatial):F1}|{Dist(pos, spatial):F2}|{startOffset:F2}");
            }
            else
            {
                var s = Make(clip, pos, vol, 1f, spatial, minDist);
                if (s != null) { s.loop = true; if (startOffset > 0) s.time = Mathf.Repeat(startOffset, s.clip.length); s.Play(); h.src = s; }
            }
            loops.Add(h);
            return h;
        }

        static void LogVol(LoopHandle h) => Log.Add($"vol|{Clock:F3}|{h.id}|{h.vol:F3}|{Az(h.pos, h.spatial):F1}|{Dist(h.pos, h.spatial):F2}");

        public static void ResetLog() { Log.Clear(); loops.Clear(); nextId = 1; music = null; fadeDur = 0f; }

        // ---- score cues (only at cinematic moments): one at a time, faded out when the game takes over
        static LoopHandle music; static float fadeFrom, fadeT, fadeDur, keyT;
        public static LoopHandle PlayMusic(string clip, float vol)
        {
            if (music != null) { music.SetVolume(0f); music.Stop(); }
            var h = new LoopHandle { id = nextId++, clip = clip, vol = vol, pos = Vector3.zero, spatial = false };
            if (PreviewMode) Log.Add($"music|{Clock:F3}|{h.id}|{clip}|{vol:F3}");
            else { var s = Make(clip, Vector3.zero, vol, 1f, false, 1f); if (s != null) { s.loop = false; s.Play(); h.src = s; } }
            music = h; fadeDur = 0f; return h;
        }
        public static void FadeMusic(float seconds) { if (music == null) return; fadeFrom = music.vol; fadeT = 0f; fadeDur = Mathf.Max(0.1f, seconds); keyT = 0f; }
        /// Call once per frame (the directors do).
        public static void Update(float dt)
        {
            if (music == null || fadeDur <= 0f) return;
            fadeT += dt; keyT += dt;
            float v = Mathf.Lerp(fadeFrom, 0f, Mathf.SmoothStep(0f, 1f, fadeT / fadeDur));
            if (keyT > 0.2f || fadeT >= fadeDur) { keyT = 0f; music.SetVolume(v); }
            else if (music.src) music.src.volume = v;
            if (fadeT >= fadeDur) { music.Stop(); music = null; fadeDur = 0f; }
        }

        public static void SaveLog(string path) => System.IO.File.WriteAllLines(path, Log);
    }

    /// Simple direct haptic pulses + a continuous rumble layer (Touch / Touch Plus via OpenXR).
    public static class AsthiHaptic
    {
        static float rumbleL, rumbleR;
        public static readonly List<string> Log = new List<string>();
        public static bool Logging;

        public static void Pulse(float amp, float dur, bool left = true, bool right = true)
        {
            amp = Mathf.Clamp01(amp);
            if (Logging) Log.Add($"pulse|{AsthiSfx.Clock:F3}|{amp:F2}|{dur:F3}|{(left ? 1 : 0)}{(right ? 1 : 0)}");
            if (left) Send(UnityEngine.XR.XRNode.LeftHand, amp, dur);
            if (right) Send(UnityEngine.XR.XRNode.RightHand, amp, dur);
        }

        /// Continuous rumble — call every frame with the desired level (0 = off).
        public static void Rumble(float left, float right)
        {
            rumbleL = left; rumbleR = right;
            float d = Mathf.Max(0.03f, Time.unscaledDeltaTime * 2.2f);
            if (left > 0.02f) Send(UnityEngine.XR.XRNode.LeftHand, Mathf.Clamp01(left), d);
            if (right > 0.02f) Send(UnityEngine.XR.XRNode.RightHand, Mathf.Clamp01(right), d);
        }

        static void Send(UnityEngine.XR.XRNode node, float amp, float dur)
        {
            var dev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if (dev.isValid) dev.SendHapticImpulse(0, amp, dur);
        }
    }
}
