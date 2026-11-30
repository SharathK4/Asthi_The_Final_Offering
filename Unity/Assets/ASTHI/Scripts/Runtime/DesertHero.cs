using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// The desert boss fight, played in third person: the warrior himself (cloak in the wind) walks the sand under the player's stick while the
    /// camera rides behind him, locked on the dragon.
    ///   right trigger  — a sword slash; timed as fire arrives, it splits the flames and throws them back (parry window)
    ///   left trigger   — hold to draw the bow (longer = stronger), release to loose an arrow at the dragon's eye
    ///   A / grip       — a diving roll: no wing or fire touches you while you roll
    public class DesertHero : MonoBehaviour
    {
        public BossWarrior w; public BossDirector dir; public AsthiRig rig; public Camera head;
        public Transform arrowProto; public Material trailMat;
        public float walk = 2.4f, arena = 24f;
        public float Parry { get; private set; }
        public float Dodge { get; private set; }
        public bool Drawing { get; private set; }
        public float DrawT { get; private set; }
        public Vector3 Chest => transform.position + Vector3.up * 1.35f;
        public bool active;
        Vector3 vel, dodgeDir; float cd, camYaw; bool prevR, prevA, prevL, init; Vector3 rigVel;
        class Arrow { public Transform t; public Vector3 p, v; public float life; public bool dead; public LineRenderer tr; public readonly List<Vector3> h = new List<Vector3>(); }
        readonly List<Arrow> arrows = new List<Arrow>();

        public void Begin(Vector3 pos, float yaw)
        {
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0)); camYaw = yaw; active = true; init = false;
            w.swordInHand = true; w.bowInHand = false; w.Play("Move", 0.3f, 1f);
        }

        public void Tick(float dt, float realDt)
        {
            if (!active) return;
            var sp = dir.serpent;
            var toD = sp.HeadPos - transform.position; toD.y = 0; if (toD.sqrMagnitude < 1e-3f) toD = transform.forward;
            float lockYaw = Mathf.Atan2(toD.x, toD.z) * Mathf.Rad2Deg;
            // move: the stick, relative to the view
            Vector2 mv = AsthiInput.Move;
            float viewYaw = camYaw; if (head && AsthiInput.HeadYaw(head, out float hy)) viewYaw = hy;
            var wish = Quaternion.Euler(0, viewYaw, 0) * new Vector3(mv.x, 0, mv.y) * walk;
            if (Dodge > 0f) wish = dodgeDir * 3.2f;
            if (Drawing) wish *= 0.35f;
            vel = Vector3.MoveTowards(vel, wish, 9f * realDt);
            var p = transform.position + vel * realDt; p.y = dir.dais;
            var flat = new Vector3(p.x, 0, p.z); if (flat.magnitude > arena) { flat = flat.normalized * arena; p = new Vector3(flat.x, p.y, flat.z); }
            transform.position = p;
            bool facingFoe = Drawing || Parry > 0f || cd > 0.15f;
            var face = facingFoe || vel.sqrMagnitude < 0.05f ? Quaternion.Euler(0, lockYaw, 0) : Quaternion.LookRotation(new Vector3(vel.x, 0, vel.z));
            transform.rotation = Quaternion.Slerp(transform.rotation, face, 1f - Mathf.Exp(-realDt * 8f));
            if (w.animator) w.animator.SetFloat("Speed", Dodge > 0 ? 0f : new Vector2(vel.x, vel.z).magnitude);
            // actions
            bool r = AsthiInput.RightTrigger > 0.5f, a = AsthiInput.ButtonA, l = AsthiInput.LeftTrigger > 0.5f;
            cd -= realDt; Parry -= realDt; Dodge -= realDt;
            if (r && !prevR && cd <= 0f && !Drawing)
            {
                Parry = 0.38f; cd = 0.55f; w.Play("Slash", 0.08f, 1.5f);
                AsthiSfx.Play("bx_swing_" + Random.Range(1, 4), Chest, 0.9f, Random.Range(0.92f, 1.06f));
                AsthiHaptic.Pulse(0.5f, 0.06f, false, true);
            }
            if (a && !prevA && Dodge <= 0f && cd <= 0.2f)
            {
                Dodge = 0.6f; cd = 0.7f; dodgeDir = wish.sqrMagnitude > 0.1f ? wish.normalized : -transform.forward; dodgeDir.y = 0; dodgeDir.Normalize();
                transform.rotation = Quaternion.LookRotation(dodgeDir); w.Play("Dodge", 0.06f, 1.35f);
                AsthiSfx.Play("dx_wing_sweep", Chest, 0.35f, 1.4f); AsthiHaptic.Pulse(0.6f, 0.1f);
            }
            if (l && !Drawing && Dodge <= 0f)
            {
                Drawing = true; DrawT = 0f; w.bowInHand = true; w.swordInHand = false; w.Play("Draw", 0.12f, 1.1f);
                AsthiSfx.Play("bx_bow_draw", Chest, 0.8f);
            }
            if (Drawing)
            {
                DrawT += realDt;
                AsthiHaptic.Rumble(0.1f + 0.3f * Mathf.Clamp01(DrawT), 0.15f + 0.5f * Mathf.Clamp01(DrawT));
                if (!l) { Shoot(); Drawing = false; w.bowInHand = false; w.swordInHand = true; w.Play("Move", 0.25f, 1f); }
            }
            prevR = r; prevA = a; prevL = l;
            // the camera rides behind and above him, turned toward the dragon
            if (!init) { camYaw = lockYaw; init = true; }
            camYaw = Mathf.LerpAngle(camYaw, lockYaw, 1f - Mathf.Exp(-realDt * 1.2f));
            if (rig && head)
            {
                var want = transform.position + Quaternion.Euler(0, camYaw, 0) * new Vector3(1.1f, 1.9f, -5.4f);
                var local = head.transform.position - rig.transform.position;
                rig.transform.rotation = Quaternion.Euler(0, camYaw, 0);                       // the player's own head turns on top of this
                local = head.transform.position - rig.transform.position;
                rig.transform.position = Vector3.SmoothDamp(rig.transform.position, want - local, ref rigVel, 0.35f, 30f, realDt);
            }
            for (int i = arrows.Count - 1; i >= 0; i--) StepArrow(arrows[i], dt);
        }

        void Shoot()
        {
            var sp = dir.serpent;
            Vector3 target = !sp.eyeLOut ? sp.EyeL : !sp.eyeROut ? sp.EyeR : sp.HeadCenter;
            float power = Mathf.Clamp01(DrawT / 1.1f);
            // aim assist: a full draw flies true to the eye; a snap shot wanders
            var aimErr = Random.insideUnitSphere * Mathf.Lerp(2.6f, 0.0f, power * power);
            var start = Chest + transform.forward * 0.6f + Vector3.up * 0.15f;
            var v = (target + aimErr - start).normalized * Mathf.Lerp(40f, 85f, power);
            var go = Instantiate(arrowProto.gameObject, arrowProto.parent); go.SetActive(true);
            var a = new Arrow { t = go.transform, p = start, v = v };
            a.t.localScale = Vector3.one * 2.2f;
            var tr = new GameObject("HeroArrowTrail").AddComponent<LineRenderer>(); tr.transform.SetParent(arrowProto.parent, false);
            tr.sharedMaterial = trailMat; tr.useWorldSpace = true; tr.textureMode = LineTextureMode.Stretch; tr.widthCurve = AnimationCurve.Linear(0, 0.12f, 1, 0.01f);
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; a.tr = tr;
            arrows.Add(a);
            AsthiSfx.Play("bx_bow_release", start, 1f); AsthiSfx.Play("bx_arrow_fly", start + v.normalized * 4f, 0.7f);
            AsthiHaptic.Pulse(1f, 0.08f);
        }

        void StepArrow(Arrow a, float dt)
        {
            a.life += dt;
            if (a.dead) { if (a.h.Count > 0) a.h.RemoveAt(a.h.Count - 1); a.tr.positionCount = a.h.Count; if (a.h.Count > 0) a.tr.SetPositions(a.h.ToArray()); else { Destroy(a.t.gameObject); Destroy(a.tr.gameObject); arrows.Remove(a); } return; }
            var from = a.p; a.v += Physics.gravity * 0.3f * dt; a.p += a.v * dt;
            a.t.SetPositionAndRotation(a.p, Quaternion.LookRotation(a.v));
            a.h.Insert(0, a.p); if (a.h.Count > 12) a.h.RemoveAt(a.h.Count - 1); a.tr.positionCount = a.h.Count; a.tr.SetPositions(a.h.ToArray());
            var sp = dir.serpent; float er = sp.headScale * 0.07f;
            if (!sp.eyeLOut && BossArsenal.SegPoint(from, a.p, sp.EyeL) < er) { a.dead = true; a.t.gameObject.SetActive(false); dir.HeroEyeHit(0, a.p); return; }
            if (!sp.eyeROut && BossArsenal.SegPoint(from, a.p, sp.EyeR) < er) { a.dead = true; a.t.gameObject.SetActive(false); dir.HeroEyeHit(1, a.p); return; }
            if (BossArsenal.SegPoint(from, a.p, sp.HeadCenter) < sp.headScale * 0.18f || sp.BodyDistance(a.p, out _, out _) < 0.3f) { a.dead = true; a.t.gameObject.SetActive(false); dir.HeroBodyHit(a.p); return; }
            if (a.life > 4f || a.p.y < 0f) { a.dead = true; a.t.gameObject.SetActive(false); }
        }
    }
}
