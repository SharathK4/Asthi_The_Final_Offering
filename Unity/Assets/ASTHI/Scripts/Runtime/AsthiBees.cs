using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// Golden guide bees: a swarm that bursts from the lantern and races along the true path for a few turns, then is gone.
    /// They light the hedges as they pass (secondary light) and their buzz sweeps through 3D space.
    public class AsthiBees : MonoBehaviour
    {
        public Renderer[] bees;
        public ParticleSystem trail;
        public AsthiWorldLighting world;
        public float speed = 6.5f;
        public bool Active { get; private set; }
        readonly List<Vector3> path = new List<Vector3>();
        float s, length, fade, t;
        Vector3 center;
        AsthiSfx.LoopHandle buzz;
        static MaterialPropertyBlock mpb;

        public void Launch(List<Vector3> pts)
        {
            if (pts == null || pts.Count < 2) return;
            path.Clear(); path.AddRange(pts);
            length = 0f; for (int i = 0; i < path.Count - 1; i++) length += Vector3.Distance(path[i], path[i + 1]);
            s = 0f; fade = 0f; Active = true;
            AsthiSfx.Play("sfx_bees_pass", path[0], 0.9f, Random.Range(0.95f, 1.08f));
            buzz?.Stop();
            buzz = AsthiSfx.Loop("loop_bees_loop", path[0], 0.0f, true, 1.5f);
            AsthiHaptic.Pulse(0.3f, 0.12f);
        }

        Vector3 At(float d)
        {
            d = Mathf.Clamp(d, 0f, length);
            for (int i = 0; i < path.Count - 1; i++)
            {
                float seg = Vector3.Distance(path[i], path[i + 1]);
                if (d <= seg) return Vector3.Lerp(path[i], path[i + 1], seg > 0 ? d / seg : 0f);
                d -= seg;
            }
            return path[path.Count - 1];
        }

        public void Tick(float dt, Camera cam)
        {
            t += dt;
            if (!Active)
            {
                foreach (var b in bees) if (b) b.enabled = false;
                return;
            }
            s += speed * dt;
            bool ending = s > length;
            fade = ending ? Mathf.MoveTowards(fade, 0f, dt * 1.6f) : Mathf.MoveTowards(fade, 1f, dt * 4f);
            center = At(s) + (ending ? Vector3.up * (s - length) * 0.8f : Vector3.zero);
            mpb ??= new MaterialPropertyBlock();
            for (int i = 0; i < bees.Length; i++)
            {
                var b = bees[i]; if (!b) continue;
                float lag = i * 0.32f;
                Vector3 orbit = new Vector3(Mathf.Sin(t * (9f + i) + i * 1.7f), Mathf.Sin(t * (13f + i * 0.7f) + i) * 0.6f, Mathf.Cos(t * (11f + i) + i * 2.3f)) * 0.22f;
                Vector3 p = At(s - lag) + orbit + Vector3.up * (ending ? (s - length) * 0.8f : 0f);
                b.transform.position = p;
                if (cam) b.transform.rotation = Quaternion.LookRotation(p - cam.transform.position);
                b.enabled = fade > 0.01f;
                b.GetPropertyBlock(mpb); mpb.SetFloat("_Intensity", fade * (1.6f + 0.6f * Mathf.Sin(t * 30f + i))); b.SetPropertyBlock(mpb);
                if (trail && fade > 0.05f)
                    trail.Emit(new ParticleSystem.EmitParams { position = p, startSize = 0.05f, startLifetime = 0.45f, startColor = new Color(1f, 0.78f, 0.3f, fade), velocity = Vector3.zero }, 1);
            }
            if (world)
            {
                world.light2Pos = center;
                world.light2Intensity = fade * 1.5f;
                world.light2Color = new Color(1f, 0.72f, 0.25f);
                world.light2Radius = 3.8f;
            }
            if (buzz != null) { buzz.SetPosition(center); buzz.SetVolume(fade * 0.8f); }
            if (ending && fade <= 0f)
            {
                Active = false;
                buzz?.Stop(); buzz = null;
                if (world) world.light2Intensity = 0f;
            }
        }
    }
}
