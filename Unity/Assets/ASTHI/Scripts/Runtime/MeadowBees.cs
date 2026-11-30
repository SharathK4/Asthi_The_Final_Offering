using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// The golden bees of the maze — rare, for those running out of night. Only once the moon has sunk far enough (urgency > 0)
    /// does a small swarm rise at the pilgrim, at long irregular intervals, and race a few cells along the way OUT FROM WHERE HE
    /// STANDS (a breadth-first search to the exit through the real maze, so they lead out of dead ends too) — too fast to follow
    /// without focus, then gone. Glowing points with soft halos (no sparks). One dynamic mesh = one draw call; a spatial buzz rides along.
    public class MeadowBees : MonoBehaviour
    {
        public Transform pilgrim;
        public bool active;
        [Range(0, 1)] public float urgency;               // 0 = none, 1 = the moon is nearly down
        public int n = 15, exitCol = 2; public float x0, z0, pitch = 3.6f, thick = 2.0f, corridor = 1.6f, floor;
        public int[] wallsH, wallsV;                       // (n+1) x n and n x (n+1), row-major, 1 = hedge
        public float speed = 7.0f, height = 1.25f; public int leadCells = 7, perSwarm = 7;
        public float coreSize = 0.09f, haloSize = 0.75f;
        public string[] buzz = { "jx_bees_pass_a", "jx_bees_pass_b" };
        public float NextIn => timer;

        class Bee { public float s, phase, lat, hgt, life; }
        readonly List<Bee> bees = new List<Bee>();
        readonly List<Vector3> route = new List<Vector3>(); float[] arc = new float[0];
        float timer = 20f; int swarmIdx; Mesh mesh;
        readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<Color> col = new List<Color>(); readonly List<int> tri = new List<int>();

        public Vector3 Cell(int r, int c) => new Vector3(x0 + thick + c * pitch + corridor * 0.5f, floor, z0 + thick + r * pitch + corridor * 0.5f);
        public Vector2Int CellOf(Vector3 p) => new Vector2Int(Mathf.Clamp(Mathf.FloorToInt((p.z - z0 - thick * 0.5f) / pitch), 0, n - 1), Mathf.Clamp(Mathf.FloorToInt((p.x - x0 - thick * 0.5f) / pitch), 0, n - 1));
        bool WallH(int line, int c) => wallsH == null || wallsH[line * n + c] != 0;
        /// True if two neighbouring cells are joined (no hedge between them).
        public bool Open(Vector2Int a, Vector2Int b)
        {
            if (b.x < 0 || b.x >= n || b.y < 0 || b.y >= n) return false;
            var d = b - a;
            if (Mathf.Abs(d.x) + Mathf.Abs(d.y) != 1) return false;
            return d.x != 0 ? !WallH(Mathf.Max(a.x, b.x), a.y) : !WallV(a.x, Mathf.Max(a.y, b.y));
        }
        bool WallV(int r, int line) => wallsV == null || wallsV[r * (n + 1) + line] != 0;

        /// Cells from `from` to the exit through the maze (breadth-first).
        public List<Vector2Int> PathOut(Vector2Int from)
        {
            var goal = new Vector2Int(n - 1, exitCol);
            var prev = new Dictionary<Vector2Int, Vector2Int>(); var q = new Queue<Vector2Int>();
            q.Enqueue(from); prev[from] = from;
            while (q.Count > 0)
            {
                var c = q.Dequeue(); if (c == goal) break;
                foreach (var d in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
                {
                    var nb = c + d;
                    if (nb.x < 0 || nb.x >= n || nb.y < 0 || nb.y >= n || prev.ContainsKey(nb)) continue;
                    if (d.x != 0 && WallH(Mathf.Max(nb.x, c.x), c.y)) continue;
                    if (d.y != 0 && WallV(c.x, Mathf.Max(nb.y, c.y))) continue;
                    prev[nb] = c; q.Enqueue(nb);
                }
            }
            var path = new List<Vector2Int>();
            if (!prev.ContainsKey(goal)) return path;
            for (var c = goal; ; c = prev[c]) { path.Add(c); if (c == from) break; }
            path.Reverse(); return path;
        }

        void Init() { mesh = new Mesh { name = "Bees" }; mesh.MarkDynamic(); GetComponent<MeshFilter>().sharedMesh = mesh; }

        Vector3 At(float s, out Vector3 dir)
        {
            dir = Vector3.forward;
            if (route.Count < 2) return pilgrim ? pilgrim.position : Vector3.zero;
            s = Mathf.Clamp(s, 0, arc[arc.Length - 1]);
            for (int i = 1; i < route.Count; i++)
                if (s <= arc[i]) { float f = (s - arc[i - 1]) / Mathf.Max(arc[i] - arc[i - 1], 1e-4f); dir = (route[i] - route[i - 1]).normalized; return Vector3.Lerp(route[i - 1], route[i], f); }
            return route[route.Count - 1];
        }

        /// Release a swarm now (the director may also call this).
        public void Swarm()
        {
            if (!pilgrim) return;
            var path = PathOut(CellOf(pilgrim.position));
            route.Clear(); route.Add(pilgrim.position);
            for (int i = 0; i < path.Count && i <= leadCells; i++) route.Add(Cell(path[i].x, path[i].y));
            if (route.Count < 3) return;
            arc = new float[route.Count];
            for (int i = 1; i < route.Count; i++) arc[i] = arc[i - 1] + Vector3.Distance(route[i - 1], route[i]);
            bees.Clear();
            for (int k = 0; k < perSwarm; k++)
                bees.Add(new Bee { s = -k * 0.4f, phase = Random.value * 6.28f, lat = Random.Range(-0.3f, 0.3f), hgt = Random.Range(-0.2f, 0.35f), life = 0f });
            AsthiSfx.Play(buzz[swarmIdx++ % buzz.Length], pilgrim.position + Vector3.up * height, 1f, Random.Range(0.95f, 1.06f), true, 3f);
        }

        void Update() { if (Application.isPlaying) Tick(Time.deltaTime, Camera.main ? Camera.main.transform : null); }

        public void Tick(float dt, Transform cam)
        {
            if (mesh == null) Init();
            if (active && urgency > 0.001f && pilgrim)
            {
                timer -= dt;
                if (timer <= 0f && bees.Count == 0) { Swarm(); timer = Mathf.Lerp(58f, 30f, urgency) + Random.Range(-6f, 6f); }
            }
            else timer = Mathf.Max(timer, 12f);
            v.Clear(); uv.Clear(); col.Clear(); tri.Clear();
            Vector3 right = cam ? cam.right : Vector3.right, up = cam ? cam.up : Vector3.up;
            float end = arc.Length > 0 ? arc[arc.Length - 1] : 0f;
            for (int i = bees.Count - 1; i >= 0; i--)
            {
                var b = bees[i];
                b.life += dt;
                b.s += speed * Mathf.Clamp01(b.life / 0.5f) * dt;
                if (b.s >= end || b.life > 14f) { bees.RemoveAt(i); continue; }
                float fadeIn = Mathf.Clamp01(b.life / 0.35f) * Mathf.Clamp01((b.s + 0.6f) / 0.6f), fadeOut = Mathf.Clamp01((end - b.s) / 2.2f);
                var p = At(Mathf.Max(0f, b.s), out var dir);
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                p += side * (b.lat + Mathf.Sin(b.life * 9f + b.phase) * 0.12f) + Vector3.up * (height + b.hgt + Mathf.Sin(b.life * 13f + b.phase * 2f) * 0.08f);
                float a = fadeIn * fadeOut;
                Quad(p, coreSize, new Color(1, 1, 1, a), right, up);
                Quad(p, haloSize, new Color(1, 1, 1, a * 0.6f), right, up);
            }
            mesh.Clear();
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(col); mesh.SetTriangles(tri, 0);
            mesh.bounds = new Bounds(pilgrim ? pilgrim.position : transform.position, Vector3.one * 80f);
        }

        void Quad(Vector3 c, float s, Color a, Vector3 r, Vector3 u)
        {
            int b = v.Count;
            v.Add(c + (-r - u) * s * 0.5f); v.Add(c + (r - u) * s * 0.5f); v.Add(c + (-r + u) * s * 0.5f); v.Add(c + (r + u) * s * 0.5f);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1));
            col.Add(a); col.Add(a); col.Add(a); col.Add(a);
            tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b + 1); tri.Add(b + 2); tri.Add(b + 3);
        }

        public bool Any => bees.Count > 0;
    }
}
