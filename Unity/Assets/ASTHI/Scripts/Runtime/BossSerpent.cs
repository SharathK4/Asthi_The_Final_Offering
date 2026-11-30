using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// Vritra: a colossal frost serpent-dragon. The head (Hunyuan3D bust; pivot at the neck base, +Z forward, +Y up) is steered by the
    /// director; the 160 m body follows the trail the head leaves (true snake motion) and is rebuilt every frame as a scaled tube with
    /// dorsal horn-fins, a frost mane down the neck and two long verlet whiskers. The neck hangs from the head like a swan's and curves
    /// down into the coils. Where the coils break the lake, ripples spread. The eyes are glow points that can be shot out.
    public class BossSerpent : MonoBehaviour
    {
        public Transform head; public float headScale = 14f;
        public Vector3 snoutLocal = new Vector3(0f, 0.33f, 0.35f), mouthLocal = new Vector3(0f, 0.27f, 0.3f);
        public Vector3 eyeLocalL = new Vector3(0.068f, 0.42f, 0.236f), eyeLocalR = new Vector3(-0.068f, 0.42f, 0.236f);
        public Renderer eyeL, eyeR, woundL, woundR, mouthGlow;
        public MeshFilter body, mane, whiskers, wings;
        public float wingSpan = 26f, flapSpeed = 0.55f, flapAmp = 0.5f, wingSpread = 1f, wingBeat;   // wingBeat: a one-shot downbeat 0..1 (the gust attack)
        public float WingFlap { get; private set; }
        float flapPh; Mesh gm;
        public Renderer bodyR, headR, maneR;
        public float length = 230f, spacing = 1f, maxRadius = 2.7f, neckRadius = 1.7f, neckLen = 13f, neckDrop = 6f;
        public float humpAmp = 1.2f, humpLen = 46f, humpSpeed = 6f;            // vertical swimming wave along the coils
        public int segs = 22;
        public bool eyeLOut, eyeROut;
        public float eyeGlow = 1f, hurt, mouth;

        public enum Mode { Circle, Glide, Lunge, Sink, Hold }
        public Mode mode = Mode.Circle;
        public float circleR = 30f, circleY = 5f, circleSpeed = 0.2f, circleAmp = 6f; float ang = Mathf.PI;
        Vector3 glideTo, lookAt; float glideTime = 2f, lungeSpeed = 30f;
        public Vector3 HeadPos { get; private set; }
        public Vector3 Forward { get; private set; } = Vector3.forward;
        public float Speed { get; private set; }
        public float Angle => ang;
        Vector3 vel;

        readonly List<Vector3> trail = new List<Vector3>(); readonly List<float> cum = new List<float>();
        Vector3[] ringC, ringT;
        Mesh bm, mm, wm;
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> col = new List<Color>(); readonly List<Vector4> tan = new List<Vector4>(); readonly List<int> tri = new List<int>();
        Vector3[] wPos, wPrev; const int WN = 16; const float WLen = 9f;
        float rippleT; int rippleIdx; readonly Vector4[] ripples = new Vector4[6];
        float clock; MaterialPropertyBlock mpb;
        static readonly float[] ManeU = { 0.122f, 0.254f, 0.39f, 0.537f, 0.679f, 0.80f, 0.923f };

        public int Rings => Mathf.CeilToInt(length / spacing);
        public float Radius(float s)
        {
            float t = s / length;
            float r = Mathf.Lerp(neckRadius, maxRadius, Mathf.SmoothStep(0, 1, s / (neckLen + 22f)));
            r *= Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0f, 1f, s / 3.5f));                // swells out of the head's own neck (inside the bust)
            if (t > 0.45f) r *= Mathf.Pow(Mathf.Clamp01(1f - (t - 0.45f) / 0.55f), 0.8f);
            return Mathf.Max(0.12f, r);
        }
        float Clock => MeadowWorld.Instance ? MeadowWorld.Instance.Time : clock;

        public void Init(Vector3 start, Vector3 fwd)
        {
            HeadPos = start; Forward = fwd.normalized; vel = Vector3.zero;
            ringC = new Vector3[Rings + 1]; ringT = new Vector3[Rings + 1];
            wPos = new Vector3[WN * 2]; wPrev = new Vector3[WN * 2];
            mpb = new MaterialPropertyBlock();
            if (bm == null) { bm = new Mesh { name = "SerpentBody" }; bm.MarkDynamic(); bm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; }
            if (mm == null) { mm = new Mesh { name = "SerpentMane" }; mm.MarkDynamic(); }
            if (wm == null) { wm = new Mesh { name = "SerpentWhiskers" }; wm.MarkDynamic(); }
            body.sharedMesh = bm; mane.sharedMesh = mm; whiskers.sharedMesh = wm;
            if (wings) { if (gm == null) { gm = new Mesh { name = "SerpentWings" }; gm.MarkDynamic(); } wings.sharedMesh = gm; }
            PlaceHead();
            trail.Clear();
            var lead = head.position + Vector3.down * neckDrop;
            for (float s = 0; s <= length + 20f; s += 0.5f) trail.Add(lead - Forward * s + Vector3.down * Mathf.Min(s * 0.25f, 14f));
            for (int i = 0; i < wPos.Length; i++) wPos[i] = wPrev[i] = head.TransformPoint(snoutLocal);
            Build();
        }

        /// Lay the body along a given path (first point = just below the head).
        public void SeedTrail(List<Vector3> pts) { trail.Clear(); trail.Add(head.position + Vector3.down * neckDrop); trail.AddRange(pts); Build(); }

        public void Circle(float r, float y, float speed, float amp) { mode = Mode.Circle; circleR = r; circleY = y; circleSpeed = speed; circleAmp = amp; ang = Mathf.Atan2(HeadPos.x, HeadPos.z); }
        public void Glide(Vector3 to, Vector3 look, float time) { mode = Mode.Glide; glideTo = to; lookAt = look; glideTime = Mathf.Max(0.2f, time); }
        public void Lunge(Vector3 to, Vector3 look, float speed = 30f) { mode = Mode.Lunge; glideTo = to; lookAt = look; lungeSpeed = speed; }
        public void Hold(Vector3 look) { mode = Mode.Hold; lookAt = look; glideTo = HeadPos; }
        public void Sink() { mode = Mode.Sink; }

        public Transform aHead, aEye, aMouth, aSnout;     // the painted dragon's anchors (the fight aims at the painting)
        public Vector3 Snout => aSnout ? aSnout.position : head.TransformPoint(snoutLocal);
        public Vector3 Mouth => aMouth ? aMouth.position : head.TransformPoint(mouthLocal);
        public Vector3 EyeL => aEye ? aEye.position : head.TransformPoint(eyeLocalL);
        public Vector3 EyeR => aEye ? aEye.position + Vector3.up * 0.02f : head.TransformPoint(eyeLocalR);
        public Vector3 HeadCenter => aHead ? aHead.position : head.TransformPoint(new Vector3(0, 0.36f, 0.12f));
        public Vector3 RingCenter(int i) => ringC[Mathf.Clamp(i, 0, ringC.Length - 1)];
        public bool Arrived => (HeadPos - glideTo).sqrMagnitude < 0.25f;

        public void Tick(float dt, Vector3 player)
        {
            if (trail.Count == 0 || dt <= 0f) return;
            clock += dt;
            flapPh += dt * Mathf.PI * 2f * flapSpeed * (mode == Mode.Glide ? 1.3f : mode == Mode.Hold ? 0.7f : 1f);
            wingBeat = Mathf.MoveTowards(wingBeat, 0f, dt * 0.9f);
            Vector3 target = HeadPos;
            switch (mode)
            {
                case Mode.Circle:
                    ang += circleSpeed * dt;
                    float y = circleY + Mathf.Sin(ang * 2.3f + 0.7f) * circleAmp;
                    target = new Vector3(Mathf.Sin(ang) * circleR, y, Mathf.Cos(ang) * circleR);
                    break;
                case Mode.Glide: case Mode.Lunge: target = glideTo; break;
                case Mode.Hold: target = glideTo + new Vector3(Mathf.Sin(clock * 0.9f) * 0.35f, Mathf.Sin(clock * 0.6f) * 0.5f, 0f); break;
                case Mode.Sink: target = HeadPos + (Vector3.down * 3.2f + Forward * 2.5f) * dt; break;
            }
            Vector3 prev = HeadPos;
            if (mode == Mode.Lunge) HeadPos = Vector3.MoveTowards(HeadPos, target, lungeSpeed * dt);
            else if (mode == Mode.Sink) HeadPos = target;
            else HeadPos = Vector3.SmoothDamp(HeadPos, target, ref vel, mode == Mode.Glide ? glideTime * 0.35f : mode == Mode.Hold ? 0.8f : 0.7f, 45f, dt);
            Vector3 d = HeadPos - prev; Speed = d.magnitude / dt;
            Vector3 want = (mode == Mode.Glide || mode == Mode.Lunge || mode == Mode.Hold) ? (lookAt - HeadPos) : (d.sqrMagnitude > 1e-7f ? d : Forward);
            if (mode == Mode.Sink) want = Forward + Vector3.down * 0.6f;
            if (want.sqrMagnitude > 1e-6f) Forward = Vector3.Slerp(Forward, want.normalized, 1f - Mathf.Exp(-dt * (mode == Mode.Lunge ? 9f : 2.6f)));
            PlaceHead();
            // the trail: a point hanging below the head drags the body through the same path
            var lead = head.position + Vector3.down * neckDrop;
            if ((lead - trail[0]).sqrMagnitude > 0.09f) trail.Insert(0, lead); else trail[0] = lead;
            float total = 0; int keep = trail.Count;
            for (int i = 1; i < trail.Count; i++) { total += Vector3.Distance(trail[i - 1], trail[i]); if (total > length + 12f) { keep = i + 1; break; } }
            if (keep < trail.Count) trail.RemoveRange(keep, trail.Count - keep);
            if (mode == Mode.Sink) for (int i = 1; i < trail.Count; i++) { var tp = trail[i]; tp.y -= (2.2f + i * 0.004f) * dt; trail[i] = tp; }   // the whole body goes down
            Whiskers(dt);
            Build();
            Ripples(dt);
            foreach (var r in new[] { bodyR, headR }) { if (!r) continue; r.GetPropertyBlock(mpb); mpb.SetFloat("_Hurt", hurt); r.SetPropertyBlock(mpb); }
            hurt = Mathf.MoveTowards(hurt, 0f, dt * 1.2f);
            float pulse = 0.85f + 0.15f * Mathf.Sin(clock * 5f);
            Eye(eyeL, EyeL, !eyeLOut, eyeGlow * pulse); Eye(eyeR, EyeR, !eyeROut, eyeGlow * pulse);
            Eye(woundL, EyeL, eyeLOut, 0.5f + 0.2f * Mathf.Sin(clock * 3f)); Eye(woundR, EyeR, eyeROut, 0.5f + 0.2f * Mathf.Sin(clock * 3f + 1f));
            if (mouthGlow) { mouthGlow.enabled = mouth > 0.01f; mouthGlow.transform.position = Mouth + head.forward * 0.6f; mouthGlow.GetPropertyBlock(mpb); mpb.SetFloat("_Intensity", mouth * 2.2f); mouthGlow.SetPropertyBlock(mpb); }
        }

        void Eye(Renderer r, Vector3 p, bool on, float k)
        {
            if (!r) return;
            r.enabled = on; if (!on) return;
            r.transform.position = p + head.forward * 0.15f * headScale * 0.07f;
            r.GetPropertyBlock(mpb); mpb.SetFloat("_Intensity", k); r.SetPropertyBlock(mpb);
        }

        void PlaceHead()
        {
            var f = Forward; var flat = new Vector3(f.x, 0, f.z);
            if (flat.sqrMagnitude < 1e-4f) flat = head ? new Vector3(head.forward.x, 0, head.forward.z) : Vector3.forward;
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            // the head pitches with the motion (half of it) and stays upright
            var look = Vector3.Slerp(flat.normalized, f, 0.5f);
            head.SetPositionAndRotation(HeadPos, Quaternion.LookRotation(look, Vector3.up));
            head.localScale = Vector3.one * headScale;
        }

        void Build()
        {
            int R = Rings;
            cum.Clear(); cum.Add(0);
            for (int i = 1; i < trail.Count; i++) cum.Add(cum[i - 1] + Vector3.Distance(trail[i - 1], trail[i]));
            int ti = 1;
            Vector3 Sample(float s, out Vector3 t)
            {
                while (ti < trail.Count - 1 && cum[ti] < s) ti++;
                while (ti > 1 && cum[ti - 1] > s) ti--;
                float l = cum[ti] - cum[ti - 1]; float f = Mathf.Clamp01((s - cum[ti - 1]) / Mathf.Max(l, 1e-4f));
                var tt = trail[ti - 1] - trail[ti]; t = tt.sqrMagnitude > 1e-8f ? tt.normalized : Forward;
                var p = Vector3.Lerp(trail[ti - 1], trail[ti], f);
                if (s > cum[cum.Count - 1]) p -= t * (s - cum[cum.Count - 1]);
                return p;
            }
            // the neck: a cubic from the head's neck base, hanging down, into the trail
            const float Lt = 4f;
            var P0 = head.TransformPoint(new Vector3(0f, 0.2f, -0.05f)); var nd = head.TransformDirection(new Vector3(0, -1f, -0.22f)).normalized;
            var P3 = Sample(Lt, out var T3);
            var P1 = P0 + nd * neckLen * 0.42f; var P2 = P3 + T3 * neckLen * 0.38f;
            for (int r = 0; r <= R; r++)
            {
                float s = r * spacing;
                if (s < neckLen)
                {
                    float u = s / neckLen, iu = 1 - u;
                    ringC[r] = iu * iu * iu * P0 + 3 * iu * iu * u * P1 + 3 * iu * u * u * P2 + u * u * u * P3;
                    var dd = 3 * iu * iu * (P1 - P0) + 6 * iu * u * (P2 - P1) + 3 * u * u * (P3 - P2);
                    ringT[r] = dd.sqrMagnitude > 1e-6f ? -dd.normalized : -nd;      // tangent points toward the head
                }
                else ringC[r] = Sample(Lt + s - neckLen, out ringT[r]);
                float hk = Mathf.SmoothStep(0f, 1f, (s - neckLen) / 18f) * (1f - Mathf.SmoothStep(0.7f, 1f, s / length) * 0.6f);
                if (hk > 0f)
                {
                    float ph = (s / humpLen - clock * humpSpeed / humpLen) * Mathf.PI * 2f;
                    ringC[r].y += Mathf.Sin(ph) * humpAmp * hk - humpAmp * 0.35f * hk;
                    var tt = ringT[r]; tt.y -= Mathf.Cos(ph) * humpAmp * hk * Mathf.PI * 2f / humpLen; ringT[r] = tt.normalized;
                }
            }
            v.Clear(); n.Clear(); uv.Clear(); col.Clear(); tan.Clear(); tri.Clear();
            Vector3 prevSide = Vector3.right;
            for (int r = 0; r <= R; r++)
            {
                float s = r * spacing, rad = Radius(s);
                var T = ringT[r]; var side = Vector3.Cross(Vector3.up, T);
                side = side.sqrMagnitude < 1e-3f ? prevSide : side.normalized; prevSide = side;
                var up = Vector3.Cross(T, side).normalized;
                for (int k = 0; k <= segs; k++)
                {
                    float a = k / (float)segs * Mathf.PI * 2f - Mathf.PI * 0.5f;      // seam on the belly
                    float cx = Mathf.Cos(a), cy = Mathf.Sin(a);
                    float bulge = 1f + 0.05f * Mathf.Sin(s * 0.9f + 1.3f) + 0.03f * Mathf.Sin(s * 2.3f);
                    float ridge = Mathf.Pow(Mathf.Max(cy, 0f), 10f) * 0.16f;                        // a spine ridge breaks the pipe silhouette
                    var nrm = (side * cx + up * (cy + ridge * 2f)).normalized;
                    var p = ringC[r] + side * (cx * rad * bulge) + up * (cy * rad * (cy < 0f ? 0.8f : 0.92f) * bulge + rad * ridge);
                    v.Add(p); n.Add(nrm); uv.Add(new Vector2(k / (float)segs, s));
                    col.Add(new Color(Mathf.Clamp01(-cy * 1.7f - 0.25f), 0, 0, 1));
                    var tg = Vector3.Cross(nrm, T).normalized; tan.Add(new Vector4(tg.x, tg.y, tg.z, 1));
                }
            }
            int W = segs + 1;
            for (int r = 0; r < R; r++)
                for (int k = 0; k < segs; k++)
                {
                    int a = r * W + k;
                    tri.Add(a); tri.Add(a + W); tri.Add(a + 1); tri.Add(a + 1); tri.Add(a + W); tri.Add(a + W + 1);
                }
            // dorsal horn-fins along the spine: tallest behind the neck, shrinking toward the tail
            for (int r = (int)(neckLen * 0.5f); r < R - 6; r += 2)
            {
                float s = r * spacing, rad = Radius(s), h = rad * (0.75f + 0.25f * Mathf.Sin(r * 1.7f)) * (1f - s / length * 0.7f);
                var T = ringT[r]; var side = Vector3.Cross(Vector3.up, T); if (side.sqrMagnitude < 1e-3f) continue; side.Normalize();
                var up = Vector3.Cross(T, side).normalized;
                var b0 = ringC[r] + up * rad * 1.0f + T * rad * 0.16f; var b1 = ringC[r] + up * rad * 1.0f - T * rad * 0.3f; var tip = ringC[r] + up * (rad * 1.0f + h) - T * rad * 0.75f;
                int i0 = v.Count;
                foreach (var (p, nn) in new[] { (b0, side), (b1, side), (tip, side), (b0, -side), (b1, -side), (tip, -side) })
                { v.Add(p); n.Add(nn); uv.Add(new Vector2(0.5f, s)); col.Add(new Color(0, 1, 0, 1)); tan.Add(new Vector4(T.x, T.y, T.z, 1)); }
                tri.AddRange(new[] { i0, i0 + 1, i0 + 2, i0 + 3, i0 + 5, i0 + 4 });
            }
            bm.Clear(); bm.SetVertices(v); bm.SetNormals(n); bm.SetUVs(0, uv); bm.SetColors(col); bm.SetTangents(tan);
            bm.SetTriangles(tri, 0, false);
            bm.bounds = new Bounds(Vector3.zero, Vector3.one * 600f);
            BuildMane();
            BuildWings();
        }

        /// Two bat wings on the shoulders: arm, wrist and four fingers, a scalloped tattered membrane between them (double sided).
        void BuildWings()
        {
            if (!wings || gm == null) return;
            int sr = Mathf.Clamp((int)(neckLen + 9f), 2, ringC.Length - 2);
            var C = ringC[sr]; var T = ringT[sr]; var side = Vector3.Cross(Vector3.up, T); if (side.sqrMagnitude < 1e-3f) side = head.right; side.Normalize();
            var up = Vector3.Cross(T, side).normalized; float rad = Radius(sr * spacing);
            float flap = Mathf.Sin(flapPh) * flapAmp - wingBeat * 1.1f;                       // + up, - down
            WingFlap = flap;
            v.Clear(); n.Clear(); uv.Clear(); col.Clear(); tan.Clear(); tri.Clear();
            for (int w = 0; w < 2; w++)
            {
                float sd = w == 0 ? 1f : -1f;
                var S = C + up * rad * 0.55f + side * sd * rad * 0.7f;
                // the arm swings about the body axis; spread folds it back along the body
                var armDir = (side * sd * Mathf.Cos(flap) + up * Mathf.Sin(flap) * 1.0f) * wingSpread + (-T * 0.45f + up * 0.25f) * (1f - wingSpread);
                armDir = (armDir + up * 0.35f - T * 0.15f).normalized;
                var E = S + armDir * wingSpan * 0.38f;                                       // the wrist
                var fingers = new Vector3[4];
                for (int f = 0; f < 4; f++)
                {
                    float k = f / 3f;
                    var fd = (armDir * (1f - k * 0.55f) + (-T) * (0.35f + k * 0.9f) + (-up) * (0.15f + k * 0.35f) * wingSpread).normalized;
                    fingers[f] = E + fd * wingSpan * (0.62f - k * 0.18f);
                }
                var Bk = C - T * wingSpan * 0.42f + up * rad * 0.4f + side * sd * rad * 0.5f;      // the membrane joins the flank behind
                // membrane polygon: S -> E -> f0 -> (scallop) -> f1 -> ... -> f3 -> (scallop) -> Bk
                var poly = new System.Collections.Generic.List<Vector3> { S, E, fingers[0] };
                for (int f = 0; f < 3; f++) { var mid = Vector3.Lerp(fingers[f], fingers[f + 1], 0.5f); poly.Add(Vector3.Lerp(mid, E, 0.22f + 0.06f * Mathf.Sin(f * 2.3f + w))); poly.Add(fingers[f + 1]); }
                poly.Add(Vector3.Lerp(Vector3.Lerp(fingers[3], Bk, 0.5f), E, 0.18f)); poly.Add(Bk);
                var nrm = Vector3.Cross(poly[2] - poly[1], poly[poly.Count - 1] - poly[1]).normalized * sd;
                int b0 = v.Count;
                for (int k2 = 0; k2 < poly.Count; k2++) { v.Add(poly[k2]); n.Add(nrm); uv.Add(new Vector2(k2 / (float)poly.Count, 0.5f)); col.Add(Color.black); tan.Add(new Vector4(T.x, T.y, T.z, 1)); }
                for (int k2 = 2; k2 < poly.Count; k2++) { tri.Add(b0 + 1); tri.Add(b0 + k2 - 1); tri.Add(b0 + k2); }
                tri.Add(b0 + 1); tri.Add(b0 + poly.Count - 1); tri.Add(b0);
                int b1 = v.Count;                                                              // the far side
                for (int k2 = 0; k2 < poly.Count; k2++) { v.Add(poly[k2]); n.Add(-nrm); uv.Add(new Vector2(k2 / (float)poly.Count, 0.5f)); col.Add(Color.black); tan.Add(new Vector4(T.x, T.y, T.z, 1)); }
                for (int k2 = 2; k2 < poly.Count; k2++) { tri.Add(b1 + 1); tri.Add(b1 + k2); tri.Add(b1 + k2 - 1); }
                tri.Add(b1 + 1); tri.Add(b1); tri.Add(b1 + poly.Count - 1);
                // bones: thin dark struts along the arm and fingers
                void Strut(Vector3 a, Vector3 c, float wdt)
                {
                    var dir = (c - a); var ax = Vector3.Cross(dir, nrm).normalized * wdt; int q = v.Count;
                    foreach (var pp in new[] { a - ax, a + ax, c + ax * 0.3f, c - ax * 0.3f }) { v.Add(pp + nrm * 0.05f); n.Add(nrm); uv.Add(new Vector2(0.5f, 0.5f)); col.Add(Color.black); tan.Add(new Vector4(T.x, T.y, T.z, 1)); }
                    tri.AddRange(new[] { q, q + 2, q + 1, q, q + 3, q + 2, q, q + 1, q + 2, q, q + 2, q + 3 });
                }
                Strut(S, E, rad * 0.22f); foreach (var fp in fingers) Strut(E, fp, rad * 0.08f);
            }
            gm.Clear(); gm.SetVertices(v); gm.SetNormals(n); gm.SetUVs(0, uv); gm.SetColors(col); gm.SetTangents(tan); gm.SetTriangles(tri, 0, false);
            gm.bounds = new Bounds(Vector3.zero, Vector3.one * 600f);
        }

        void BuildMane()
        {
            v.Clear(); n.Clear(); uv.Clear(); col.Clear(); tri.Clear();
            int nr = (int)(neckLen + 14f);
            for (int r = 1; r < nr; r++)
                for (int sdx = -1; sdx <= 1; sdx += 2)
                {
                    float s = r * spacing, rad = Radius(s);
                    var c = ringC[Mathf.Min(r, ringC.Length - 1)]; var T = ringT[Mathf.Min(r, ringT.Length - 1)];
                    var side = Vector3.Cross(Vector3.up, T); if (side.sqrMagnitude < 1e-3f) side = head.right; side.Normalize();
                    var up = Vector3.Cross(T, side).normalized;
                    var root = c + up * rad * 0.8f + side * (sdx * rad * 0.32f);
                    float fade = 1f - r / (float)nr;
                    float len = (2.2f + 3.6f * fade) * (0.85f + 0.3f * Mathf.PerlinNoise(r * 0.7f, sdx)), wdt = 1.3f + 1.1f * fade;
                    var dir = (up * 0.35f - T * 0.75f + side * sdx * 0.55f).normalized;
                    var across = Vector3.Cross(dir, up); if (across.sqrMagnitude < 1e-4f) across = side; across = across.normalized * wdt * 0.5f;
                    float cu = ManeU[(r * 3 + (sdx > 0 ? 2 : 0)) % ManeU.Length];
                    int i0 = v.Count;
                    v.Add(root - across); v.Add(root + across); v.Add(root + dir * len + across * 0.8f); v.Add(root + dir * len - across * 0.8f);
                    var nrm = (up + side * sdx * 0.5f).normalized;
                    for (int q = 0; q < 4; q++) { n.Add(nrm); col.Add(new Color(1, (r * 0.37f + sdx * 0.2f) % 1f, 0, Mathf.Clamp01(fade * 3f))); }
                    uv.Add(new Vector2(cu - 0.06f, 0.93f)); uv.Add(new Vector2(cu + 0.06f, 0.93f)); uv.Add(new Vector2(cu + 0.06f, 0.05f)); uv.Add(new Vector2(cu - 0.06f, 0.05f));
                    tri.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                }
            mm.Clear(); mm.SetVertices(v); mm.SetNormals(n); mm.SetUVs(0, uv); mm.SetColors(col); mm.SetTriangles(tri, 0, false);
            mm.bounds = new Bounds(Vector3.zero, Vector3.one * 600f);
        }

        void Whiskers(float dt)
        {
            float seg = WLen / (WN - 1);
            float h = Mathf.Min(dt, 1f / 30f);
            for (int w = 0; w < 2; w++)
            {
                int o = w * WN; float sd = w == 0 ? 1f : -1f;
                var root = head.TransformPoint(snoutLocal + new Vector3(0.045f * sd, -0.035f, -0.04f));
                wPos[o] = wPrev[o] = root;
                for (int i = 1; i < WN; i++)
                {
                    var p = wPos[o + i]; var vv = (p - wPrev[o + i]) * 0.93f; wPrev[o + i] = p;
                    float wave = Mathf.Sin(clock * 1.6f + i * 0.42f + w * 1.3f);
                    var force = Vector3.down * 0.5f + head.right * sd * (0.9f + wave * 0.6f) - head.forward * 3.2f + head.up * wave * 0.9f;
                    wPos[o + i] = p + vv + force * h * h * 30f;
                }
                for (int it = 0; it < 4; it++)
                    for (int i = 1; i < WN; i++)
                    {
                        var d = wPos[o + i] - wPos[o + i - 1]; float l = d.magnitude; if (l < 1e-5f) continue;
                        wPos[o + i] = wPos[o + i - 1] + d / l * seg;
                    }
            }
            var cam = Camera.main ? Camera.main.transform.position : HeadPos + Vector3.back * 30f;
            v.Clear(); n.Clear(); uv.Clear(); col.Clear(); tri.Clear();
            for (int w = 0; w < 2; w++)
            {
                int o = w * WN; int b = v.Count;
                for (int i = 0; i < WN; i++)
                {
                    var p = wPos[o + i]; var t = i < WN - 1 ? wPos[o + i + 1] - p : p - wPos[o + i - 1];
                    var side = Vector3.Cross(t, cam - p).normalized * Mathf.Lerp(0.11f, 0.015f, i / (float)(WN - 1));
                    v.Add(p - side); v.Add(p + side); var nrm = (cam - p).normalized; n.Add(nrm); n.Add(nrm);
                    float vv = i / (float)(WN - 1); uv.Add(new Vector2(0.3f, vv)); uv.Add(new Vector2(0.7f, vv)); col.Add(Color.black); col.Add(Color.black);
                    if (i < WN - 1) tri.AddRange(new[] { b + i * 2, b + i * 2 + 2, b + i * 2 + 1, b + i * 2 + 1, b + i * 2 + 2, b + i * 2 + 3 });
                }
            }
            wm.Clear(); wm.SetVertices(v); wm.SetNormals(n); wm.SetUVs(0, uv); wm.SetColors(col); wm.SetTriangles(tri, 0, false);
            wm.bounds = new Bounds(Vector3.zero, Vector3.one * 600f);
        }

        void Ripples(float dt)
        {
            rippleT -= dt;
            if (rippleT <= 0f)
            {
                rippleT = 0.45f;
                int start = Random.Range(1, 12);
                for (int r = start; r < ringC.Length; r += 3)
                    if ((ringC[r - 1].y - 0.2f) * (ringC[r].y - 0.2f) < 0f) { AddRipple(ringC[r]); break; }
            }
            Shader.SetGlobalVectorArray("_BW_Ripple", ripples);
        }

        public void AddRipple(Vector3 p)
        {
            ripples[rippleIdx] = new Vector4(p.x, 0, p.z, Clock);
            rippleIdx = (rippleIdx + 1) % ripples.Length;
            Shader.SetGlobalVectorArray("_BW_Ripple", ripples);
        }

        /// Nearest body ring to p: distance to its surface, the ring centre and index.
        public float BodyDistance(Vector3 p, out Vector3 closest, out int ring)
        {
            float best = 1e9f; closest = HeadPos; ring = 0;
            for (int r = 0; r < ringC.Length; r += 2)
            {
                float d = Vector3.Distance(p, ringC[r]) - Radius(r * spacing);
                if (d < best) { best = d; closest = ringC[r]; ring = r; }
            }
            return best;
        }
    }
}
