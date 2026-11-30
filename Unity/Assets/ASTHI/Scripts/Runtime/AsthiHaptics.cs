using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Asthi
{
    /// Plays a baked 100 Hz haptic track (music low-end + authored hits) on both Touch controllers, in sync with the cinematic clock.
    public class AsthiHaptics : MonoBehaviour
    {
        public float gain = 1f;
        byte[] left, right;
        int frames;
        InputDevice lDev, rDev;
        float refresh;
        float pulseL, pulseR, pulseDecay = 8f;

        public void Load(string resourceName)
        {
            var ta = Resources.Load<TextAsset>("Haptics/" + resourceName);
            if (ta == null) { Debug.LogWarning("[ASTHI] haptics missing " + resourceName); return; }
            var lines = ta.text.Split('\n');
            var l = new List<byte>(lines.Length); var r = new List<byte>(lines.Length);
            foreach (var line in lines)
            {
                var p = line.Trim().Split(' ');
                if (p.Length < 2) continue;
                l.Add((byte)int.Parse(p[0])); r.Add((byte)int.Parse(p[1]));
            }
            left = l.ToArray(); right = r.ToArray(); frames = left.Length;
        }

        public void Pulse(float amp, bool leftHand = true, bool rightHand = true)
        {
            if (leftHand) pulseL = Mathf.Max(pulseL, amp);
            if (rightHand) pulseR = Mathf.Max(pulseR, amp);
        }

        void Devices()
        {
            refresh -= Time.unscaledDeltaTime;
            if (refresh > 0 && lDev.isValid && rDev.isValid) return;
            refresh = 1f;
            lDev = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            rDev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        /// Call every frame with the scene clock (seconds). Pass a negative time to output only live pulses.
        public void Tick(float t)
        {
            Devices();
            float a = 0f, b = 0f;
            if (frames > 0 && t >= 0f)
            {
                float f = t * 100f; int i = Mathf.FloorToInt(f);
                if (i >= 0 && i < frames - 1)
                {
                    float k = f - i;
                    a = Mathf.Lerp(left[i], left[i + 1], k) / 255f;
                    b = Mathf.Lerp(right[i], right[i + 1], k) / 255f;
                }
            }
            a = Mathf.Max(a * gain, pulseL); b = Mathf.Max(b * gain, pulseR);
            pulseL = Mathf.MoveTowards(pulseL, 0f, pulseDecay * Time.unscaledDeltaTime);
            pulseR = Mathf.MoveTowards(pulseR, 0f, pulseDecay * Time.unscaledDeltaTime);
            float dur = Mathf.Max(0.03f, Time.unscaledDeltaTime * 2.2f);
            if (a > 0.02f && lDev.isValid) lDev.SendHapticImpulse(0, Mathf.Clamp01(a), dur);
            if (b > 0.02f && rDev.isValid) rDev.SendHapticImpulse(0, Mathf.Clamp01(b), dur);
        }

        void OnDisable()
        {
            if (lDev.isValid) lDev.StopHaptics();
            if (rDev.isValid) rDev.StopHaptics();
        }
    }
}
