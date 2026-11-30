using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Asthi
{
    /// XR rig helper: eye-level (Device) tracking origin, head-aligned scene roots, trigger input,
    /// and a mouse-look fallback so scenes can be checked in the editor without a headset.
    public class AsthiRig : MonoBehaviour
    {
        public Camera head;
        public Transform leftHand, rightHand;
        public static AsthiRig Instance { get; private set; }
        public bool XRActive => XRSettings.isDeviceActive;

        float yaw, pitch;
        bool prevAny;
        readonly List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 90;
        }

        void Start()
        {
            SubsystemManager.GetInstances(subsystems);
            foreach (var s in subsystems) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Device);
            TryRefreshRate(90f);
        }

        static void TryRefreshRate(float hz)
        {
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetInstances(displays);
            foreach (var d in displays)
            {
                var m = typeof(XRDisplaySubsystem).GetMethod("TryRequestDisplayRefreshRate");
                if (m != null) { try { m.Invoke(d, new object[] { hz }); } catch { } }
            }
        }

        /// Puts a scene root at the head position, rotated to the head's current yaw (front = where the player looks).
        public void AlignRoot(Transform root)
        {
            if (head == null || root == null) return;
            var p = head.transform.position;
            var f = head.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            root.SetPositionAndRotation(p, Quaternion.LookRotation(f.normalized, Vector3.up));
        }

        static bool Pressed(XRNode node)
        {
            var d = InputDevices.GetDeviceAtXRNode(node);
            if (!d.isValid) return false;
            bool b;
            if (d.TryGetFeatureValue(CommonUsages.triggerButton, out b) && b) return true;
            if (d.TryGetFeatureValue(CommonUsages.primaryButton, out b) && b) return true;
            if (d.TryGetFeatureValue(CommonUsages.secondaryButton, out b) && b) return true;
            return false;
        }

        /// True on the frame any trigger / A / B / X / Y (or Space / left click in editor) goes down.
        public bool AnyTriggerDown()
        {
            bool any = Pressed(XRNode.LeftHand) || Pressed(XRNode.RightHand);
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0)) any = true;
#endif
            bool down = any && !prevAny;
            prevAny = any;
            return down;
        }

        void Update()
        {
            if (XRActive || head == null) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * 3f;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 3f, -85f, 85f);
                head.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            }
#endif
        }
    }
}
