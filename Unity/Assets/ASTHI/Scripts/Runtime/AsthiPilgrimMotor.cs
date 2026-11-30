using UnityEngine;

namespace Asthi
{
    /// The pilgrim in third person: left stick walks (relative to where you look); push the stick fully to run.
    /// Left trigger raises the lantern. The XR rig floats behind and above, gliding (translation only — comfortable).
    /// Drives the Animator (Speed / Rise), footsteps on heath (spatial, at his feet), the cloak, the lantern swing,
    /// and a scripted autopilot for the offline preview.
    [DefaultExecutionOrder(-50)]
    public class AsthiPilgrimMotor : MonoBehaviour
    {
        public Transform hips, spine, spine1, spine2, neck, headBone;
        [Range(0, 1)] public float upright = 0.85f;
        public Animator animator;
        public AsthiCloak cloak;
        public AsthiLanternHang lantern;
        public AsthiStaffHold staff;
        public Transform footL, footR;
        public Transform rig; public Camera head;
        public float walkSpeed = 1.35f, runSpeed = 1.55f, accel = 3.2f, turnRate = 5f;      // no running: a quickened walk
        public bool canMove, followRig = true;
        public Vector3 camOffset = new Vector3(0f, 2.05f, -3.7f);
        public float rigYaw;
        public string[] stepClips;
        public Vector3 Velocity { get; private set; }
        public float Moved { get; private set; }
        public bool Kneeling { get; private set; } = true;

        [Header("Preview autopilot")]
        public Vector3[] autopath; public bool autopilot; public float autoSpeed = 1.35f; public int autoIdx;
        float stepAcc, turnCooldown; int stepIdx; Vector3 rigVel; bool foot;
        bool upL = true, upR = true; float lastStepT, clock;

        public void Halt() { Velocity = Vector3.zero; }

        public void Rise() { if (!Kneeling) return; Kneeling = false; if (animator) animator.SetTrigger("Rise"); AsthiSfx.Play("sfx_cloak_rise", transform.position + Vector3.up, 0.7f, 1f, true, 2f); }

        public void SnapRig()
        {
            if (!rig) return;
            rig.SetPositionAndRotation(transform.position + Quaternion.Euler(0, rigYaw, 0) * camOffset, Quaternion.Euler(0, rigYaw, 0));
            rigVel = Vector3.zero;
        }

        void Update() { if (Application.isPlaying) Tick(Time.deltaTime); }
        void LateUpdate() { if (Application.isPlaying) Posture(); }

