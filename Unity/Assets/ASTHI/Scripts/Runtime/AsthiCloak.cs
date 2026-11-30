using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// The pilgrim's robe: the sculpted Hunyuan3D cloak, skinned to the Mixamo skeleton (linear blend, 4 weights) and
    /// simulated on top as a verlet cloth (works the same in the editor preview and on Quest, unlike Unity Cloth).
    /// Vertex colour R = freedom (0 pinned at shoulders / hood / sleeves .. 1 the hem). Free particles inherit real inertia in
    /// world space (the hem trails when he runs, lifts in gusts), are pulled softly back to the sculpted shape so the folds
    /// survive, are tethered to it, and are pushed out by capsules on the legs/hips so every stride kicks the cloth forward.
    /// UV-seam duplicates are welded into one particle, and normals are rebuilt across the welds (no seams).
    public class AsthiCloak : MonoBehaviour
    {
        // skinned mode (the robe)
        public Transform[] skinBones; public Matrix4x4[] bindposes;
        // legacy rigid mode (kept for old scenes)
        public Transform[] bones;
        public int[] vBone; public Vector3[] vLocal; public float[] vFree;
        public Transform[] capA, capB; public float[] capR;
        public float maxDist = 0.28f, gravity = 9.81f, damping = 0.05f, wind = 1f, thickness = 0.025f, shapeK = 0.11f;
        public int substeps = 2, iterations = 2;
        public bool useGround = true;

        Mesh mesh; int nV, nU;
        int[] vU, uRep; float[] uFree;
        Vector3[] bindV; BoneWeight[] bw; Matrix4x4[] boneM;
        Vector3[] pos, prev, anchor, outV, outN, uN; int[] tris;
        int[] cA, cB; float[] cL;
        int[] freeIdx;
        bool ready; float windDirX = 1f, windDirZ = 0f;
        bool Skinned => skinBones != null && skinBones.Length > 0 && bindposes != null && bindposes.Length == skinBones.Length;

        /// Legacy: anchors each vertex to the nearest torso bone (rigid mode only).
        public void Bind()
        {
            if (Skinned) return;
            var m = GetComponent<MeshFilter>().sharedMesh; var v = m.vertices; var col = m.colors;
            vBone = new int[v.Length]; vLocal = new Vector3[v.Length]; vFree = new float[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = transform.TransformPoint(v[i]); float best = 1e9f; int bi = 0;
                for (int b = 0; b < bones.Length; b++)
                {
                    Vector3 a = bones[b].position, c = bones[b].childCount > 0 ? bones[b].GetChild(0).position : a + Vector3.up * 0.1f;
                    Vector3 ab = c - a; float t = Mathf.Clamp01(Vector3.Dot(w - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    float d = (w - (a + ab * t)).sqrMagnitude; if (d < best) { best = d; bi = b; }
                }
                vBone[i] = bi; vLocal[i] = bones[bi].InverseTransformPoint(w);
                vFree[i] = col != null && col.Length == v.Length ? col[i].r : 0.5f;
            }
        }

        public void Init()
        {
            var mf = GetComponent<MeshFilter>();
            var src = mf.sharedMesh;
            mesh = Instantiate(src); mesh.name = "RobeSim"; mesh.MarkDynamic(); mf.sharedMesh = mesh;
            bindV = src.vertices; nV = bindV.Length; tris = src.triangles;
            var col = src.colors;
            if (Skinned) { bw = src.boneWeights; boneM = new Matrix4x4[skinBones.Length]; }
            // weld UV-seam duplicates
            vU = new int[nV]; var map = new Dictionary<Vector3Int, List<int>>(); var reps = new List<int>();
            for (int i = 0; i < nV; i++)                // weld within 0.8 mm (FBX round-trips split seam copies by a hair)
            {
                var c = new Vector3Int(Mathf.FloorToInt(bindV[i].x * 500f), Mathf.FloorToInt(bindV[i].y * 500f), Mathf.FloorToInt(bindV[i].z * 500f));
                int found = -1;
                for (int dx = -1; dx <= 1 && found < 0; dx++) for (int dy = -1; dy <= 1 && found < 0; dy++) for (int dz = -1; dz <= 1 && found < 0; dz++)
                    if (map.TryGetValue(c + new Vector3Int(dx, dy, dz), out var lst))
                        foreach (int u in lst) if ((bindV[uRepTmp(reps, u)] - bindV[i]).sqrMagnitude < 0.0008f * 0.0008f) { found = u; break; }
                if (found < 0) { found = reps.Count; reps.Add(i); if (!map.TryGetValue(c, out var l2)) map[c] = l2 = new List<int>(); l2.Add(found); }
                vU[i] = found;
            }
            uRep = reps.ToArray(); nU = uRep.Length;
            uFree = new float[nU];
            for (int i = 0; i < nV; i++)
            {
                float f = Skinned ? (col != null && col.Length == nV ? col[i].r : 0f) : vFree[i];
                uFree[vU[i]] = Mathf.Max(uFree[vU[i]], Mathf.Pow(Mathf.Clamp01(f), 1.5f));
            }
            pos = new Vector3[nU]; prev = new Vector3[nU]; anchor = new Vector3[nU]; uN = new Vector3[nU];
            outV = new Vector3[nV]; outN = new Vector3[nV];
            ComputeAnchors();
            for (int u = 0; u < nU; u++) pos[u] = prev[u] = anchor[u];
            // constraints: welded mesh edges that touch at least one free particle
            var edges = new HashSet<long>();
            var la = new List<int>(); var lb = new List<int>(); var ll = new List<float>();
            void E(int a, int b)
            {
                a = vU[a]; b = vU[b]; if (a == b) return; if (a > b) (a, b) = (b, a);
                if (uFree[a] < 0.02f && uFree[b] < 0.02f) return;
                if (edges.Add(((long)a << 32) | (uint)b)) { la.Add(a); lb.Add(b); ll.Add(Vector3.Distance(anchor[a], anchor[b])); }
            }
            for (int t = 0; t < tris.Length; t += 3) { E(tris[t], tris[t + 1]); E(tris[t + 1], tris[t + 2]); E(tris[t + 2], tris[t]); }
            cA = la.ToArray(); cB = lb.ToArray(); cL = ll.ToArray();
            var fl = new List<int>(); for (int u = 0; u < nU; u++) if (uFree[u] >= 0.02f) fl.Add(u);
            freeIdx = fl.ToArray();
            ready = true;
            Debug.Log($"[ASTHI] robe sim: {nV} verts -> {nU} particles, {freeIdx.Length} free, {cA.Length} links, colours {(col != null ? col.Length : 0)}");
        }

        static int uRepTmp(List<int> reps, int u) => reps[u];

        void ComputeAnchors()
        {
            if (Skinned)
            {
                for (int j = 0; j < skinBones.Length; j++) boneM[j] = skinBones[j] ? skinBones[j].localToWorldMatrix * bindposes[j] : Matrix4x4.identity;
                for (int u = 0; u < nU; u++)
                {
                    int i = uRep[u]; var w = bw[i]; Vector3 v = bindV[i];
                    Vector3 p = boneM[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0;
                    if (w.weight1 > 0f) p += boneM[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1;
                    if (w.weight2 > 0f) p += boneM[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2;
                    if (w.weight3 > 0f) p += boneM[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                    anchor[u] = p;
                }
            }
            else for (int u = 0; u < nU; u++) { int i = uRep[u]; anchor[u] = bones[vBone[i]].TransformPoint(vLocal[i]); }
        }

        public void Snap()
        {
            if (!ready) Init();
            ComputeAnchors();
            for (int u = 0; u < nU; u++) pos[u] = prev[u] = anchor[u];
            Write();
        }

        void LateUpdate() { if (Application.isPlaying) Tick(Mathf.Min(Time.deltaTime, 1f / 30f)); }

        public void Tick(float dt)
        {
            if (!ready) Init();
            if (dt <= 0f) return;
            var mw = MeadowWorld.Instance;
            Vector3 windF = Vector3.zero; float tt = 0f;
            if (mw)
            {
                var wd = mw.windDir.normalized; tt = mw.Time;
                windF = new Vector3(wd.x, 0f, wd.y) * (mw.windStrength * (0.8f + 2.6f * mw.Gust)) * 2.0f * wind;
            }
            if (mw) { var wd2 = mw.windDir.normalized; windDirX = wd2.x; windDirZ = wd2.y; }
            ComputeAnchors();
            for (int u = 0; u < nU; u++) if (uFree[u] < 0.02f) pos[u] = prev[u] = anchor[u];
            for (int c = 0; c < cA.Length; c++) cL[c] = Vector3.Distance(anchor[cA[c]], anchor[cB[c]]);   // rest lengths follow the skinned shape
            float h = dt / substeps;
            for (int s = 0; s < substeps; s++)
            {
                Vector3 g = Vector3.down * gravity * h * h;
                foreach (int u in freeIdx)
                {
                    float f = uFree[u];
                    Vector3 p = pos[u];
                    Vector3 vel = (p - prev[u]) * (1f - damping);
                    prev[u] = p;
                    Vector3 an = anchor[u];                     // spatially smooth flutter (a travelling wave over the cloth, not per-particle noise)
                    float flutter = Mathf.Sin(tt * 2.2f - (an.x * windDirX + an.z * windDirZ) * 3.1f + an.y * 2.3f) * 0.35f;
                    p += vel + g + windF * (f * (1f + flutter)) * h * h;
                    p += (anchor[u] - p) * (shapeK * (1.15f - f));        // the sculpted folds are the cloth's memory
                    pos[u] = p;
                }
                for (int it = 0; it < iterations; it++)
                {
                    for (int c = 0; c < cA.Length; c++)
                    {
                        int a = cA[c], b = cB[c];
                        float wa = uFree[a] < 0.02f ? 0f : 1f, wb = uFree[b] < 0.02f ? 0f : 1f;
                        float ws = wa + wb;
                        Vector3 d = pos[b] - pos[a]; float len = d.magnitude; if (len < 1e-6f) continue;
                        Vector3 corr = d * ((len - cL[c]) / (len * ws));
                        pos[a] += corr * wa; pos[b] -= corr * wb;
                    }
                    foreach (int u in freeIdx)
                    {
                        float f = uFree[u];
                        Vector3 d = pos[u] - anchor[u]; float lim = f * maxDist + 0.01f;
                        if (d.sqrMagnitude > lim * lim) pos[u] = anchor[u] + d.normalized * lim;
                        for (int k = 0; k < capA.Length; k++)
                        {
                            Vector3 a = capA[k].position, b = capB[k].position, ab = b - a;
                            float t = Mathf.Clamp01(Vector3.Dot(pos[u] - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                            Vector3 q = a + ab * t, dq = pos[u] - q; float r = capR[k] + thickness;
                            if (dq.sqrMagnitude < r * r) pos[u] = q + (dq.sqrMagnitude > 1e-8f ? dq.normalized : Vector3.forward) * r;
                        }
                        if (useGround)
                        {
                            float gy = MeadowWorld.Ground(pos[u].x, pos[u].z) + 0.02f;
                            if (pos[u].y < gy) { pos[u].y = gy; prev[u] = Vector3.Lerp(prev[u], pos[u], 0.6f); }
                        }
                    }
                }
            }
            Write();
        }

        void Write()
        {
            var wl = transform.worldToLocalMatrix;
            for (int u = 0; u < nU; u++) uN[u] = Vector3.zero;
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = vU[tris[t]], b = vU[tris[t + 1]], c = vU[tris[t + 2]];
                Vector3 n = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
                uN[a] += n; uN[b] += n; uN[c] += n;
            }
            for (int i = 0; i < nV; i++)
            {
                int u = vU[i];
                outV[i] = wl.MultiplyPoint3x4(pos[u]);
                outN[i] = wl.MultiplyVector(uN[u]).normalized;
            }
            mesh.vertices = outV; mesh.normals = outN; mesh.RecalculateBounds();
        }
    }
}
