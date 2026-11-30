using UnityEngine;

namespace Asthi
{
    /// Soft glowing puffs drawn as one camera-facing mesh: lake spray when the serpent breaks the surface, frost breath before a volley,
    /// ice dust when a lance shatters, embers on a parry. Driven by the director's clock (slow motion freezes the spray in the air).
    public class BossSpray : MonoBehaviour
    {
        public MeshFilter mf;
        public int max = 700;
        struct P { public Vector3 pos, vel; public float life, dur, size, grow; public Color c; }
        P[] ps; int head; Mesh mesh;
        Vector3[] v; Vector2[] uv; Color[] col; int[] tri;

        void Init()
        {
            ps = new P[max]; v = new Vector3[max * 4]; uv = new Vector2[max * 4]; col = new Color[max * 4]; tri = new int[max * 6];
            for (int i = 0; i < max; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                tri[i * 6] = i * 4; tri[i * 6 + 1] = i * 4 + 2; tri[i * 6 + 2] = i * 4 + 1; tri[i * 6 + 3] = i * 4; tri[i * 6 + 4] = i * 4 + 3; tri[i * 6 + 5] = i * 4 + 2;
            }
            mesh = new Mesh { name = "Spray" }; mesh.MarkDynamic();
            mesh.vertices = v; mesh.uv = uv; mesh.colors = col; mesh.triangles = tri;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 800f);
            mf.sharedMesh = mesh;
        }

        public void Puff(Vector3 p, Vector3 vel, Color c, float size, float dur)
        {
            if (ps == null) Init();
            ps[head] = new P { pos = p, vel = vel, life = 0f, dur = dur * Random.Range(0.7f, 1.2f), size = size * Random.Range(0.7f, 1.3f), grow = Random.Range(0.8f, 1.6f), c = c };
            head = (head + 1) % max;
        }

        /// A burst: n puffs thrown up and out (a column of spray when speed is high).
        public void Burst(Vector3 p, int n, float speed, Color c, float size)
        {
            for (int i = 0; i < n; i++)
            {
                var d = Random.insideUnitSphere; d.y = Mathf.Abs(d.y) * 1.6f + 0.3f;
                Puff(p + Random.insideUnitSphere * size * 0.6f, d * speed * Random.Range(0.4f, 1f), c, size, Random.Range(1.2f, 2.6f));
            }
        }

        public void Tick(float dt, Transform cam)
        {
            if (ps == null) Init();
            Vector3 right = cam ? cam.right : Vector3.right, up = cam ? cam.up : Vector3.up;
            for (int i = 0; i < max; i++)
            {
                ref var q = ref ps[i];
                int b = i * 4;
                if (q.dur <= 0f || q.life >= q.dur) { v[b] = v[b + 1] = v[b + 2] = v[b + 3] = Vector3.zero; col[b].a = col[b + 1].a = col[b + 2].a = col[b + 3].a = 0f; q.dur = 0f; continue; }
                q.life += dt;
                q.vel += Vector3.down * 6f * dt; q.vel *= 1f - dt * 1.4f;
                q.pos += q.vel * dt;
                if (q.pos.y < 0.05f && q.vel.y < 0f) { q.pos.y = 0.05f; q.vel.y *= -0.1f; }
                float k = q.life / q.dur;
                float s = q.size * (0.5f + q.grow * k);
                float a = Mathf.Clamp01(k * 8f) * (1f - k) * (1f - k);
                var c = q.c; c.a = a * 0.55f;
                var r = right * s; var u = up * s;
                v[b] = q.pos - r - u; v[b + 1] = q.pos + r - u; v[b + 2] = q.pos + r + u; v[b + 3] = q.pos - r + u;
                col[b] = col[b + 1] = col[b + 2] = col[b + 3] = c;
            }
            mesh.vertices = v; mesh.colors = col;
        }
    }
}
