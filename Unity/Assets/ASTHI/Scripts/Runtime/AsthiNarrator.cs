using System;
using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// The calm guiding voice: plays narrator lines (2D, intimate), shows matching subtitles on a lazy-follow plate
    /// under the gaze, and ducks the music bed while speaking.
    public class AsthiNarrator : MonoBehaviour
    {
        [Serializable] public class Line { public string id; public string text; public float dur; }
        [Serializable] class LineSet { public Line[] lines; }

        [Serializable]
        public class Subtitle { public string id; public Renderer r; }

        public Camera head;
        public Subtitle[] subtitles;
        public float distance = 2.2f;
        public float downAngle = 17f;
        public Transform plate;

        readonly Dictionary<string, Line> lines = new Dictionary<string, Line>();
        readonly Queue<string> queue = new Queue<string>();
        string current; float remaining; float shown; Renderer currentR; float alpha;
        float followYaw; bool followInit;
        public float Duck { get; private set; } = 1f;
        public bool Speaking => current != null;
        public static AsthiNarrator Instance { get; private set; }
        static MaterialPropertyBlock mpb;

        void Awake() { Instance = this; Load(); }

        public void Load()
        {
            if (lines.Count > 0) return;
            var ta = Resources.Load<TextAsset>("Data/vo_lines");
            if (ta == null) return;
            foreach (var l in JsonUtility.FromJson<LineSet>(ta.text).lines) lines[l.id] = l;
            foreach (var s in subtitles) if (s.r) s.r.enabled = false;
        }

        public float Duration(string id) => lines.TryGetValue(id, out var l) ? l.dur : 3f;

        /// Queue a line. Returns its duration.
        public float Say(string id)
        {
            Load();
            queue.Enqueue(id);
            return Duration(id);
        }

        public void SayNow(string id)
        {
            queue.Clear();
            current = null; remaining = 0f;
            Say(id);
        }

        public void Tick(float dt)
        {
            if (current == null && queue.Count > 0)
            {
                current = queue.Dequeue();
                remaining = Duration(current) + 0.35f;
                AsthiSfx.Play2D(current, 1f);
                if (currentR) currentR.enabled = false;
                currentR = Array.Find(subtitles, s => s.id == "sub_" + current)?.r;
                alpha = 0f;
            }
            if (current != null)
            {
                remaining -= dt;
                if (remaining <= 0f) current = null;
            }
            float target = current != null ? 1f : 0f;
            alpha = Mathf.MoveTowards(alpha, target, dt * (target > alpha ? 4f : 2.5f));
            Duck = Mathf.MoveTowards(Duck, current != null ? 0.45f : 1f, dt * 1.5f);

            // lazy-follow plate below the gaze
            if (head && plate)
            {
                AsthiInput.HeadYaw(head, out float yaw);
                if (!followInit) { followYaw = yaw; followInit = true; }
                if (Mathf.Abs(Mathf.DeltaAngle(followYaw, yaw)) > 22f || current == null) followYaw = Mathf.LerpAngle(followYaw, yaw, dt * 2.5f);
                var rot = Quaternion.Euler(downAngle, followYaw, 0f);
                plate.position = head.transform.position + rot * Vector3.forward * distance;
                plate.rotation = rot;
            }
            if (currentR)
            {
                currentR.enabled = alpha > 0.01f;
                mpb ??= new MaterialPropertyBlock();
                currentR.GetPropertyBlock(mpb);
                mpb.SetFloat("_Alpha", alpha * 0.92f);
                mpb.SetFloat("_Reveal", 1f);
                mpb.SetFloat("_GlowStrength", 0.25f);
                currentR.SetPropertyBlock(mpb);
            }
        }
    }
}
