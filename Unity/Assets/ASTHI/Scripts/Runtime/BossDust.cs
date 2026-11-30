using UnityEngine;

namespace Asthi
{
    /// Sand dust for the desert fight, all in one camera-facing mesh: slow drifting veils that always hang over the dunes around the viewer,
    /// and bursts kicked up by the dragon (its coils, its landing, the downwash of its wings), the warrior's roll, the fire striking sand,
    /// and the expanding wall of a wing-beat gust. Driven by the director's clock (slow motion slows the dust).
    public class BossDust : MonoBehaviour
    {
        public MeshFilter mf;
        public int max = 900, veils = 70;
        public float veilRadius = 70f;
        struct P { public Vector3 pos, vel; public float life, dur, size, grow, alpha, seed; public Color tint; public bool veil; }
        P[] ps; int head; Mesh mesh;
        Vector3[] v; Vector2[] uv, uv2; Color[] col; int[] tri;
        System.Random rnd = new System.Random(3);
        float R() => (float)rnd.NextDouble();

        void Init()
        {
            ps = new P[max]; v = new Vector3[max * 4]; uv = new Vector2[max * 4]; uv2 = new Vector2[max * 4]; col = new Color[max * 4]; tri = new int[max * 6];
            for (int i = 0; i < max; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                tri[i * 6] = i * 4; tri[i * 6 + 1] = i * 4 + 2; tri[i * 6 + 2] = i * 4 + 1; tri[i * 6 + 3] = i * 4; tri[i * 6 + 4] = i * 4 + 3; tri[i * 6 + 5] = i * 4 + 2;
            }
            mesh = new Mesh { name = "Dust" }; mesh.MarkDynamic();
            mesh.vertices = v; mesh.uv = uv; mesh.uv2 = uv2; mesh.colors = col; mesh.triangles = tri;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
            mf.sharedMesh = mesh;
        }

        int Slot()
        {
            for (int k = 0; k < max; k++) { int i = (head + k) % max; if (ps[i].dur <= 0f && !ps[i].veil) { head = (i + 1) % max; return i; } }
            int j = head; head = (head + 1) % max; if (ps[j].veil) { j = (j + 1) % max; } return j;
        }

        public void Puff(Vector3 p, Vector3 vel, float size, float dur, float alpha, Color tint)
        {
            if (ps == null) Init();
            int i = Slot();
            ps[i] = new P { pos = p, vel = vel, life = 0f, dur = dur * (0.75f + 0.5f * R()), size = size * (0.7f + 0.6f * R()), grow = 0.8f + 1.4f * R(), alpha = alpha, seed = R() * 50f, tint = tint };
        }

        /// A billow of sand thrown up and out (dragon impacts, rolls, fire hitting sand).
        public void Burst(Vector3 p, int n, float speed, float size, float dur = 3.5f, float alpha = 0.85f)
        {
            for (int k = 0; k < n; k++)
            {
                var d = Random.insideUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + 0.15f;
                Puff(p + new Vector3(d.x, 0, d.z) * size * 0.4f, d * speed * (0.4f + 0.6f * R()), size, dur, alpha, Color.white);
            }
        }

        /// A ring of dust racing outward along the ground (the shockwave of a wing beat).
        public void Ring(Vector3 c, float radius, float speed, int n, float size)
        {
            for (int k = 0; k < n; k++)
            {
                float a = k / (float)n * Mathf.PI * 2f + R() * 0.2f; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                Puff(c + d * radius + Vector3.up * size * 0.25f, d * speed + Vector3.up * (0.5f + R()), size, 2.6f, 0.8f, Color.white);
            }
        }

        public void Tick(float dt, Transform cam, Vector2 wind)
        {
            if (ps == null) Init();
            Vector3 c = cam ? cam.position : Vector3.zero;
            Vector3 right = cam ? cam.right : Vector3.right, up = cam ? cam.up : Vector3.up;
            var wv = new Vector3(wind.x, 0, wind.y);
            // veils: always some drifting dust banks around the viewer, recycled as they leave
            int have = 0; for (int i = 0; i < max; i++) if (ps[i].veil) have++;
            for (int k = have; k < veils; k++)
            {
                int i = Slot(); float a = R() * Mathf.PI * 2f, d = 8f + R() * veilRadius;
                ps[i] = new P { pos = c + new Vector3(Mathf.Sin(a) * d, 0.5f + R() * 5f, Mathf.Cos(a) * d), vel = wv * (1.5f + R() * 2.5f), life = R() * 10f, dur = 12f + R() * 10f,
                                size = 7f + R() * 12f, grow = 0.3f, alpha = 0.22f + R() * 0.22f, seed = R() * 50f, tint = Color.white, veil = true };
            }
            for (int i = 0; i < max; i++)
            {
                ref var q = ref ps[i]; int b = i * 4;
                if (q.dur <= 0f) { v[b] = v[b + 1] = v[b + 2] = v[b + 3] = c; col[b].a = col[b + 1].a = col[b + 2].a = col[b + 3].a = 0f; continue; }
                q.life += dt;
                if (q.life >= q.dur || (q.veil && (q.pos - c).sqrMagnitude > (veilRadius + 20f) * (veilRadius + 20f))) { q.dur = 0f; q.veil = false; continue; }
                if (!q.veil) { q.vel += wv * dt * 1.2f; q.vel *= 1f - dt * 0.9f; q.vel.y -= dt * 0.25f; }
                q.pos += q.vel * dt;
                if (q.pos.y < 0.2f) { q.pos.y = 0.2f; q.vel.y = Mathf.Abs(q.vel.y) * 0.2f; }
                float k = q.life / q.dur;
                float s = q.size * (0.6f + q.grow * k);
                float a2 = q.veil ? Mathf.Sin(k * Mathf.PI) : Mathf.Clamp01(k * 6f) * (1f - k) * (1f - k) * 1.6f;
                var cc = q.tint; cc.a = Mathf.Clamp01(a2 * q.alpha);
                var r = right * s; var u = up * s;
                v[b] = q.pos - r - u; v[b + 1] = q.pos + r - u; v[b + 2] = q.pos + r + u; v[b + 3] = q.pos - r + u;
                col[b] = col[b + 1] = col[b + 2] = col[b + 3] = cc;
                var sd = new Vector2(q.seed, k); uv2[b] = uv2[b + 1] = uv2[b + 2] = uv2[b + 3] = sd;
            }
            mesh.vertices = v; mesh.colors = col; mesh.uv2 = uv2;
        }
    }
}
