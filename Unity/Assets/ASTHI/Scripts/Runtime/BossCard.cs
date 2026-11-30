using UnityEngine;

namespace Asthi
{
    /// The dragon, faked: the invisible serpent still fights (it circles, breathes, lunges, dives, staggers), and this puts the painting on it.
    /// Two depth-displaced cards cut from the reference paintings: "strike" (head lowered over you, throat molten) and "rear" (wings up,
    /// roaring). The card always faces the viewer, stands where the serpent's head is, sinks into the sand to bring its head down when the
    /// serpent's head comes low, and pushes its head out of the painting when it lunges. Its eye, mouth and snout are the fight's targets.
    public class BossCard : MonoBehaviour
    {
        [System.Serializable]
        public class Pose
        {
            public Transform root; public Renderer r;
            public Vector3 head, eye, mouth, snout;      // card-local anchors
            public float reach = 12f;                    // how far the head comes out of the plane on a strike (m)
            [HideInInspector] public float fade = 1f;
        }
        public BossDirector dir; public BossSerpent sp; public BossDust dust;
        public Pose strike, rear;
        public Transform headP, eyeP, mouthP, snoutP;      // what the fight aims at (the serpent's anchors point here)
        float k, lunge, plowT; bool rearing; MaterialPropertyBlock mpb;

        bool WantRear()
        {
            if (dir.state == BossDirector.S.Intro) return dir.StateTime > 7.1f && dir.StateTime < 12.6f;
            var a = dir.act;
            return a == BossDirector.A.Charge || a == BossDirector.A.Volley || a == BossDirector.A.LungeWind || a == BossDirector.A.Rise || a == BossDirector.A.Thrash || a == BossDirector.A.Surface;
        }

        public void Tick(float dt, Transform cam)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            bool want = WantRear();
            if (want != rearing) { rearing = want; if (dust) Plow(14); }
            k = Mathf.MoveTowards(k, rearing ? 1f : 0f, dt * 1.6f);
            bool cine = dir.state == BossDirector.S.Finisher || dir.state == BossDirector.S.Ending;
            bool striking = (dir.act == BossDirector.A.Lunge || dir.act == BossDirector.A.FinalLunge) && !cine;
            lunge = Mathf.MoveTowards(lunge, striking ? 1f : 0f, dt * (striking ? 2.6f : 1.2f));
            var headRaw = sp.head.TransformPoint(new Vector3(0, 0.36f, 0.12f));
            var c = cam ? cam.position : new Vector3(0, 1.6f, -6f);
            // the painting never comes nearer than this; only its head's strike out of the plane reaches you
            var toH = new Vector3(headRaw.x - c.x, 0, headRaw.z - c.z); float minD = cine ? 26f : 18f;
            if (toH.magnitude < minD) { var fp = (toH.sqrMagnitude > 1e-4f ? toH.normalized : Vector3.forward) * minD; headRaw.x = c.x + fp.x; headRaw.z = c.z + fp.z; }
            var f = new Vector3(headRaw.x - c.x, 0, headRaw.z - c.z); if (f.sqrMagnitude < 1f) f = Vector3.forward;
            var rot = Quaternion.LookRotation(f.normalized, Vector3.up);
            Place(strike, rot, headRaw, 1f - k); Place(rear, rot, headRaw, k);
            // the fight's targets follow whichever painting is showing (and the head's strike out of the plane)
            var P = k < 0.5f ? strike : rear;
            var push = -(rot * Vector3.forward) * P.reach * lunge;
            headP.position = P.root.TransformPoint(P.head) + push; eyeP.position = P.root.TransformPoint(P.eye) + push;
            mouthP.position = P.root.TransformPoint(P.mouth) + push; snoutP.position = P.root.TransformPoint(P.snout) + push;
            // the body ploughs the sand where it meets it
            if (dust)
            {
                plowT += dt * (3f + sp.Speed * 0.35f);
                if (plowT > 1f) { plowT = 0f; Plow(1); }
                dust.Tick(dt, cam, new Vector2(2.2f, 0.7f));
            }
        }

        void Place(Pose p, Quaternion rot, Vector3 headRaw, float vis)
        {
            if (p == null || !p.root) return;
            p.fade = vis;
            p.root.gameObject.SetActive(vis > 0.01f);
            if (vis <= 0.01f) return;
            p.root.rotation = rot;
            var hOff = rot * new Vector3(p.head.x, 0f, p.head.z);
            float y = Mathf.Min(-0.8f, headRaw.y - p.head.y);        // its head comes down by sinking the painting into the sand
            p.root.position = new Vector3(headRaw.x - hOff.x, y, headRaw.z - hOff.z);
            p.r.GetPropertyBlock(mpb);
            mpb.SetFloat("_Fade", 1f - vis); mpb.SetFloat("_Lunge", lunge); mpb.SetFloat("_Hurt", Mathf.Clamp01(sp.hurt));
            mpb.SetFloat("_Mouth", Mathf.Max(sp.mouth, 0.18f + 0.06f * Mathf.Sin(Time.realtimeSinceStartup * 3f)));
            p.r.SetPropertyBlock(mpb);
        }

        /// dust thrown up along the line where the painting meets the sand
        void Plow(int n)
        {
            var P = k < 0.5f ? strike : rear; if (!P.root.gameObject.activeSelf) return;
            for (int i = 0; i < n; i++)
            {
                float x = Random.Range(-18f, 18f);
                var w = P.root.TransformPoint(new Vector3(x, -P.root.position.y, Random.Range(-3f, 3f))); w.y = 0.6f;
                dust.Puff(w, Random.insideUnitSphere * 2.5f + Vector3.up * 1.2f, Random.Range(7f, 12f), Random.Range(3.5f, 5.5f), 0.42f, Color.white);
            }
        }
    }
}
