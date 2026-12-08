using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Runner.EditorTools
{
    /// <summary>
    /// Project-wide settings owned by code: URP asset + renderer, post-processing profile,
    /// night lighting, colour space and input handling. Safe to run repeatedly.
    /// </summary>
    public static class RunnerProjectSetup
    {
        public const string Root = "Assets/_Project";
        public const string SettingsDir = Root + "/Settings";
        public const string PipelinePath = SettingsDir + "/URP_PC_High.asset";
        public const string RendererPath = SettingsDir + "/URP_PC_High_Renderer.asset";
        public const string MobilePipelinePath = SettingsDir + "/URP_Mobile.asset";
        public const string MobileRendererPath = SettingsDir + "/URP_Mobile_Renderer.asset";
        public const string AndroidPackageId = "com.ayushpankaj.runner";
        public const string VolumePath = SettingsDir + "/PostFX_NightCity.asset";
        public const string LightingPath = SettingsDir + "/Lighting_NightCity.lighting";

        public const string HdriPath = Root + "/ThirdParty/PolyHaven/shanghai_bund_2k.hdr";
        public const string SkyboxMaterialPath = SettingsDir + "/Skybox_NightCity.mat";

        public static readonly Color FogColor = new Color(0.035f, 0.022f, 0.07f);

        [MenuItem("Runner/Setup/Apply Project Settings", priority = 20)]
        public static void Apply()
        {
            EnsureFolder(SettingsDir);

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "Ayush Pankaj";
            PlayerSettings.productName = "Tokyo Edge Runner";
            PlayerSettings.bundleVersion = "1.0.0";
            // itch.io serves the files without Content-Encoding headers: gzip + the JavaScript fallback always loads.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Branding/icon.png");
            if (icon) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            EnsureNewInputSystem();
            var pc = EnsurePipeline(PipelinePath, RendererPath, mobile: false);
            var mobile = EnsurePipeline(MobilePipelinePath, MobileRendererPath, mobile: true);
            AssignPipelines(pc, mobile);
            ConfigureAndroid();
            AssetDatabase.SaveAssets();
            Debug.Log("[Runner] Project settings applied (URP, linear colour, Input System).");
        }

        // ---------------- Input ----------------

        static void EnsureNewInputSystem()
        {
            var ps = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            if (ps == null) return;
            var so = new SerializedObject(ps);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null) return;
            if (prop.intValue == 0) // 0 = old Input Manager only
            {
                prop.intValue = 1; // 1 = Input System package (new)
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.LogWarning("[Runner] Active Input Handling set to 'Input System Package (New)'. Restart the Unity Editor once so keyboard/touch input works.");
            }
        }

        // ---------------- URP ----------------

        /// <summary>
        /// PC: Forward+, MSAA 4x, 2048 soft shadows. Mobile (Android + WebGL): Forward, MSAA 2x,
        /// 85% render scale, 1024 hard shadows over a short distance, max 4 lights per object.
        /// </summary>
        public static UniversalRenderPipelineAsset EnsurePipeline(string pipePath, string rendererPath, bool mobile)
        {
            var pipe = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipePath);
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, rendererPath);
            }
            if (rd.postProcessData == null)
            {
                var ppd = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                if (ppd == null)
                {
                    var guid = AssetDatabase.FindAssets("t:PostProcessData").FirstOrDefault();
                    if (guid != null) ppd = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(guid));
                }
                if (ppd != null) rd.postProcessData = ppd;
                else Debug.LogWarning("[Runner] Could not find URP PostProcessData; bloom may not render.");
            }

            var rso = new SerializedObject(rd);
            Set(rso, "m_RenderingMode", mobile ? 0 : 2); // Forward on mobile/web, Forward+ on PC
            rso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rd);

            if (pipe == null)
            {
                pipe = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(pipe, pipePath);
            }

            var so = new SerializedObject(pipe);
            Set(so, "m_SupportsHDR", true); // needed for neon bloom
            Set(so, "m_MSAA", mobile ? 2 : 4);
            Set(so, "m_RenderScale", mobile ? 0.85f : 1f);
            Set(so, "m_RequireDepthTexture", !mobile);
            Set(so, "m_MainLightRenderingMode", 1);
            Set(so, "m_MainLightShadowsSupported", true);
            Set(so, "m_MainLightShadowmapResolution", mobile ? 1024 : 2048);
            Set(so, "m_AdditionalLightsRenderingMode", 1); // per pixel
            Set(so, "m_AdditionalLightsPerObjectLimit", mobile ? 4 : 8);
            Set(so, "m_AdditionalLightShadowsSupported", false);
            Set(so, "m_ShadowDistance", mobile ? 35f : 70f);
            Set(so, "m_ShadowCascadeCount", mobile ? 1 : 2);
            Set(so, "m_SoftShadowsSupported", !mobile);
            Set(so, "m_UseSRPBatcher", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipe);
            return pipe;
        }

        /// <summary>Quality level named "Mobile" (default for Android + WebGL) gets the mobile asset; every other level gets the PC asset.</summary>
        static void AssignPipelines(RenderPipelineAsset pc, RenderPipelineAsset mobile)
        {
            GraphicsSettings.defaultRenderPipeline = pc;

            var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").FirstOrDefault();
            if (qs == null) return;
            var so = new SerializedObject(qs);
            var levels = so.FindProperty("m_QualitySettings");
            if (levels == null) return;
            for (int i = 0; i < levels.arraySize; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                var rp = level.FindPropertyRelative("customRenderPipeline");
                string levelName = level.FindPropertyRelative("name")?.stringValue ?? "";
                if (rp != null) rp.objectReferenceValue = levelName.ToLowerInvariant().Contains("mobile") ? mobile : pc;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- Android ----------------

        static void ConfigureAndroid()
        {
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, AndroidPackageId);
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; // required by Google Play
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        // ---------------- Post-processing ----------------

        /// <summary>Rebuilds the post-processing profile from code (the builder owns these values).</summary>
        public static VolumeProfile EnsureVolumeProfile()
        {
            EnsureFolder(SettingsDir);
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath) != null) AssetDatabase.DeleteAsset(VolumePath);

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 0.9f;
            bloom.intensity.value = 1.25f;
            bloom.scatter.value = 0.72f;
            bloom.tint.value = new Color(1f, 0.93f, 1f);
            bloom.highQualityFiltering.value = true;

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.value = TonemappingMode.ACES;

            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.value = 0.35f;
            color.contrast.value = 16f;
            color.saturation.value = 14f;
            color.colorFilter.value = Color.white;
            color.hueShift.value = 0f;

            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.value = -10f;
            wb.tint.value = 6f;

            var vig = profile.Add<Vignette>(true);
            vig.color.value = Color.black;
            vig.center.value = new Vector2(0.5f, 0.5f);
            vig.intensity.value = 0.3f;
            vig.smoothness.value = 0.45f;
            vig.rounded.value = false;

            var ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.value = 0.06f;

            foreach (var c in profile.components)
            {
                c.name = c.GetType().Name;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        // ---------------- Lighting (active scene) ----------------

        public static void ApplyNightLighting()
        {
            ApplySky();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.20f, 0.42f);
            RenderSettings.ambientEquatorColor = new Color(0.14f, 0.11f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.035f, 0.06f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = 0.011f;


            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingPath);
            if (ls == null)
            {
                ls = new LightingSettings { name = "Lighting_NightCity" };
                AssetDatabase.CreateAsset(ls, LightingPath);
            }
            ls.bakedGI = false;
            ls.realtimeGI = false;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;
        }

        /// <summary>
        /// Poly Haven night HDRI as sky + reflection source (wet road and glass pick up the city glow).
        /// Imported as a 1K cubemap to keep WebGL/Android light. Missing HDRI = solid fog-coloured background.
        /// </summary>
        static void ApplySky()
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            if (!(AssetImporter.GetAtPath(HdriPath) is TextureImporter ti))
            {
                RenderSettings.skybox = null;
                RenderSettings.reflectionIntensity = 1f;
                return;
            }
            if (ti.textureShape != TextureImporterShape.TextureCube || ti.maxTextureSize != 1024)
            {
                ti.textureShape = TextureImporterShape.TextureCube;
                ti.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                ti.maxTextureSize = 1024;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(HdriPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Skybox/Cubemap")) { name = "Skybox_NightCity" };
                AssetDatabase.CreateAsset(mat, SkyboxMaterialPath);
            }
            mat.SetTexture("_Tex", cube);
            mat.SetFloat("_Exposure", 0.5f);
            mat.SetColor("_Tint", new Color(0.42f, 0.38f, 0.55f));
            mat.SetFloat("_Rotation", 200f);
            EditorUtility.SetDirty(mat);

            RenderSettings.skybox = mat;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 0.55f;
        }

        // ---------------- Helpers ----------------

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        static void Set(SerializedObject so, string name, object value)
        {
            var p = so.FindProperty(name);
            if (p == null)
            {
                Debug.LogWarning($"[Runner] '{name}' not found on {so.targetObject.GetType().Name} (URP version difference) – skipped.");
                return;
            }
            switch (value)
            {
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case Object o: p.objectReferenceValue = o; break;
            }
        }
    }
}