        /// Straighten the spine toward a dignified ~6 deg lean, spread over the spine chain, then level the head a little.
        public void Posture()
        {
            if (!hips || !headBone || upright <= 0f) return;
            Vector3 fwd = transform.forward, right = transform.right;
            Vector3 v = headBone.position - hips.position;
            float lean = Mathf.Atan2(Vector3.Dot(v, fwd), Vector3.Dot(v, Vector3.up)) * Mathf.Rad2Deg;
            float c = (lean - 6f) * upright;
            var chain = new[] { spine, spine1, spine2, neck }; var share = new[] { 0.3f, 0.3f, 0.25f, 0.15f };
            for (int i = 0; i < chain.Length; i++) if (chain[i]) chain[i].rotation = Quaternion.AngleAxis(-c * share[i], right) * chain[i].rotation;
            Vector3 hf = headBone.forward; float hp = Mathf.Asin(Mathf.Clamp(-Vector3.Dot(hf, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
            if (hp > 10f) headBone.rotation = Quaternion.AngleAxis(-(hp - 10f) * 0.6f * upright, right) * headBone.rotation;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            Vector3 wish = Vector3.zero; bool run = false;
            if (autopilot && autopath != null && autoIdx < autopath.Length)
            {
                Vector3 to = autopath[autoIdx] - transform.position; to.y = 0f;
                if (to.magnitude < 0.8f) autoIdx++;
                wish = to.normalized * autoSpeed; run = autoSpeed > walkSpeed + 0.5f;
            }
            else if (canMove && !Kneeling)
            {
                Vector2 mv = AsthiInput.Move;
                if (mv.sqrMagnitude > 0f)
                {
                    float yaw = rigYaw; if (AsthiInput.HeadYaw(head, out float hy)) yaw = hy;
                    run = mv.magnitude > 0.92f;
                    wish = Quaternion.Euler(0, yaw, 0) * new Vector3(mv.x, 0f, mv.y).normalized * (run ? runSpeed : walkSpeed * Mathf.Clamp01(mv.magnitude / 0.85f));
                }
            }
            if (Kneeling) wish = Vector3.zero;
            Velocity = Vector3.MoveTowards(Velocity, wish, accel * dt);
            Vector3 before = transform.position;
            var p = MeadowWorld.Collide(transform.position + Velocity * dt, 0.38f);
            p.y = MeadowWorld.Ground(p.x, p.z);
            transform.position = p;
            float step = new Vector2(p.x - before.x, p.z - before.z).magnitude;
            Moved += step;
            if (Velocity.sqrMagnitude > 0.03f)
            {
                var face = Quaternion.LookRotation(new Vector3(Velocity.x, 0, Velocity.z));
                transform.rotation = Quaternion.Slerp(transform.rotation, face, 1f - Mathf.Exp(-dt * turnRate));
            }
            float sp = new Vector2(Velocity.x, Velocity.z).magnitude;
            if (animator)
            {
                animator.SetFloat("Speed", sp);
                if (!Application.isPlaying) { animator.Update(dt); Posture(); }
            }
            // footsteps on frosted heath, on the animation's real foot contacts (so sound, cloth kick and stride agree)
            clock += dt;
            if (footL && footR && stepClips != null && stepClips.Length > 0 && sp > 0.25f)
            {
                float gy = transform.position.y;
                void Contact(Transform f, ref bool up, bool left)
                {
                    float hgt = f.position.y - gy;
                    if (up && hgt < 0.075f && clock - lastStepT > 0.18f)
                    {
                        up = false; lastStepT = clock; stepIdx++;
                        AsthiSfx.Play(stepClips[(stepIdx * 7 + 3) % stepClips.Length], f.position, sp > walkSpeed + 0.6f ? 1f : 0.82f, Random.Range(0.94f, 1.05f), true, 1.2f);
                        AsthiHaptic.Pulse(sp > walkSpeed + 0.6f ? 0.12f : 0.07f, 0.02f, left, !left);
                    }
                    else if (!up && hgt > 0.13f) up = true;
                }
                Contact(footL, ref upL, true); Contact(footR, ref upR, false);
            }
            // snap-turn the view around him (right stick)
            turnCooldown -= dt;
            float tx = AsthiInput.Turn;
            if (canMove && Mathf.Abs(tx) > 0.7f && turnCooldown <= 0f) { rigYaw += Mathf.Sign(tx) * 45f; turnCooldown = 0.35f; SnapRig(); }
            if (lantern)
            {
                lantern.raise = Mathf.MoveTowards(lantern.raise, canMove && AsthiInput.LeftTrigger > 0.4f ? 1f : 0f, dt * 2.2f);
                if (!Application.isPlaying) lantern.Tick(dt);
            }
            if (staff && !Application.isPlaying) staff.Tick(dt);
            if (cloak && !Application.isPlaying) cloak.Tick(dt);
            if (rig && followRig)
            {
                Vector3 target = transform.position + Quaternion.Euler(0, rigYaw, 0) * camOffset;
                target.y = Mathf.Max(target.y, MeadowWorld.Height(target.x, target.z) + 1.5f);
                rig.position = Vector3.SmoothDamp(rig.position, target, ref rigVel, 0.9f, 4f, dt);
                rig.rotation = Quaternion.Euler(0, rigYaw, 0);
            }
        }
    }
}
