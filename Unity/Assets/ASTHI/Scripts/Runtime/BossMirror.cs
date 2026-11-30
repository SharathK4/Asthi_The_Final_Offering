using System.Collections.Generic;
using UnityEngine;

namespace Asthi
{
    /// The still lake as a mirror: a root scaled (1, -1, 1) holds copies of everything that should reflect (the serpent's coils, head,
    /// eyes and mane, the warrior and his weapons, the dais, the mountains). Each frame the copies take their originals' world pose as
    /// their local pose, so they appear flipped under the water; the water itself is a dark transparent film drawn over them.
    /// Works per eye in the headset (it is real geometry), costs one extra draw of the few things that matter.
    public class BossMirror : MonoBehaviour
    {
        [System.Serializable] public class Pair { public Transform src, dst; public Renderer srcR, dstR; public MeshFilter srcF, dstF; }
        public Transform root;
        public List<Pair> pairs = new List<Pair>();
        public SkinnedMeshRenderer[] skins; public MeshFilter[] skinDst;
        Mesh[] baked; MaterialPropertyBlock mpb;

        public void Tick()
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var p in pairs)
            {
                if (!p.src || !p.dst) continue;
                bool on = p.src.gameObject.activeInHierarchy && (!p.srcR || p.srcR.enabled);
                if (p.dst.gameObject.activeSelf != on) p.dst.gameObject.SetActive(on);
                if (!on) continue;
                p.dst.localPosition = p.src.position; p.dst.localRotation = p.src.rotation; p.dst.localScale = p.src.lossyScale;
                if (p.srcF && p.dstF && p.dstF.sharedMesh != p.srcF.sharedMesh) p.dstF.sharedMesh = p.srcF.sharedMesh;
                if (p.srcR && p.dstR) { p.srcR.GetPropertyBlock(mpb); p.dstR.SetPropertyBlock(mpb); }
            }
            if (skins == null) return;
            if (baked == null || baked.Length != skins.Length) { baked = new Mesh[skins.Length]; for (int i = 0; i < skins.Length; i++) { baked[i] = new Mesh { name = "MirrorBake" }; baked[i].MarkDynamic(); } }
            for (int i = 0; i < skins.Length; i++)
            {
                var s = skins[i]; var d = skinDst[i]; if (!s || !d) continue;
                bool on = s.gameObject.activeInHierarchy;
                if (d.gameObject.activeSelf != on) d.gameObject.SetActive(on);
                if (!on) continue;
                s.BakeMesh(baked[i], true);
                d.sharedMesh = baked[i];
                d.transform.localPosition = s.transform.position; d.transform.localRotation = s.transform.rotation; d.transform.localScale = Vector3.one;
            }
        }
    }
}
