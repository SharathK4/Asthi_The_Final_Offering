using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// Perfect maze on a W x H grid (iterative recursive-backtracker). Cell (x,y): x east, y north.
    public class AsthiMaze
    {
        public readonly int W, H;
        public readonly bool[,] east;   // wall between (x,y) and (x+1,y)
        public readonly bool[,] north;  // wall between (x,y) and (x,y+1)
        public Vector2Int entrance, exit;

        public AsthiMaze(int w, int h)
        {
            W = w; H = h;
            east = new bool[w, h]; north = new bool[w, h];
        }

        public static AsthiMaze Generate(int w, int h, int seed, Vector2Int entrance, Vector2Int exit)
        {
            var m = new AsthiMaze(w, h) { entrance = entrance, exit = exit };
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) { m.east[x, y] = true; m.north[x, y] = true; }
            var rnd = new System.Random(seed);
            var seen = new bool[w, h];
            var stack = new Stack<Vector2Int>();
            var start = new Vector2Int(rnd.Next(w), rnd.Next(h));
            stack.Push(start); seen[start.x, start.y] = true;
            var nb = new List<Vector2Int>(4);
            while (stack.Count > 0)
            {
                var c = stack.Peek();
                nb.Clear();
                if (c.x > 0 && !seen[c.x - 1, c.y]) nb.Add(new Vector2Int(c.x - 1, c.y));
                if (c.x < w - 1 && !seen[c.x + 1, c.y]) nb.Add(new Vector2Int(c.x + 1, c.y));
                if (c.y > 0 && !seen[c.x, c.y - 1]) nb.Add(new Vector2Int(c.x, c.y - 1));
                if (c.y < h - 1 && !seen[c.x, c.y + 1]) nb.Add(new Vector2Int(c.x, c.y + 1));
                if (nb.Count == 0) { stack.Pop(); continue; }
                var n = nb[rnd.Next(nb.Count)];
                m.SetOpen(c, n, true);
                seen[n.x, n.y] = true;
                stack.Push(n);
            }
            // a few loops so it's a labyrinth to read, not just a tree
            for (int i = 0; i < w * h / 14; i++)
            {
                int x = rnd.Next(w - 1), y = rnd.Next(h - 1);
                if (rnd.Next(2) == 0) m.east[x, y] = false; else m.north[x, y] = false;
            }
            return m;
        }

        public void SetOpen(Vector2Int a, Vector2Int b, bool open)
        {
            if (a.x == b.x) { int y = Mathf.Min(a.y, b.y); north[a.x, y] = !open; }
            else { int x = Mathf.Min(a.x, b.x); east[x, a.y] = !open; }
        }

        public bool Open(Vector2Int a, Vector2Int b)
        {
            if (b.x < 0 || b.y < 0 || b.x >= W || b.y >= H) return false;
            if (a.x == b.x) return !north[a.x, Mathf.Min(a.y, b.y)];
            return !east[Mathf.Min(a.x, b.x), a.y];
        }

        static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        public List<Vector2Int> Path(Vector2Int from, Vector2Int to)
        {
            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var q = new Queue<Vector2Int>();
            q.Enqueue(from); prev[from] = from;
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                if (c == to) break;
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (!prev.ContainsKey(n) && Open(c, n)) { prev[n] = c; q.Enqueue(n); }
                }
            }
            var path = new List<Vector2Int>();
            if (!prev.ContainsKey(to)) return path;
            for (var c = to; c != from; c = prev[c]) path.Add(c);
            path.Add(from);
            path.Reverse();
            return path;
        }
    }

    /// Geometry mapping for a maze laid out in the world.
    [System.Serializable]
    public class MazeLayout
    {
        public int w = 13, h = 13;
        public float cell = 3.2f, thick = 0.85f, height = 2.9f;
        public Vector3 origin;                                 // world centre of the grid (ground level)
        public int seed = 1337;
        public Vector2Int Entrance => new Vector2Int(w / 2, 0);
        public Vector2Int Exit => new Vector2Int(w / 2 + 3, h - 1);
        public Vector3 Center(Vector2Int c) => origin + new Vector3((c.x - (w - 1) * 0.5f) * cell, 0f, (c.y - (h - 1) * 0.5f) * cell);
        public Vector2Int CellOf(Vector3 p)
        {
            var l = p - origin;
            return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(l.x / cell + (w - 1) * 0.5f), 0, w - 1),
                                  Mathf.Clamp(Mathf.RoundToInt(l.z / cell + (h - 1) * 0.5f), 0, h - 1));
        }
        public int WallCount => (w - 1) * h + w * (h - 1);
        /// index -> (isEast, x, y)
        public void WallInfo(int i, out bool isEast, out int x, out int y)
        {
            int ne = (w - 1) * h;
            if (i < ne) { isEast = true; x = i % (w - 1); y = i / (w - 1); }
            else { i -= ne; isEast = false; x = i % w; y = i / w; }
        }
        public void WallPose(int i, out Vector3 pos, out Vector3 size)
        {
            WallInfo(i, out bool e, out int x, out int y);
            var c = Center(new Vector2Int(x, y));
            if (e) { pos = c + new Vector3(cell * 0.5f, 0f, 0f); size = new Vector3(thick, height, cell + thick); }
            else { pos = c + new Vector3(0f, 0f, cell * 0.5f); size = new Vector3(cell + thick, height, thick); }
        }
        public bool WallState(AsthiMaze m, int i)
        {
            WallInfo(i, out bool e, out int x, out int y);
            return e ? m.east[x, y] : m.north[x, y];
        }
    }
}
