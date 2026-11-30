// ASTHI: THE LAST OFFERING — one-shot project configuration for Meta Quest 3S (OpenXR, URP, Vulkan, ARM64).
// Run headless:  Unity.exe -batchmode -projectPath <proj> -buildTarget Android -executeMethod Asthi.EditorTools.AsthiProjectSetup.Setup -quit
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Asthi.EditorTools
{
    public static class AsthiProjectSetup
    {
        const string SettingsDir = "Assets/ASTHI/Settings";

        [MenuItem("ASTHI/Setup/Configure Project For Quest")]
        public static void Setup()
        {
            Directory.CreateDirectory(SettingsDir);
            ConfigurePlayer();
            ConfigureURP();
            ConfigureXR(BuildTargetGroup.Android);
            ConfigureXR(BuildTargetGroup.Standalone);
            ConfigureAudio();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ASTHI] Project setup complete.");
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "ASTHI Studio";
            PlayerSettings.productName = "ASTHI - The Last Offering";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.asthistudio.lastoffering");
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.MTRendering = true;
            PlayerSettings.gpuSkinning = true;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            // Active Input Handling = Both (legacy + Input System), needed by OpenXR + simple editor fallbacks.
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (ps != null)
            {
                var so = new SerializedObject(ps);
                var p = so.FindProperty("activeInputHandler");
                if (p != null) { p.intValue = 2; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        static void ConfigureURP()
        {
            string rendererPath = SettingsDir + "/ASTHI_URP_Renderer.asset";
            string assetPath = SettingsDir + "/ASTHI_URP.asset";
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rendererData == null)
            {
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rendererData, rendererPath);
            }
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urp, assetPath);
            }
            var so = new SerializedObject(urp);
            void SetInt(string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; }
            void SetBool(string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; }
            void SetFloat(string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; }
            SetInt("m_MSAA", 4);
            SetBool("m_SupportsHDR", false);
            SetFloat("m_RenderScale", 1.0f);
            SetBool("m_RequireDepthTexture", false);
            SetBool("m_RequireOpaqueTexture", false);
            SetBool("m_MainLightShadowsSupported", false);
            SetBool("m_AdditionalLightShadowsSupported", false);
            SetInt("m_AdditionalLightsRenderingMode", 1); // per-vertex is enough; scenes are mostly unlit
            SetFloat("m_ShadowDistance", 0f);
            SetBool("m_SupportsDynamicBatching", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);

            GraphicsSettings.renderPipelineAsset = urp;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
                QualitySettings.antiAliasing = 4;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                QualitySettings.vSyncCount = 0;
            }
        }

        static void ConfigureXR(BuildTargetGroup group)
        {
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (perTarget == null)
            {
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                Directory.CreateDirectory("Assets/XR");
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            var settings = perTarget.SettingsForBuildTarget(group);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettings>();
                settings.name = group + " Settings";
                perTarget.SetSettingsForBuildTarget(group, settings);
                AssetDatabase.AddObjectToAsset(settings, perTarget);
            }
            if (settings.Manager == null)
            {
                var mgr = ScriptableObject.CreateInstance<XRManagerSettings>();
                mgr.name = group + " Providers";
                AssetDatabase.AddObjectToAsset(mgr, perTarget);
                settings.Manager = mgr;
            }
            settings.InitManagerOnStart = true;
            bool ok = XRPackageMetadataStore.AssignLoader(settings.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group);
            Debug.Log($"[ASTHI] OpenXR loader assigned for {group}: {ok}");
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(settings.Manager);
            EditorUtility.SetDirty(perTarget);

            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(group);
            var ox = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (ox == null) { Debug.LogError("[ASTHI] OpenXRSettings missing for " + group); return; }
            ox.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            foreach (var f in ox.GetFeatures<OpenXRInteractionFeature>()) f.enabled = false;
            EnableFeature<OculusTouchControllerProfile>(ox);
            EnableFeature<MetaQuestTouchPlusControllerProfile>(ox);
            if (group == BuildTargetGroup.Android) EnableFeature<MetaQuestFeature>(ox);
            EditorUtility.SetDirty(ox);
        }

        static void EnableFeature<T>(OpenXRSettings ox) where T : OpenXRFeature
        {
            var f = ox.GetFeature<T>();
            if (f != null) { f.enabled = true; EditorUtility.SetDirty(f); Debug.Log("[ASTHI] Enabled " + typeof(T).Name); }
            else Debug.LogWarning("[ASTHI] Feature not found: " + typeof(T).Name);
        }

        static void ConfigureAudio()
        {
            var names = AudioSettings.GetSpatializerPluginNames();
            Debug.Log("[ASTHI] Spatializers available: " + string.Join(", ", names));
            var meta = names.FirstOrDefault(n => n.ToLower().Contains("meta")) ?? names.FirstOrDefault();
            if (!string.IsNullOrEmpty(meta)) { AudioSettings.SetSpatializerPluginName(meta); Debug.Log("[ASTHI] Spatializer set: " + meta); }

            var am = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset").FirstOrDefault();
            if (am != null)
            {
                var so = new SerializedObject(am);
                var sr = so.FindProperty("m_SampleRate"); if (sr != null) sr.intValue = 48000;
                var dsp = so.FindProperty("m_DSPBufferSize"); if (dsp != null) dsp.intValue = 512;
                var vv = so.FindProperty("m_VirtualVoiceCount"); if (vv != null) vv.intValue = 64;
                var rv = so.FindProperty("m_RealVoiceCount"); if (rv != null) rv.intValue = 48;
                var amb = so.FindProperty("m_AmbisonicDecoderPluginName");
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
