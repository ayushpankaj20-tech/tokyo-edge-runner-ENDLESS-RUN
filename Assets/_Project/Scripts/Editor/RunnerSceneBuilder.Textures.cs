using System.IO;
using UnityEditor;
using UnityEngine;

namespace Runner.EditorTools
{
    /// <summary>
    /// Day 3 look: CC0 PBR textures (ambientCG) on the procedural city + the Poly Haven night HDRI.
    /// Everything is optional: if the ThirdParty textures are missing, the flat grey-box look is kept.
    /// </summary>
    public static partial class RunnerSceneBuilder
    {
        const string TexRoot = Root + "/ThirdParty/Textures";
        const string GenTexDir = Root + "/Generated/Textures";

        static bool TexturesAvailable => AssetDatabase.IsValidFolder(TexRoot + "/Facade009") && AssetDatabase.IsValidFolder(TexRoot + "/Asphalt031");

        static string TexPath(string id, string map) => $"{TexRoot}/{id}/{id}_1K-JPG_{map}.jpg";

        static Texture2D Tex(string id, string map) => AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath(id, map));

        /// <summary>Import settings: normal maps flagged, data maps linear, 1K max (keeps WebGL/Android small).</summary>
        static void ConfigureTextureImports(string id)
        {
            foreach (var map in new[] { "Color", "NormalGL", "Roughness", "Emission", "Metalness", "AmbientOcclusion" })
            {
                string path = TexPath(id, map);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                bool changed = false;
                bool normal = map == "NormalGL";
                bool linear = map == "Roughness" || map == "Metalness" || map == "AmbientOcclusion";
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                if (linear && ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; changed = true; }
                if (ti.anisoLevel != 4) { ti.anisoLevel = 4; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
        }

        /// <summary>
        /// URP Lit wants metallic in R and smoothness in A of one texture. ambientCG ships roughness (+ optional metalness),
        /// so build that texture once: A = clamp01((1 - roughness) * scale + bias). Bias &gt; 0 gives the "wet" look.
        /// </summary>
        static Texture2D MetallicSmoothness(string id, float smoothScale, float smoothBias)
        {
            RunnerProjectSetup.EnsureFolder(GenTexDir);
            string outPath = $"{GenTexDir}/{id}_MetallicSmoothness.png";
            string roughPath = TexPath(id, "Roughness");
            if (!File.Exists(roughPath)) return null;
            // Generated once; regenerating every build re-imports it and makes URP re-validate materials.
            string key = $"{smoothScale:0.###}|{smoothBias:0.###}";
            string keyPath = outPath + ".settings";
            if (File.Exists(outPath) && File.Exists(keyPath) && File.ReadAllText(keyPath) == key
                && File.GetLastWriteTimeUtc(outPath) >= File.GetLastWriteTimeUtc(roughPath))
                return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            File.WriteAllText(keyPath, key);

            var rough = new Texture2D(2, 2);
            rough.LoadImage(File.ReadAllBytes(roughPath));
            Texture2D metal = null;
            if (File.Exists(TexPath(id, "Metalness")))
            {
                metal = new Texture2D(2, 2);
                metal.LoadImage(File.ReadAllBytes(TexPath(id, "Metalness")));
            }
            int w = rough.width, h = rough.height;
            var rp = rough.GetPixels32();
            var mp = metal != null && metal.width == w && metal.height == h ? metal.GetPixels32() : null;
            var outPx = new Color32[rp.Length];
            for (int i = 0; i < rp.Length; i++)
            {
                float s = Mathf.Clamp01((1f - rp[i].r / 255f) * smoothScale + smoothBias);
                byte m = mp != null ? mp[i].r : (byte)0;
                outPx[i] = new Color32(m, m, m, (byte)(s * 255f));
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(outPx);
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rough);
            if (metal) Object.DestroyImmediate(metal);

            AssetDatabase.ImportAsset(outPath);
            if (AssetImporter.GetAtPath(outPath) is TextureImporter ti)
            {
                ti.sRGBTexture = false;
                ti.maxTextureSize = 1024;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        /// <summary>
        /// Texture re-imports during the build can make URP re-validate materials and drop the _EMISSION keyword.
        /// Run last: every material with an emission map and a non-black emission colour gets it back.
        /// </summary>
        static void ReassertEmission()
        {
            ReassertEmissionNow();
            // Imports finishing after the build can re-validate materials once more: repeat on the next editor tick.
            EditorApplication.delayCall += () => { ReassertEmissionNow(); AssetDatabase.SaveAssets(); };
        }

        static void ReassertEmissionNow()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MaterialDir }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (!m || !m.HasProperty("_EmissionMap") || !m.GetTexture("_EmissionMap")) continue;
                if (m.GetColor("_EmissionColor").maxColorComponent <= 0f) continue;
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; // URP keeps _EMISSION only with an emissive GI flag
                m.EnableKeyword("_EMISSION");
                EditorUtility.SetDirty(m);
            }
        }

        /// <summary>Turns an existing Lit material into a textured PBR one. UVs are in metres, so tiling = 1 / tile size.</summary>
        static void ApplyPBR(Material m, string id, float tileMeters, Color tint, float smoothness, float normalScale,
                             float emission = 0f, float smoothScale = 1f, float smoothBias = 0f)
        {
            ConfigureTextureImports(id);
            var color = Tex(id, "Color");
            if (!color) return;

            m.SetTexture("_BaseMap", color);
            m.SetColor("_BaseColor", tint);
            m.SetTextureScale("_BaseMap", new Vector2(1f / tileMeters, 1f / tileMeters));

            var normal = Tex(id, "NormalGL");
            if (normal)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }

            var ms = MetallicSmoothness(id, smoothScale, smoothBias);
            if (ms)
            {
                m.SetTexture("_MetallicGlossMap", ms);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Metallic", 1f);
            }
            m.SetFloat("_Smoothness", smoothness);

            var em = Tex(id, "Emission");
            if (em && emission > 0f)
            {
                m.SetTexture("_EmissionMap", em);
                m.SetColor("_EmissionColor", new Color(emission, emission, emission, 1f));
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; // URP keeps _EMISSION only with an emissive GI flag
            }
            EditorUtility.SetDirty(m);
        }
    }
}
