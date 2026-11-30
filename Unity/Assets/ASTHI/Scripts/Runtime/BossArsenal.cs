using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// The warrior's two hands in the boss fight.
    /// LEFT hand: the longbow. Hold the left trigger to raise it; hold the right trigger to draw (power grows with time, ~1.25 s to full);
    /// the left hand points the arrow (pull the right hand back for a true archer's line). At full draw time slows (focus).
    /// RIGHT hand: the Ember Blade. Meet a frost lance or a lunging head with it to block; meet it with a SWING (a perfect parry) to
    /// throw the lance back and bank an ember. Embers ride the next arrow: each one makes it hit harder; three make it a sunfire arrow.
    /// While drawing, the right hand holds the string and the blade rests on the back; it returns as soon as the arrow flies.
    public class BossArsenal : MonoBehaviour
    {
        public Transform leftHand, rightHand;
        public Transform bow, sword, nocked, arrowProto, emberCore;
        public LineRenderer bowString;
        public Renderer[] bladeR;
        public Material trailMat, emberTrailMat;
        public BossSerpent serpent;
        public float drawTime = 1.25f, gravityScale = 0.55f;
        public bool enabledInput = true;

        // state (read by the director)
        public float Raise { get; private set; }          // 0 lowered .. 1 raised
        public float Draw { get; private set; }           // 0 .. 1
        public bool Drawing { get; private set; }
        public int embers;
        public float flare;                                 // brief extra ember glow (parry, kill)
        public float Focus { get; private set; }          // 0..1 bullet-time from a full draw
        public float TipSpeed { get; private set; }
        public Vector3 TipVel { get; private set; }
        public Vector3 Aim { get; private set; } = Vector3.forward;
        public bool SwordOut => swordShown > 0.5f;
        public Vector3 BladeBase => sword.TransformPoint(new Vector3(0, 0.18f, 0));
        public Vector3 BladeTip => sword.TransformPoint(new Vector3(0, 1.11f, 0));
        public Vector3 BladeMid => sword.TransformPoint(new Vector3(0, 0.7f, 0));

        public System.Action<Arrow, int> OnEye;                       // eye 0 = left, 1 = right
        public System.Action<Arrow, Vector3, bool> OnBody;            // point, head?
        public System.Action<Arrow, Vector3> OnWater;
        public System.Action<Arrow> OnRelease;

        public class Arrow
        {
            public Transform t; public Vector3 pos, vel; public int ember; public float life; public bool stuck, dead;
            public LineRenderer trail; public readonly List<Vector3> hist = new List<Vector3>();
            public Transform stuckTo; public Vector3 stuckLocal; public Quaternion stuckRot;
        }
        public readonly List<Arrow> arrows = new List<Arrow>();

        static readonly Vector3 TipU = new Vector3(0, 0.7979f, -0.0388f), TipL = new Vector3(0, -0.7979f, -0.0388f);
        Vector3 tipPrev; bool tipInit; float swingCd, focusLeft, swordShown = 1f, drawSoundCd, sheathT;
        bool wasRaised, fullPulsed; MaterialPropertyBlock mpb;

        void Awake() { mpb = new MaterialPropertyBlock(); }

        public void Tick(float dt, float realDt)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            float lt = enabledInput ? AsthiInput.LeftTrigger : 0f, rt = enabledInput ? AsthiInput.RightTrigger : 0f;
            bool raised = lt > 0.45f;
            if (raised && !wasRaised) { AsthiSfx.Play("bx_bow_raise", leftHand.position, 0.7f); AsthiHaptic.Pulse(0.35f, 0.05f, true, false); }
            wasRaised = raised;
            Raise = Mathf.MoveTowards(Raise, raised ? 1f : 0f, realDt / 0.16f);

            // ---- aim: the left hand points; a pulled-back right hand gives the archer's line
            var L = leftHand.position; var R = rightHand.position;
            var pointDir = leftHand.forward;
            var pull = L - R; float pullLen = pull.magnitude;
            float useLine = Drawing ? Mathf.InverseLerp(0.2f, 0.42f, pullLen) : 0f;
            var want = Vector3.Slerp(pointDir, pullLen > 1e-3f ? pull / pullLen : pointDir, useLine).normalized;
            Aim = Vector3.Slerp(Aim, want, 1f - Mathf.Exp(-realDt * 25f)).normalized;

            // ---- draw
            if (Raise > 0.6f && rt > 0.35f)
            {
                if (!Drawing) { Drawing = true; Draw = 0f; fullPulsed = false; focusLeft = 2.2f; AsthiSfx.Play("bx_bow_draw", L, 0.85f); sheathT = 0f; }
                Draw = Mathf.MoveTowards(Draw, 1f, realDt / drawTime);
                AsthiHaptic.Rumble(0.08f + 0.28f * Draw, 0.12f + 0.55f * Draw * Draw);
                if (Draw >= 1f && !fullPulsed) { fullPulsed = true; AsthiHaptic.Pulse(0.9f, 0.05f); }
            }
            else if (Drawing)
            {
                Drawing = false;
                if (Draw > 0.12f && rt <= 0.35f) Release();
                Draw = 0f;
            }
            if (Drawing && Draw >= 1f) focusLeft -= realDt;
            Focus = Mathf.MoveTowards(Focus, Drawing && Draw >= 1f && focusLeft > 0f ? 1f : 0f, realDt / (Focus < 0.5f ? 0.25f : 0.35f));

            // ---- the bow
            var hf = leftHand.forward; hf.y = 0; if (hf.sqrMagnitude < 1e-3f) hf = Vector3.forward; hf.Normalize();
            var lowRot = Quaternion.LookRotation(hf * 0.94f + Vector3.down * 0.34f, Vector3.up * 0.93f + hf * 0.3f + Vector3.Cross(hf, Vector3.up) * 0.12f);
            var upRot = Quaternion.LookRotation(Aim, Vector3.Slerp(Vector3.up, leftHand.up, 0.4f)) * Quaternion.Euler(0, 0, -14f);
            bow.SetPositionAndRotation(L + Vector3.Slerp(leftHand.up * 0.02f, Vector3.up * 0.045f, Raise), Quaternion.Slerp(lowRot, upRot, Raise));
            float show = Mathf.SmoothStep(0f, 1f, Raise * 1.6f);                       // the bow is summoned into the left hand as it rises
            bow.localScale = Vector3.one * Mathf.Max(show, 0.001f); bow.gameObject.SetActive(show > 0.01f);
            if (bowString) bowString.enabled = show > 0.3f;
            var tu = bow.TransformPoint(TipU); var tl = bow.TransformPoint(TipL);
            var restP = bow.position;
            float pullBack = 0.05f + 0.62f * Draw;
            var nockP = Drawing ? restP - bow.forward * pullBack : (tu + tl) * 0.5f;
            if (Drawing && useLine > 0.5f) nockP = Vector3.Lerp(nockP, R, 0.5f);
            if (bowString) { bowString.positionCount = 3; bowString.SetPosition(0, tu); bowString.SetPosition(1, nockP); bowString.SetPosition(2, tl); }
            if (nocked)
            {
                nocked.gameObject.SetActive(Drawing);
                if (Drawing) nocked.SetPositionAndRotation(nockP, Quaternion.LookRotation(restP - nockP + bow.forward * 0.001f, bow.up));
            }

            // ---- the blade: rests on the back while the right hand holds the string
            sheathT += realDt;
            float showWant = Drawing ? 0f : (sheathT > 0.22f ? 1f : 0f);
            if (showWant > 0.5f && swordShown < 0.5f) AsthiSfx.Play("bx_sword_draw", R, 0.55f);
            swordShown = Mathf.MoveTowards(swordShown, showWant, realDt / 0.12f);
            sword.gameObject.SetActive(swordShown > 0.02f);
            sword.SetPositionAndRotation(R, rightHand.rotation * Quaternion.Euler(75f, 0f, 0f));
            sword.localScale = Vector3.one * Mathf.SmoothStep(0.3f, 1f, swordShown);
            var tip = BladeTip;
            if (!tipInit) { tipPrev = tip; tipInit = true; }
            TipVel = realDt > 0 ? (tip - tipPrev) / realDt : Vector3.zero; TipSpeed = TipVel.magnitude; tipPrev = tip;
            swingCd -= realDt;
            if (SwordOut && TipSpeed > 4.2f && swingCd <= 0f) { swingCd = 0.35f; AsthiSfx.Play("bx_swing_" + Random.Range(1, 4), tip, Mathf.Clamp01(TipSpeed / 9f) * 0.8f, Random.Range(0.95f, 1.08f)); }
            flare = Mathf.MoveTowards(flare, 0f, realDt * 1.6f);
            float ember = embers + flare;
            foreach (var r in bladeR) { if (!r) continue; r.GetPropertyBlock(mpb); mpb.SetFloat("_Ember", ember); r.SetPropertyBlock(mpb); }
            if (emberCore) { emberCore.gameObject.SetActive(embers > 0 && Drawing); }

            // ---- arrows in flight
            for (int i = arrows.Count - 1; i >= 0; i--) StepArrow(arrows[i], dt);
        }

        void Release()
        {
            float p = Draw;
            var a = new Arrow { ember = embers };
            var go = Instantiate(arrowProto.gameObject, arrowProto.parent);
            go.SetActive(true); a.t = go.transform;
            a.pos = bow.position + bow.forward * 0.15f;
            a.vel = bow.forward * Mathf.Lerp(16f, 82f, Mathf.Pow(p, 0.8f));
            a.t.SetPositionAndRotation(a.pos, Quaternion.LookRotation(a.vel));
            var tr = new GameObject("ArrowTrail").AddComponent<LineRenderer>();
            tr.transform.SetParent(arrowProto.parent, false);
            tr.sharedMaterial = a.ember > 0 ? emberTrailMat : trailMat; tr.useWorldSpace = true; tr.textureMode = LineTextureMode.Stretch;
            tr.widthCurve = AnimationCurve.Linear(0, a.ember > 0 ? 0.09f + 0.05f * a.ember : 0.05f, 1, 0.01f);
            tr.numCapVertices = 2; tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; tr.receiveShadows = false;
            tr.colorGradient = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, alphaKeys = new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) } };
            a.trail = tr;
            arrows.Add(a);
            if (a.ember > 0) { AsthiSfx.Play("bx_sword_ember", a.pos, 0.6f + 0.15f * a.ember, 1.15f); embers = 0; }
            AsthiSfx.Play("bx_bow_release", bow.position, 0.95f, Random.Range(0.96f, 1.04f));
            AsthiSfx.Play("bx_arrow_fly", bow.position + bow.forward * 3f, 0.55f + 0.4f * p);
            AsthiHaptic.Pulse(1f, 0.07f, false, true); AsthiHaptic.Pulse(0.7f, 0.09f, true, false);
            OnRelease?.Invoke(a);
        }

        void StepArrow(Arrow a, float dt)
        {
            a.life += dt;
            if (a.stuck)
            {
                if (a.stuckTo) a.t.SetPositionAndRotation(a.stuckTo.TransformPoint(a.stuckLocal), a.stuckTo.rotation * a.stuckRot);
                FadeTrail(a, dt);
                if (a.life > 30f) Kill(a);
                return;
            }
            if (a.dead) { FadeTrail(a, dt); if (a.hist.Count == 0) Kill(a); return; }
            var from = a.pos;
            a.vel += Physics.gravity * gravityScale * dt;
            a.pos += a.vel * dt;
            a.t.SetPositionAndRotation(a.pos, Quaternion.LookRotation(a.vel));
            a.hist.Insert(0, a.pos); if (a.hist.Count > 14) a.hist.RemoveAt(a.hist.Count - 1);
            a.trail.positionCount = a.hist.Count; a.trail.SetPositions(a.hist.ToArray());
            // hits: the eyes (generous spheres), the head, the coils, the water
            if (serpent)
            {
                float eyeR = serpent.headScale * 0.055f;
                if (!serpent.eyeLOut && SegPoint(from, a.pos, serpent.EyeL) < eyeR) { Stick(a, serpent.EyeL); OnEye?.Invoke(a, 0); return; }
                if (!serpent.eyeROut && SegPoint(from, a.pos, serpent.EyeR) < eyeR) { Stick(a, serpent.EyeR); OnEye?.Invoke(a, 1); return; }
                if (SegPoint(from, a.pos, serpent.HeadCenter) < serpent.headScale * 0.17f) { Glance(a); OnBody?.Invoke(a, a.pos, true); return; }
                if (serpent.BodyDistance(a.pos, out var c, out _) < 0.2f) { Glance(a); OnBody?.Invoke(a, a.pos, false); return; }
            }
            if (a.pos.y < 0f) { a.dead = true; a.t.gameObject.SetActive(false); OnWater?.Invoke(a, new Vector3(a.pos.x, 0, a.pos.z)); return; }
            if (a.life > 6f) { a.dead = true; a.t.gameObject.SetActive(false); }
        }

        void Stick(Arrow a, Vector3 p)
        {
            a.stuck = true; a.stuckTo = serpent.head; a.pos = p - a.vel.normalized * 0.35f;
            a.stuckLocal = serpent.head.InverseTransformPoint(a.pos); a.stuckRot = Quaternion.Inverse(serpent.head.rotation) * Quaternion.LookRotation(a.vel);
            a.t.localScale = Vector3.one * 2.2f;           // read at that distance
        }
        void Glance(Arrow a) { a.dead = true; a.t.gameObject.SetActive(false); }

        void FadeTrail(Arrow a, float dt)
        {
            if (a.hist.Count > 0) a.hist.RemoveAt(a.hist.Count - 1);
            if (a.hist.Count > 0) a.hist.RemoveAt(a.hist.Count - 1);
            a.trail.positionCount = a.hist.Count; if (a.hist.Count > 0) a.trail.SetPositions(a.hist.ToArray());
        }

        void Kill(Arrow a)
        {
            if (a.t) Destroy(a.t.gameObject);
            if (a.trail) Destroy(a.trail.gameObject);
            arrows.Remove(a);
        }

        public void ClearArrows() { for (int i = arrows.Count - 1; i >= 0; i--) Kill(arrows[i]); }

        /// Does the blade meet something moving from a to b (radius r)? speed = the blade tip's speed at that moment.
        public bool BladeMeets(Vector3 a, Vector3 b, float r)
        {
            if (!SwordOut) return false;
            return SegSeg(BladeBase, BladeTip, a, b) < r;
        }

        public static float SegPoint(Vector3 a, Vector3 b, Vector3 p)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
            return Vector3.Distance(a + ab * t, p);
        }

        public static float SegSeg(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-8f && e <= 1e-8f) return r.magnitude;
            if (a <= 1e-8f) { s = 0; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-8f) { t = 0; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), den = a * e - b * b;
                    s = den != 0 ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0) { t = 0; s = Mathf.Clamp01(-c / a); } else if (t > 1) { t = 1; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
        }
    }
}
