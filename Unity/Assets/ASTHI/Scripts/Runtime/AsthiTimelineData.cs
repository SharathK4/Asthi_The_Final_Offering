using System;
using UnityEngine;

namespace Asthi
{
    [Serializable] public class SphPos { public float az, el, dist; }
    [Serializable] public class CueMove { public SphPos[] path; public float dur; }

    [Serializable]
    public class AudioCue
    {
        public string clip;
        public float t, az, el, dist = 6f, vol = 1f, pitch = 1f;
        public bool spatial = true;
        public CueMove move;
    }

    [Serializable]
    public class AudioLoop
    {
        public string clip;
        public float t, az, el, dist = 8f, vol = 1f, fadeIn = 2f, offset;
        public bool spatial = true;
    }

    [Serializable] public class MusicCue { public string clip; public float t, vol = 1f; }
    [Serializable] public class ExitCue { public string clip; public float vol = 1f, fade = 2f; }
    [Serializable] public class WarpKey { public float a, b; }

    [Serializable]
    public class TitleMarks
    {
        public float axis, eclipse, dadhichi, vritra, waves, sun, vajra, titleHit, deva, subtitle, sweep, prompt, musicEnd;
        public float[] moons;
    }

    [Serializable]
    public class TitleTimeline
    {
        public MusicCue music;
        public string alt;
        public WarpKey[] warp;
        public TitleMarks marks;
        public AudioCue[] cues;
        public AudioLoop[] loops;
        public ExitCue exit;
        public string haptics;

        /// Maps music time onto the reveal-map's authored time so visuals land on the score's real hits.
        public float Warp(float t)
        {
            if (warp == null || warp.Length < 2) return t;
            for (int i = 0; i < warp.Length - 1; i++)
            {
                var k0 = warp[i]; var k1 = warp[i + 1];
                if (t <= k1.a) return Mathf.Lerp(k0.b, k1.b, Mathf.InverseLerp(k0.a, k1.a, t));
            }
            var last = warp[warp.Length - 1];
            return last.b + (t - last.a);
        }
    }

    [Serializable]
    public class StoryMarks
    {
        public float songOffset, finale, titleIn, titleHit, tagline, fadeOut, end;
        public float[] epigraph;
    }

    [Serializable] public class StoryPanelDef { public string name; public float az, el, dist, width, start, end; }

    [Serializable]
    public class StoryTimeline
    {
        public MusicCue music;
        public StoryMarks marks;
        public StoryPanelDef[] panels;
        public AudioCue[] cues;
        public AudioLoop[] loops;
        public string haptics;
    }

    public static class Sph
    {
        /// az: +right, el: +up, around the scene root's forward.
        public static Vector3 Dir(float azDeg, float elDeg)
        {
            float az = azDeg * Mathf.Deg2Rad, el = elDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az));
        }
        public static Vector3 Pos(float az, float el, float dist) => Dir(az, el) * dist;
    }
}
