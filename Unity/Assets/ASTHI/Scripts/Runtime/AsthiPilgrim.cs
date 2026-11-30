using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// The cloaked pilgrim seen in third person. Left stick walks (relative to where you look), right stick snap-turns
    /// the view around them, left trigger raises the lantern. The XR rig floats behind and above, following softly.
    public class AsthiPilgrim : MonoBehaviour
    {
        public Transform rig;                 // XR Origin
        public Camera head;
        public CharacterController cc;
        public Renderer cloak;
        public Transform body;                // cloak + hood + staff (bobs)
        public Transform staff;
        public Transform lantern;             // AsthiLanternFx object
        public bool canMove;
        [Range(0, 1)] public float stand;     // 0 kneel .. 1 standing (directors animate it)
        public float speed = 1.45f;
        public Vector3 camOffset = new Vector3(0f, 1.85f, -3.0f);
        public float rigYaw;
        public bool followGround = true;
        public bool lanternInput = true;
        public float LanternRaise { get; private set; }
        public float Moved { get; private set; }          // metres walked (directors read stillness)
        public Vector3 Velocity { get; private set; }

        [Header("Preview autopilot")]
        public List<Vector3> autopath;
        public bool autopilot;
        int autoIdx;

        float walkPhase, walkAmt, stepAcc, turnCooldown, raiseTarget;
        int stepIdx;
        Vector3 rigVel;
        static MaterialPropertyBlock mpb;
        static readonly string[] Steps = { "sfx_step_1", "sfx_step_2", "sfx_step_3", "sfx_step_4" };

        static readonly Vector3 LanternKneel = new Vector3(-0.05f, 0.18f, 0.42f);
        static readonly Vector3 LanternLow = new Vector3(-0.30f, 0.80f, 0.30f);
        static readonly Vector3 LanternHigh = new Vector3(-0.34f, 1.45f, 0.48f);

        public void SnapRig()
        {
            if (!rig) return;
            rig.SetPositionAndRotation(transform.position + Quaternion.Euler(0, rigYaw, 0) * camOffset, Quaternion.Euler(0, rigYaw, 0));
            rigVel = Vector3.zero;
        }

        public void ForceRaise(float r) { raiseTarget = r; LanternRaise = r; }

        public void Tick(float dt)
        {
            // --- input -> desired velocity
            Vector2 mv = canMove ? AsthiInput.Move : Vector2.zero;
            Vector3 wish = Vector3.zero;
            if (autopilot && canMove && autopath != null && autoIdx < autopath.Count)
            {
                Vector3 to = autopath[autoIdx] - transform.position; to.y = 0f;
                if (to.magnitude < 0.6f) autoIdx++;
                wish = to.normalized;
            }
            else if (mv.sqrMagnitude > 0f)
            {
                float yaw = rigYaw;
                if (AsthiInput.HeadYaw(head, out float hy)) yaw = hy;
                wish = Quaternion.Euler(0, yaw, 0) * new Vector3(mv.x, 0f, mv.y);
            }
            Vector3 v = Vector3.MoveTowards(Velocity, wish * speed, dt * 4.5f);
            Velocity = v;

            Vector3 before = transform.position;
            if (cc && cc.enabled && Application.isPlaying)
                cc.Move(v * dt + Vector3.down * 2f * dt);
            else
                transform.position += v * dt;
            if (followGround)
            {
                var p = transform.position;
                p.y = AsthiTerrain.Height(p.x, p.z);
                if (!cc || !Application.isPlaying) transform.position = p;
            }
            float step = Vector3.Distance(new Vector3(before.x, 0, before.z), new Vector3(transform.position.x, 0, transform.position.z));
            Moved += step;

            if (v.sqrMagnitude > 0.02f)
            {
                var face = Quaternion.LookRotation(new Vector3(v.x, 0, v.z));
                transform.rotation = Quaternion.Slerp(transform.rotation, face, 1f - Mathf.Exp(-dt * 6f));
            }

            // --- snap turn the view around the pilgrim
            turnCooldown -= dt;
            float tx = AsthiInput.Turn;
            if (Mathf.Abs(tx) > 0.7f && turnCooldown <= 0f) { rigYaw += Mathf.Sign(tx) * 45f; turnCooldown = 0.35f; SnapRig(); }

            // --- walk animation + footsteps
            float sp = new Vector2(v.x, v.z).magnitude;
            walkAmt = Mathf.Lerp(walkAmt, Mathf.Clamp01(sp / speed), 1f - Mathf.Exp(-dt * 8f));
            walkPhase += dt * sp * 4.6f;
            stepAcc += step;
            if (stepAcc > 0.72f)
            {
                stepAcc = 0f; stepIdx++;
                AsthiSfx.Play(Steps[(stepIdx * 7 + 3) % Steps.Length], transform.position, 0.8f, Random.Range(0.92f, 1.06f), true, 1.5f);
                if (stepIdx % 4 == 0) AsthiSfx.Play("sfx_staff_tap", staff ? staff.position : transform.position, 0.45f, Random.Range(0.95f, 1.05f));
                AsthiHaptic.Pulse(0.08f, 0.02f, stepIdx % 2 == 0, stepIdx % 2 == 1);
            }
            if (body) body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(walkPhase)) * 0.035f * walkAmt, 0f);
            if (cloak)
            {
                mpb ??= new MaterialPropertyBlock();
                cloak.GetPropertyBlock(mpb);
                mpb.SetFloat("_Stand", stand);
                mpb.SetFloat("_Walk", walkAmt);
                mpb.SetFloat("_WalkPhase", walkPhase);
                cloak.SetPropertyBlock(mpb);
            }

            // --- lantern + staff pose
            if (lanternInput) raiseTarget = AsthiInput.LeftTrigger > 0.4f ? 1f : 0f;
            LanternRaise = Mathf.MoveTowards(LanternRaise, raiseTarget, dt * 2.2f);
            if (lantern)
            {
                Vector3 standPos = Vector3.Lerp(LanternLow, LanternHigh, Mathf.SmoothStep(0, 1, LanternRaise));
                standPos.y += Mathf.Sin(walkPhase * 2f) * 0.03f * walkAmt;
                lantern.localPosition = Vector3.Lerp(LanternKneel, standPos, Mathf.SmoothStep(0, 1, stand));
            }
            if (staff)
            {
                staff.localPosition = Vector3.Lerp(new Vector3(0.30f, 0f, 0.30f), new Vector3(0.36f, 0.02f, 0.18f), stand);
                staff.localRotation = Quaternion.Euler(Mathf.Sin(walkPhase) * 6f * walkAmt + 3f * (1 - stand), 0f, -2f);
            }

            // --- rig follows softly (translation only — comfortable in VR)
            if (rig)
            {
                Vector3 target = transform.position + Quaternion.Euler(0, rigYaw, 0) * camOffset;
                if (Application.isPlaying) rig.position = Vector3.SmoothDamp(rig.position, target, ref rigVel, 0.35f);
                else rig.position = Vector3.Lerp(rig.position, target, 1f - Mathf.Exp(-dt * 3f));
                rig.rotation = Quaternion.Euler(0, rigYaw, 0);
            }
        }
    }
}
