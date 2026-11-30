using UnityEngine;

namespace Asthi
{
    /// The iron lantern hanging from the pilgrim's left hand by its ring: a damped pendulum driven by the hand's motion,
    /// so it swings with each step and settles when he stops. Raising (left trigger) lifts it toward the face.
    public class AsthiLanternHang : MonoBehaviour
    {
        public Transform hand;                 // grip bone (LeftHand)
        public Vector3 gripLocal = new Vector3(0f, -0.06f, 0.02f);
        public float ringToCentre = 0.17f;    // ring (pivot) to lantern centre
        public float stiffness = 9f, damping = 2.2f;
        [Range(0, 1)] public float raise;
        public Vector3 raiseOffset = new Vector3(0.05f, 0.42f, 0.18f);   // in the pilgrim's frame
        public Transform pilgrim;

        Vector2 ang, angVel;                   // swing angles around the pilgrim's X (pitch) and Z (roll)
        Vector3 lastPivot, lastVel;
        bool init;

        public void Snap() { init = false; ang = angVel = Vector2.zero; }

        void LateUpdate() { if (Application.isPlaying) Tick(Mathf.Min(Time.deltaTime, 1f / 30f)); }

        public void Tick(float dt)
        {
            if (!hand || dt <= 0f) return;
            Vector3 pivot = hand.TransformPoint(gripLocal);
            if (pilgrim && raise > 0f) pivot = Vector3.Lerp(pivot, pilgrim.TransformPoint(raiseOffset + Vector3.up * 0.9f), Mathf.SmoothStep(0, 1, raise));
            if (!init) { lastPivot = pivot; lastVel = Vector3.zero; init = true; }
            Vector3 vel = (pivot - lastPivot) / dt; Vector3 acc = (vel - lastVel) / dt;
            lastPivot = pivot; lastVel = vel;
            Transform frame = pilgrim ? pilgrim : hand;
            Vector3 accL = frame.InverseTransformDirection(acc);
            // the hand accelerating forward swings the lantern back, and vice versa
            Vector2 torque = new Vector2(-accL.z, accL.x) / ringToCentre * 0.045f;
            angVel += (torque - ang * stiffness - angVel * damping) * dt;
            ang += angVel * dt;
            ang = Vector2.ClampMagnitude(ang, 0.9f);
            Quaternion swing = Quaternion.AngleAxis(ang.x * Mathf.Rad2Deg, frame.right) * Quaternion.AngleAxis(ang.y * Mathf.Rad2Deg, frame.forward);
            Quaternion yaw = Quaternion.LookRotation(Vector3.ProjectOnPlane(frame.forward, Vector3.up).normalized, Vector3.up);
            transform.rotation = swing * yaw;
            transform.position = pivot - transform.up * ringToCentre;
        }
    }
}
