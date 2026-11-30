using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// Sample-accurate cinematic audio: every cue is scheduled on the DSP clock at scene start,
    /// spatial cues are HRTF point sources (Meta XR Audio spatializer) positioned around the scene root.
    public class AsthiAudioDirector : MonoBehaviour
    {
        public Transform sceneRoot;
        public float masterVolume = 1f;

        class Live { public AudioSource src; public AudioCue cue; public AudioLoop loop; public float baseVol; public double start; }
        readonly List<Live> live = new List<Live>();
        AudioSource musicSrc;
        float musicBaseVol = 1f;
        double dspStart = -1;
        float fadeMul = 1f, fadeFrom = 1f, fadeDur = -1f, fadeT;

        public bool Started => dspStart > 0;
        public double DspStart => dspStart;
        public double Elapsed => Started ? AudioSettings.dspTime - dspStart : 0.0;

        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        public static AudioClip Clip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (!cache.TryGetValue(name, out var c) || c == null)
            {
                c = Resources.Load<AudioClip>("Audio/" + name);
                if (c == null) Debug.LogWarning("[ASTHI] Missing clip " + name);
                cache[name] = c;
            }
            return c;
        }

        AudioSource MakeSource(string label, bool spatial, float dist)
        {
            var go = new GameObject("snd_" + label);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.dopplerLevel = 0f;
            s.spatialize = spatial;
            s.spatialBlend = spatial ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = Mathf.Max(1.5f, dist);
            s.maxDistance = 250f;
            s.spread = 0f;
            s.reverbZoneMix = 0f;
            return s;
        }

        void Place(AudioSource s, float az, float el, float dist)
        {
            var root = sceneRoot ? sceneRoot : transform;
            s.transform.position = root.TransformPoint(Sph.Pos(az, el, dist));
        }

        /// Schedules the music, all cues and loops. Returns the DSP start time.
        public double Begin(MusicCue music, AudioCue[] cues, AudioLoop[] loops, double leadIn = 0.25)
        {
            Preload(music, cues, loops);
            dspStart = AudioSettings.dspTime + leadIn;
            if (music != null && !string.IsNullOrEmpty(music.clip))
            {
                musicSrc = MakeSource("music", false, 1f);
                musicSrc.clip = Clip(music.clip);
                musicBaseVol = music.vol;
                musicSrc.volume = music.vol * masterVolume;
                musicSrc.bypassReverbZones = true;
                musicSrc.PlayScheduled(dspStart + music.t);
            }
            if (cues != null)
                foreach (var c in cues)
                {
                    var clip = Clip(c.clip); if (clip == null) continue;
                    var s = MakeSource(c.clip, c.spatial, c.dist);
                    s.clip = clip; s.pitch = c.pitch; s.volume = c.vol * masterVolume;
                    if (c.spatial) Place(s, c.az, c.el, c.dist);
                    double at = dspStart + c.t;
                    if (c.t < 0) { s.time = Mathf.Min(-c.t, clip.length - 0.01f); at = dspStart; }
                    s.PlayScheduled(at);
                    live.Add(new Live { src = s, cue = c, baseVol = c.vol, start = at });
                }
            if (loops != null)
                foreach (var l in loops)
                {
                    var clip = Clip(l.clip); if (clip == null) continue;
                    var s = MakeSource(l.clip, l.spatial, l.dist);
                    s.clip = clip; s.loop = true; s.volume = 0f;
                    if (l.spatial) Place(s, l.az, l.el, l.dist);
                    if (l.offset > 0) s.timeSamples = (int)(Mathf.Repeat(l.offset, clip.length) * clip.frequency);
                    s.PlayScheduled(dspStart + l.t);
                    live.Add(new Live { src = s, loop = l, baseVol = l.vol, start = dspStart + l.t });
                }
            return dspStart;
        }

        void Preload(MusicCue music, AudioCue[] cues, AudioLoop[] loops)
        {
            void L(string n) { var c = Clip(n); if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData(); }
            if (music != null) L(music.clip);
            if (cues != null) foreach (var c in cues) L(c.clip);
            if (loops != null) foreach (var l in loops) L(l.clip);
        }

        public void PlayOneShot2D(string clip, float vol)
        {
            var c = Clip(clip); if (c == null) return;
            var s = MakeSource(clip, false, 1f);
            s.clip = c; s.volume = vol * masterVolume; s.Play();
            Destroy(s.gameObject, c.length + 0.5f);
        }

        public void FadeAll(float seconds)
        {
            fadeFrom = fadeMul; fadeDur = Mathf.Max(0.01f, seconds); fadeT = 0f;
        }

        void Update()
        {
            if (!Started) return;
            if (fadeDur > 0f)
            {
                fadeT += Time.unscaledDeltaTime;
                fadeMul = Mathf.Lerp(fadeFrom, 0f, Mathf.Clamp01(fadeT / fadeDur));
            }
            double now = AudioSettings.dspTime;
            if (musicSrc) musicSrc.volume = musicBaseVol * masterVolume * fadeMul;
            foreach (var lv in live)
            {
                if (lv.src == null) continue;
                float vol = lv.baseVol;
                if (lv.loop != null)
                {
                    float since = (float)(now - lv.start);
                    vol *= Mathf.Clamp01(since / Mathf.Max(0.01f, lv.loop.fadeIn));
                }
                lv.src.volume = vol * masterVolume * fadeMul;
                var mv = lv.cue != null ? lv.cue.move : null;
                if (mv != null && mv.path != null && mv.path.Length > 1)
                {
                    float u = Mathf.Clamp01((float)(now - lv.start) / Mathf.Max(0.01f, mv.dur)) * (mv.path.Length - 1);
                    int i = Mathf.Min((int)u, mv.path.Length - 2); float f = u - i;
                    var a = mv.path[i]; var b = mv.path[i + 1];
                    Place(lv.src, Mathf.Lerp(a.az, b.az, f), Mathf.Lerp(a.el, b.el, f), Mathf.Lerp(a.dist, b.dist, f));
                }
            }
        }
    }
}
