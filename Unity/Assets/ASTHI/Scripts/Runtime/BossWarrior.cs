using UnityEngine;

namespace Asthi
{
    /// The warrior seen from outside (the intro, the finishing blow, the dawn): the pilgrim's body with the longbow and the Ember Blade,
    /// driven by the director's clock (slow motion included). States: Idle, Draw, Jump, Kneel.
    public class BossWarrior : MonoBehaviour
    {
        public Animator animator; public AsthiCloak cloak;
        public Transform bowProp, swordProp, handL, handR, back, idxL, thumbL, armL, idxR, thumbR, armR;
        public Renderer[] bladeR;
        public float speed = 1f;
        public bool swordInHand, bowInHand = true;
        MaterialPropertyBlock mpb;
        public float ember;

        public void Play(string state, float fade = 0.25f, float speed = 1f)
        {
            this.speed = speed;
            if (!animator) return;
            animator.CrossFadeInFixedTime(state, fade, 0, 0f);
        }

        public void Snap()
        {
            if (animator) { animator.Rebind(); animator.Update(0f); }
            Attach();
            if (cloak) { cloak.Snap(); for (int i = 0; i < 40; i++) cloak.Tick(1f / 30f); }
        }

        public void Tick(float dt)
        {
            if (!gameObject.activeInHierarchy) return;
            if (animator)
            {
                if (Application.isPlaying) animator.speed = speed * (dt / Mathf.Max(Time.deltaTime, 1e-4f));
                else animator.Update(dt * speed);
            }
            Attach();
            if (cloak) cloak.Tick(Mathf.Min(dt, 1f / 30f));
            if (mpb == null) mpb = new MaterialPropertyBlock();
            if (bladeR != null) foreach (var r in bladeR) { if (!r) continue; r.GetPropertyBlock(mpb); mpb.SetFloat("_Ember", ember); r.SetPropertyBlock(mpb); }
        }

        void Attach()
        {
            // the fist's grip axis runs across the palm toward the thumb (the rig has thumb and index bones): bow and blade lie along it
            if (bowProp && handL)
            {
                if (bowInHand && idxL && thumbL)
                {
                    var axis = Vector3.ProjectOnPlane(thumbL.position - handL.position, idxL.position - handL.position).normalized;
                    var arm = armL ? (handL.position - armL.position).normalized : transform.forward;
                    var fwd = Vector3.ProjectOnPlane(Vector3.Lerp(arm, transform.forward, 0.35f), axis).normalized;
                    var grip = Vector3.Lerp(handL.position, idxL.position, 0.6f);
                    bowProp.SetPositionAndRotation(grip, Quaternion.LookRotation(fwd, axis));
                }
                else if (back) bowProp.SetPositionAndRotation(back.position - transform.forward * 0.17f + transform.right * 0.04f, Quaternion.LookRotation(transform.right, Vector3.Slerp(Vector3.up, -transform.right, 0.35f)));
            }
            if (swordProp && handR)
            {
                if (swordInHand && idxR && thumbR)
                {
                    var axis = Vector3.ProjectOnPlane(thumbR.position - handR.position, idxR.position - handR.position).normalized;
                    var arm = armR ? (handR.position - armR.position).normalized : transform.forward;
                    var edge = Vector3.ProjectOnPlane(arm, axis).normalized;
                    var grip = Vector3.Lerp(handR.position, idxR.position, 0.6f);
                    swordProp.SetPositionAndRotation(grip, Quaternion.LookRotation(Vector3.Cross(edge, axis), axis));
                }
                else if (back) swordProp.SetPositionAndRotation(back.position - transform.forward * 0.19f - transform.right * 0.05f, Quaternion.LookRotation(transform.forward, Vector3.Slerp(-Vector3.up, transform.right, 0.45f)));
            }
        }
    }
}
