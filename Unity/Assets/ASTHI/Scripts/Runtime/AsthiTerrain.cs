using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// The Journey landscape as pure functions (shared by the scene builder and runtime ground-following):
    /// a fog meadow, a worn path winding up to the hill shrine, a ridge, and the valley where the maze waits.
    public static class AsthiTerrain
    {
        public const float ShrineZ = 66f, RidgeZ = 76f;
        public static readonly Vector3 MazeCenter = new Vector3(0f, 0f, 116f);   // y filled from Height()

        public static readonly Vector2[] PathKeys =
        {
            new Vector2(0f, 1.0f), new Vector2(1.4f, 8f), new Vector2(-2.2f, 17f), new Vector2(-3.2f, 27f), new Vector2(0.6f, 37f),
            new Vector2(2.6f, 46f), new Vector2(0.8f, 55f), new Vector2(0f, 61f), new Vector2(0f, 66f), new Vector2(0f, 71f), new Vector2(0f, 76.5f),
        };

        static List<Vector2> dense;
        public static List<Vector2> Dense()
        {
            if (dense != null) return dense;
            dense = new List<Vector2>();
            for (int i = 0; i < PathKeys.Length - 1; i++)
            {
                Vector2 p0 = PathKeys[Mathf.Max(i - 1, 0)], p1 = PathKeys[i], p2 = PathKeys[i + 1], p3 = PathKeys[Mathf.Min(i + 2, PathKeys.Length - 1)];
                for (int k = 0; k < 16; k++)
                {
                    float t = k / 16f, t2 = t * t, t3 = t2 * t;
                    dense.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            dense.Add(PathKeys[PathKeys.Length - 1]);
            return dense;
        }

        public static float PathDist(float x, float z, out float along)
        {
            var d = Dense(); float best = 1e9f; along = 0f; float acc = 0f;
            for (int i = 0; i < d.Count - 1; i++)
            {
                Vector2 a = d[i], b = d[i + 1], ab = b - a; float len = ab.magnitude;
                float t = Mathf.Clamp01(Vector2.Dot(new Vector2(x, z) - a, ab) / Mathf.Max(1e-5f, len * len));
                float dist = Vector2.Distance(new Vector2(x, z), a + ab * t);
                if (dist < best) { best = dist; along = acc + t * len; }
                acc += len;
            }
            return best;
        }
        public static float PathDist(float x, float z) => PathDist(x, z, out _);

        static float S(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        public static float Height(float x, float z)
        {
            float n = 0.55f * Mathf.Sin(x * 0.071f + 0.3f) * Mathf.Cos(z * 0.053f)
                    + 0.35f * Mathf.Sin(x * 0.17f + 1.1f) * Mathf.Sin(z * 0.13f + 0.4f)
                    + 0.12f * Mathf.Sin(x * 0.5f) * Mathf.Cos(z * 0.43f + 0.7f);
            float plateau = S(57f, 62f, z) * (1f - S(77f, 81f, z));
            float rise = S(28f, 62f, z) * 4.5f;
            float flank = S(5f, 18f, Mathf.Abs(x)) * S(48f, 64f, z) * (1f - S(80f, 92f, z)) * 5.0f;
            float drop = S(78f, 98f, z) * -19f * (1f - 0.4f * flank / 5.0f);
            float h = n * (1f - plateau * 0.85f) + rise + flank + drop;
            // the worn path is a little sunken and smoother
            float pd = PathDist(x, z);
            float sink = (1f - S(0.4f, 1.6f, pd)) * 0.08f * (1f - S(74f, 78f, z));
            return h - sink;
        }

        public static Vector3 OnGround(float x, float z) => new Vector3(x, Height(x, z), z);

        public static float MazeBaseY => Height(MazeCenter.x, MazeCenter.z);
    }
}
