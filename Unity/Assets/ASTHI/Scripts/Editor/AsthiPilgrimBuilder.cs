// The playable pilgrim: Mixamo humanoid (body + hood), the verlet cloak, the hanging lantern, the cross-staff, animator, motor.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using B = Asthi.EditorTools.AsthiSceneBuilder;

namespace Asthi.EditorTools
{
    public static class AsthiPilgrimBuilder
    {
        const string A = "Assets/ASTHI";
        const string P = A + "/Art/Pilgrim";
        const string GEN = A + "/Generated";
        const string RIG = P + "/Pilgrim_Robe.fbx";      // Mixamo skeleton + the sculpted robe (+ shins/feet)
        static readonly string[] Loops = { "Idle", "Walk", "Walk2", "Run", "Look_Around" };      // Kneel_Idle is really a kneel-DOWN (held at its end)

        public static void ImportPilgrim()
        {
            var full = (ModelImporter)AssetImporter.GetAtPath(RIG);
            full.animationType = ModelImporterAnimationType.Human; full.isReadable = true; full.meshOptimizationFlags = 0;
            full.importNormals = ModelImporterNormals.Import; full.importBlendShapes = false;
            full.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            full.importAnimation = false; full.materialImportMode = ModelImporterMaterialImportMode.None;
            full.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(RIG).OfType<Avatar>().First();
            Debug.Log($"[ASTHI] pilgrim avatar valid={avatar.isValid} human={avatar.isHuman}");
            foreach (var f in Directory.GetFiles(P + "/Anim", "*.fbx"))
            {
                var path = f.Replace("\\", "/");
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;   // humanoid clips retarget through muscle space
                mi.importAnimation = true; mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.SaveAndReimport();
                string nm = Path.GetFileNameWithoutExtension(path);
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = nm;
                    c.loopTime = Loops.Contains(nm); c.loopPose = c.loopTime;
                    c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = nm != "Walk2";     // the walk's forward travel is extracted (in place), not baked
                    c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = false;
                }
                mi.clipAnimations = clips; mi.SaveAndReimport();

            }
            foreach (var pre in new[] { "pilgrim_body", "pilgrimrobe" })
                foreach (var k in new[] { "albedo", "normal", "ao" })
                {
                    B.Tex($"{P}/{pre}_{k}.png", 2048, k == "albedo", true, TextureImporterFormat.ASTC_5x5, TextureImporterFormat.DXT5, false);
                    if (k == "normal") { var ti = (TextureImporter)AssetImporter.GetAtPath($"{P}/{pre}_normal.png"); ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                }
            B.Tex(P + "/wool_diff.jpg", 1024, true, true, TextureImporterFormat.ASTC_6x6, TextureImporterFormat.DXT1, false);
            B.Tex(P + "/wool_nor_gl.png", 1024, false, true, TextureImporterFormat.ASTC_6x6, TextureImporterFormat.DXT5, false);
            foreach (var w in new[] { P + "/wool_diff.jpg", P + "/wool_nor_gl.png" })
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(w); ti.wrapMode = TextureWrapMode.Repeat;
                if (w.EndsWith("nor_gl.png")) ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
            AssetDatabase.Refresh();
        }

