using UnityEngine;
using UnityEngine.XR;

namespace Asthi
{
    /// One place for controller input (OpenXR Touch via legacy XR InputDevices), keyboard/mouse fallbacks in the editor,
    /// and scripted overrides used by the offline preview renderer.
    public static class AsthiInput
    {
        public static bool PreviewOverride;
        public static Vector2 PreviewMove;
        public static float PreviewLeftTrigger, PreviewRightTrigger;
        public static Vector3 PreviewHandL, PreviewHandR;
        public static bool PreviewHandsValid;
        public static float PreviewTurn;
        public static bool PreviewButtonA;

        static InputDevice L => InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        static InputDevice R => InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

        public static Vector2 Move
        {
            get
            {
                if (PreviewOverride) return PreviewMove;
                Vector2 v = Vector2.zero;
                if (L.isValid) L.TryGetFeatureValue(CommonUsages.primary2DAxis, out v);
#if ENABLE_LEGACY_INPUT_MANAGER
                if (v.sqrMagnitude < 0.01f)
                    v = new Vector2((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0), (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
#endif
                return v.magnitude < 0.15f ? Vector2.zero : Vector2.ClampMagnitude(v, 1f);
            }
        }

        public static float Turn
        {
            get
            {
                if (PreviewOverride) return PreviewTurn;
                Vector2 v = Vector2.zero;
                if (R.isValid) R.TryGetFeatureValue(CommonUsages.primary2DAxis, out v);
#if ENABLE_LEGACY_INPUT_MANAGER
                if (Mathf.Abs(v.x) < 0.1f) v.x = (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0);
#endif
                return v.x;
            }
        }

        public static float LeftTrigger
        {
            get
            {
                if (PreviewOverride) return PreviewLeftTrigger;
                float f = 0f;
                if (L.isValid) L.TryGetFeatureValue(CommonUsages.trigger, out f);
#if ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKey(KeyCode.L) || Input.GetMouseButton(1)) f = 1f;
#endif
                return f;
            }
        }

        public static float RightTrigger
        {
            get
            {
                if (PreviewOverride) return PreviewRightTrigger;
                float f = 0f;
                if (R.isValid) R.TryGetFeatureValue(CommonUsages.trigger, out f);
#if ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKey(KeyCode.Return) || Input.GetMouseButton(0)) f = 1f;
#endif
                return f;
            }
        }

        /// A (right controller) or either grip: the dodge roll in the desert fight.
        public static bool ButtonA
        {
            get
            {
                if (PreviewOverride) return PreviewButtonA;
                bool a = false, g1 = false, g2 = false;
                if (R.isValid) { R.TryGetFeatureValue(CommonUsages.primaryButton, out a); R.TryGetFeatureValue(CommonUsages.gripButton, out g1); }
                if (L.isValid) L.TryGetFeatureValue(CommonUsages.gripButton, out g2);
#if ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKey(KeyCode.Space)) a = true;
#endif
                return a || g1 || g2;
            }
        }

        /// Hand positions in tracking space (relative quantities only — used for the flint-rub gesture).
        public static bool Hands(out Vector3 l, out Vector3 r)
        {
            if (PreviewOverride) { l = PreviewHandL; r = PreviewHandR; return PreviewHandsValid; }
            l = r = Vector3.zero;
            bool a = L.isValid && L.TryGetFeatureValue(CommonUsages.devicePosition, out l);
            bool b = R.isValid && R.TryGetFeatureValue(CommonUsages.devicePosition, out r);
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!(a && b) && Input.GetKey(KeyCode.R))
            {
                float t = Time.time * 15f;
                l = new Vector3(-0.03f, Mathf.Sin(t) * 0.07f, 0.35f);
                r = new Vector3(0.03f, -Mathf.Sin(t) * 0.07f, 0.35f);
                return true;
            }
#endif
            return a && b;
        }

        public static bool HeadYaw(Camera head, out float yaw)
        {
            yaw = 0f;
            if (head == null) return false;
            var f = head.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) return false;
            yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            return true;
        }
    }
}
