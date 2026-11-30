using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asthi
{
    /// START MENU — the sage holding the bone, alone in the dark; four words beside him. Point and pull the trigger.
    /// Deliberately silent (only a whisper of haptics on hover).
    public class MenuDirector : MonoBehaviour
    {
        public AsthiRig rig;
        public Camera head;
        public Renderer portrait;
        public Renderer title;
        public Renderer[] items;            // START, REPLAY STORY, BEST SCORE, QUIT
        public Renderer underline;
        public LineRenderer pointer;
        public Renderer bestLabel, bestNone;
        public Renderer[] bestDigits;        // 3 digit slots + percent
        public Texture2D[] digitTex;         // 0..9
        public Renderer fadeSphere;
        public bool preview;
        public int previewHover = -1;

        float t, fade = 1f, fadeTarget = 0f;
        int hover = -1, lastHover = -1;
        bool showBest, prevTrig;
        string pending; float pendingT = -1f;
        float[] hoverA;
        static MaterialPropertyBlock mpb;

        void Start()
        {
            if (rig && rig.head) head = rig.head;
            hoverA = new float[items.Length];
            if (preview) return;
            AsthiSfx.PreviewMode = false;
        }

        void Update() { if (!preview) Tick(Mathf.Min(Time.deltaTime, 0.05f)); }

        public void Tick(float dt)
        {
            if (hoverA == null || hoverA.Length != items.Length) hoverA = new float[items.Length];
            t += dt;
            mpb ??= new MaterialPropertyBlock();

            // portrait wakes from the dark
            if (portrait)
            {
                portrait.GetPropertyBlock(mpb);
                mpb.SetFloat("_LocalTime", 40f);
                mpb.SetFloat("_AnimTime", t);
                mpb.SetFloat("_Intensity", Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 2.8f) * (1f - fade * 0.0f));
                mpb.SetVector("_Spot0", new Vector4(0.58f, 0.62f, 0.32f, 0.18f + 0.06f * Mathf.Sin(t * 0.9f)));   // the bone catches the light
                portrait.SetPropertyBlock(mpb);
            }
            AsthiTextFx.Apply(title, Mathf.Clamp01((t - 1.4f) / 1.5f), Mathf.Clamp01((t - 1.4f) / 1.2f), 0.45f, Mathf.Lerp(-0.3f, 1.4f, Mathf.Repeat(t * 0.12f, 1f)));

            // pointer
            hover = -1;
            Ray ray;
            bool haveRay = PointerRay(out ray);
            if (haveRay)
            {
                for (int i = 0; i < items.Length; i++)
                {
                    var tr = items[i].transform;
                    var plane = new Plane(-tr.forward, tr.position);
                    if (plane.Raycast(ray, out float d))
                    {
                        var lp = tr.InverseTransformPoint(ray.GetPoint(d));
                        if (Mathf.Abs(lp.x) < 0.56f && Mathf.Abs(lp.y) < 0.9f) { hover = i; break; }
                    }
                }
                if (pointer)
                {
                    pointer.enabled = true;
                    float len = 4f;
                    if (hover >= 0 && new Plane(-items[hover].transform.forward, items[hover].transform.position).Raycast(ray, out float dd)) len = dd;
                    pointer.SetPosition(0, ray.origin); pointer.SetPosition(1, ray.GetPoint(len));
                }
            }
            else if (pointer) pointer.enabled = false;
            if (preview) hover = previewHover;
            if (hover != lastHover && hover >= 0) AsthiHaptic.Pulse(0.12f, 0.02f, false, true);
            lastHover = hover;

            for (int i = 0; i < items.Length; i++)
            {
                hoverA[i] = Mathf.MoveTowards(hoverA[i], i == hover ? 1f : 0f, dt * 5f);
                float appear = Mathf.Clamp01((t - 2.0f - i * 0.25f) / 1.0f);
                AsthiTextFx.Colors(items[i], Color.Lerp(new Color(0.80f, 0.76f, 0.70f), new Color(1f, 0.86f, 0.62f), hoverA[i]),
                                   Color.Lerp(new Color(0.55f, 0.50f, 0.45f), new Color(0.80f, 0.45f, 0.20f), hoverA[i]), new Color(0.9f, 0.12f, 0.06f));
                AsthiTextFx.Apply(items[i], appear * Mathf.Lerp(0.62f, 1f, hoverA[i]), appear, 0.15f + 0.6f * hoverA[i]);
            }
            if (underline)
            {
                int u = hover >= 0 ? hover : -1;
                if (u >= 0)
                {
                    var it = items[u].transform;
                    underline.transform.position = Vector3.Lerp(underline.transform.position, it.position - it.up * it.localScale.y * 0.82f, 1f - Mathf.Exp(-dt * 14f));
                    underline.transform.rotation = it.rotation;
                }
                AsthiTextFx.Apply(underline, u >= 0 ? 0.9f : 0f, 1f, 0.6f);
            }

            // select
            float trig = AsthiInput.RightTrigger;
            if (trig < 0.1f && rig && haveRay) { var dev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.LeftHand); if (dev.isValid) dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out trig); }
            bool down = trig > 0.6f && !prevTrig;
            prevTrig = trig > 0.6f;
            if (down && hover >= 0 && pending == null && !preview) Select(hover);

            // best score
            int best = PlayerPrefs.GetInt("asthi_best_maze", -1);
            float ba = Mathf.MoveTowards(bestA, showBest ? 1f : 0f, dt * 3f); bestA = ba;
            AsthiTextFx.Apply(bestLabel, best >= 0 ? ba * 0.85f : 0f);
            AsthiTextFx.Apply(bestNone, best < 0 ? ba * 0.85f : 0f);
            if (bestDigits != null && digitTex != null)
            {
                string s = best >= 0 ? best.ToString() : "";
                for (int i = 0; i < bestDigits.Length - 1; i++)
                {
                    var r = bestDigits[i];
                    int idx = i - (bestDigits.Length - 1 - s.Length);
                    if (idx >= 0 && idx < s.Length)
                    {
                        r.GetPropertyBlock(mpb); mpb.SetTexture("_MainTex", digitTex[s[idx] - '0']); r.SetPropertyBlock(mpb);
                        AsthiTextFx.Apply(r, ba, 1f, 0.5f);
                    }
                    else AsthiTextFx.Apply(r, 0f);
                }
                AsthiTextFx.Apply(bestDigits[bestDigits.Length - 1], best >= 0 ? ba : 0f, 1f, 0.5f);
            }

            fade = Mathf.MoveTowards(fade, fadeTarget, dt * 0.8f);
            AsthiTextFx.Apply(fadeSphere, fade, 1f, 0f);
            if (fadeSphere && head) fadeSphere.transform.position = head.transform.position;
            if (pendingT > 0f) { pendingT -= dt; if (pendingT <= 0f) { if (pending == "QUIT") Application.Quit(); else SceneManager.LoadScene(pending); } }
        }
        float bestA;

        bool PointerRay(out Ray ray)
        {
            ray = default;
            if (preview && head) { ray = new Ray(head.transform.position + new Vector3(0.18f, -0.3f, 0.1f), (items[Mathf.Max(0, previewHover)].transform.position - head.transform.position - new Vector3(0.18f, -0.3f, 0.1f)).normalized); return previewHover >= 0; }
            if (rig && rig.rightHand && rig.XRActive)
            {
                ray = new Ray(rig.rightHand.position, rig.rightHand.rotation * Quaternion.Euler(30f, 0, 0) * Vector3.forward);
                return true;
            }
#if ENABLE_LEGACY_INPUT_MANAGER
            if (head) { ray = head.ScreenPointToRay(Input.mousePosition); return true; }
#endif
            return false;
        }

        void Select(int i)
        {
            AsthiHaptic.Pulse(0.35f, 0.06f, false, true);
            switch (i)
            {
                case 0: pending = "Opening"; break;
                case 1: pending = "Story"; break;
                case 2: showBest = !showBest; return;
                case 3: pending = "QUIT"; break;
            }
            fadeTarget = 1f; pendingT = 1.5f;
        }

        public void PreviewShowBest(bool b) { showBest = b; }
    }
}