        static AnimationClip Clip(string name) => AssetDatabase.LoadAllAssetsAtPath($"{P}/Anim/{name}.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));

        static AnimatorController Controller()
        {
            string path = GEN + "/Pilgrim.controller";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Rise", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Kneel", AnimatorControllerParameterType.Trigger);
            var sm = ctrl.layers[0].stateMachine;
            ctrl.AddParameter(new AnimatorControllerParameter { name = "KneelT", type = AnimatorControllerParameterType.Float, defaultFloat = 0.99f });
            var kneel = sm.AddState("Kneel"); kneel.motion = Clip("Kneel_Idle");
            kneel.timeParameter = "KneelT"; kneel.timeParameterActive = true;          // hold the kneeling end pose (motion time)
            var kneelDown = sm.AddState("KneelDown"); kneelDown.motion = Clip("Kneel_Idle");
            var rise = sm.AddState("Rise"); rise.motion = Clip("Kneel_To_Stand");
            var move = ctrl.CreateBlendTreeInController("Move", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle"), 0f); tree.AddChild(Clip("Walk2"), 1.35f); tree.AddChild(Clip("Walk2"), 1.55f);
            // no foot sliding: each gait plays at the rate that makes its stride match the ground speed
            var ch = tree.children;
            ch[1].timeScale = Mathf.Clamp(1.35f / NaturalSpeed("Walk2", 0.6f), 0.7f, 1.3f);
            ch[2].timeScale = Mathf.Clamp(1.55f / NaturalSpeed("Walk2", 0.6f), 0.8f, 1.55f);
            tree.children = ch;
            Debug.Log($"[ASTHI] gait timeScale walk {ch[1].timeScale:F2} run {ch[2].timeScale:F2}");
            sm.defaultState = kneel;
            var t1 = kneel.AddTransition(rise); t1.AddCondition(AnimatorConditionMode.If, 0, "Rise"); t1.hasExitTime = false; t1.duration = 0.3f;
            var t2 = rise.AddTransition(move); t2.hasExitTime = true; t2.exitTime = 0.93f; t2.duration = 0.35f;
            var t3 = move.AddTransition(kneelDown); t3.AddCondition(AnimatorConditionMode.If, 0, "Kneel"); t3.hasExitTime = false; t3.duration = 0.35f;
            var t4 = kneelDown.AddTransition(kneel); t4.hasExitTime = true; t4.exitTime = 0.97f; t4.duration = 0.1f;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        /// Ground speed a clip was authored for: its root velocity, or (in-place clips) the foot's travel during stance.
        static float NaturalSpeed(string clip, float stance)
        {
            var c = Clip(clip);
            float av = c.averageSpeed.magnitude;
            var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RIG));
            var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.avatar = AssetDatabase.LoadAllAssetsAtPath(RIG).OfType<Avatar>().First();
            var foot = Bone(go.transform, "LeftFoot"); var hips = Bone(go.transform, "Hips");
            float lo = 1e9f, hi = -1e9f;
            for (int k = 0; k < 60; k++)
            {
                c.SampleAnimation(go, c.length * k / 60f);
                float z = go.transform.InverseTransformPoint(foot.position).z - go.transform.InverseTransformPoint(hips.position).z;
                lo = Mathf.Min(lo, z); hi = Mathf.Max(hi, z);
            }
            Object.DestroyImmediate(go);
            float est = (hi - lo) / Mathf.Max(0.05f, stance * c.length);
            Debug.Log($"[ASTHI] clip {clip}: length {c.length:F2}s averageSpeed {av:F2} footRange {hi - lo:F2} est {est:F2}");
            return av > 0.3f ? av : Mathf.Max(0.4f, est);
        }

        static Transform Bone(Transform root, string n) => root.GetComponentsInChildren<Transform>(true).First(t => t.name == "mixamorig:" + n);

        /// Instantiates the full pilgrim under `parent` at the origin (bind pose), wires everything, returns the root.
        public static AsthiPilgrimMotor CreatePilgrim(Transform parent, Transform lanternProp, Transform staffProp)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(RIG);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.name = "Pilgrim"; go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = Controller();
            anim.avatar = AssetDatabase.LoadAllAssetsAtPath(RIG).OfType<Avatar>().First();
            anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // materials: feet (baked body), robe (baked sculpt + wool detail)
            var bodyMat = AsthiMeadowBuilder.PropMatFrom("M_pilgrim_body", $"{P}/pilgrim_body_albedo.png", $"{P}/pilgrim_body_normal.png");
            var robeMat = B.Mat("M_pilgrim_robe", "ASTHI/MeadowRobe");
            robeMat.SetTexture("_MainTex", B.T(P + "/pilgrimrobe_albedo.png")); robeMat.SetTexture("_BumpMap", B.T(P + "/pilgrimrobe_normal.png"));
            robeMat.SetTexture("_AO", B.T(P + "/pilgrimrobe_ao.png"));
            robeMat.SetTexture("_Wool", B.T(P + "/wool_diff.jpg")); robeMat.SetTexture("_WoolN", B.T(P + "/wool_nor_gl.png"));
            robeMat.SetFloat("_WoolTile", 14f); robeMat.SetColor("_Tint", new Color(0.82f, 0.80f, 0.78f)); robeMat.SetFloat("_Sheen", 0.7f);
            robeMat.SetFloat("_Trans", 0.05f); robeMat.SetFloat("_NearFade", 0.9f);
            EditorUtility.SetDirty(robeMat);
            SkinnedMeshRenderer robeSmr = null;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name.Contains("Robe")) { robeSmr = smr; continue; }
                smr.sharedMaterial = bodyMat;
                smr.shadowCastingMode = ShadowCastingMode.Off; smr.receiveShadows = false; smr.updateWhenOffscreen = true;
                smr.lightProbeUsage = LightProbeUsage.Off; smr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            // the robe: skinned anchors + verlet cloth, rendered from a dynamic mesh (AsthiCloak)
            var robe = new GameObject("Robe"); robe.transform.SetParent(go.transform, false);
            robe.transform.position = robeSmr.transform.position; robe.transform.rotation = robeSmr.transform.rotation; robe.transform.localScale = Vector3.one;
            var robeMesh = robeSmr.sharedMesh;
            robe.AddComponent<MeshFilter>().sharedMesh = robeMesh;
            var cmr = robe.AddComponent<MeshRenderer>();
            cmr.sharedMaterial = robeMat; cmr.shadowCastingMode = ShadowCastingMode.Off; cmr.receiveShadows = false;
            cmr.lightProbeUsage = LightProbeUsage.Off; cmr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var cloak = robe.AddComponent<AsthiCloak>();
            cloak.skinBones = robeSmr.bones; cloak.bindposes = robeMesh.bindposes;
            // bindposes are relative to the SMR's own transform: keep the robe object exactly there
            if (robeSmr.transform.lossyScale != Vector3.one) robe.transform.localScale = robeSmr.transform.localScale;
            Object.DestroyImmediate(robeSmr);
            var root = go.transform;
            string[,] caps = { { "Hips", "Spine1", "0.16" }, { "LeftUpLeg", "LeftLeg", "0.10" }, { "LeftLeg", "LeftFoot", "0.075" },
                               { "RightUpLeg", "RightLeg", "0.10" }, { "RightLeg", "RightFoot", "0.075" }, { "LeftFoot", "LeftToeBase", "0.06" },
                               { "RightFoot", "RightToeBase", "0.06" } };
            int nc = caps.GetLength(0);
            cloak.capA = new Transform[nc]; cloak.capB = new Transform[nc]; cloak.capR = new float[nc];
            for (int i = 0; i < nc; i++) { cloak.capA[i] = Bone(root, caps[i, 0]); cloak.capB[i] = Bone(root, caps[i, 1]); cloak.capR[i] = float.Parse(caps[i, 2], System.Globalization.CultureInfo.InvariantCulture); }
            // lantern: hangs from the left hand by its ring
            var hang = lanternProp.gameObject.AddComponent<AsthiLanternHang>();
            hang.hand = Bone(root, "LeftHand"); hang.pilgrim = root; hang.ringToCentre = 0.2f;
            lanternProp.SetParent(root.parent, true);
            // staff: carried in the right hand; oriented upright for the idle pose
            var motor = go.AddComponent<AsthiPilgrimMotor>();
            motor.animator = anim; motor.cloak = cloak; motor.lantern = hang;
            var steps = JsonUtility.FromJson<StepList>(File.ReadAllText(A + "/Resources/Data/jf_steps.json"));
            motor.stepClips = steps.walk;
            motor.footL = Bone(root, "LeftFoot"); motor.footR = Bone(root, "RightFoot");
            motor.hips = Bone(root, "Hips"); motor.spine = Bone(root, "Spine"); motor.spine1 = Bone(root, "Spine1"); motor.spine2 = Bone(root, "Spine2");
            motor.neck = Bone(root, "Neck"); motor.headBone = Bone(root, "Head");
            if (staffProp)
            {
                var hold = staffProp.gameObject.AddComponent<AsthiStaffHold>();
                hold.hand = Bone(root, "RightHand"); hold.pilgrim = root;
                staffProp.SetParent(root.parent, true);
                motor.staff = hold;
            }
            return motor;
        }

        [System.Serializable] class StepList { public string[] walk; }
    }
}
