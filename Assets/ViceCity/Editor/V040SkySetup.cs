using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// v0.4.0 Track 1 project setup (Editor):
///  * HDRI import settings for the four 2K coastal sky panoramas in Assets/ViceCity/Resources/Sky:
///    linear HDR (not sRGB), no mip maps (mip bloat off), max size 2048, U repeat / V clamp,
///    bilinear, iOS + Android override ASTC_HDR_6x6 at 2048 (compressed HDR, Metal-safe on A14+ / M1+).
///  * Post profile tuning on ViceCityPostProfile.asset: ACES tonemapping, subtle contrast, restrained
///    bloom threshold (sun glints, headlights, taillights and neon tubes only), lighter film grain.
///  * V034LightingSettings: Ambient Occlusion on (was off), lightmap size bounded (1024), no bloat.
///  * QualitySettings: m_CurrentQuality = 0 (Mobile) so Editor play mode and iOS builds use
///    Mobile_RPAsset.asset; both quality levels keep their Mobile_RPAsset / PC pipeline references.
///
/// Menu: Tools > Vice City > V040 Setup (Sky, Post, Quality)
/// CLI : unity command script run --file Assets/ViceCity/Editor/V040SkySetup.cs --entry V040SkySetup.Apply
/// </summary>
public static class V040SkySetup
{
    public const string SkyDir = "Assets/ViceCity/Resources/Sky";
    public const string PostProfilePath = "Assets/ViceCity/Settings/ViceCityPostProfile.asset";
    public const string LightingSettingsPath = "Assets/ViceCity/V034/V034LightingSettings.lightingSettings";

    [MenuItem("Tools/Vice City/V040 Setup (Sky, Post, Quality)")]
    public static void Apply()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== V040 sky / post / quality setup ===");

        // ---- 1. HDRI import settings -----------------------------------------------------------
        foreach (string f in new[] { "vc_sky_day.hdr", "vc_sky_golden.hdr", "vc_sky_dusk.hdr", "vc_sky_night.hdr" })
        {
            string path = SkyDir + "/" + f;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) { sb.AppendLine("MISSING sky texture " + path); continue; }
            imp.textureType = TextureImporterType.Default;
            imp.textureShape = TextureImporterShape.Texture2D;
            imp.sRGBTexture = false;                 // HDR panorama is linear light
            imp.mipmapEnabled = false;               // sky is sampled at LOD 0 only: no mip bloat
            imp.maxTextureSize = 2048;
            imp.wrapModeU = TextureWrapMode.Repeat;
            imp.wrapModeV = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.anisoLevel = 1;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.alphaSource = TextureImporterAlphaSource.None;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;

            var ios = imp.GetPlatformTextureSettings("iOS");
            ios.overridden = true;
            ios.maxTextureSize = 2048;
            ios.format = TextureImporterFormat.ASTC_HDR_6x6;
            ios.textureCompression = TextureImporterCompression.CompressedHQ;
            ios.compressionQuality = 50;
            ios.crunchedCompression = false;
            imp.SetPlatformTextureSettings(ios);

            var android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 2048;
            android.format = TextureImporterFormat.ASTC_HDR_6x6;
            android.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SetPlatformTextureSettings(android);

            var def = imp.GetPlatformTextureSettings("DefaultTexturePlatform");
            def.maxTextureSize = 2048;
            def.format = TextureImporterFormat.Automatic;
            imp.SetPlatformTextureSettings(def);

            imp.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            sb.AppendLine("sky " + f + ": " + (tex != null ? tex.width + "x" + tex.height + " fmt=" + tex.format : "FAILED") + " linear=" + !imp.sRGBTexture + " mips=" + imp.mipmapEnabled + " max=" + imp.maxTextureSize + " iosFmt=" + ios.format);
        }

        // ---- 2. Post profile ----------------------------------------------------------------------
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
        if (profile == null)
        {
            sb.AppendLine("MISSING post profile " + PostProfilePath);
        }
        else
        {
            if (profile.TryGet(out Tonemapping tone))
            {
                tone.mode.Override(TonemappingMode.ACES);
            }
            if (profile.TryGet(out Bloom bloom))
            {
                bloom.threshold.Override(1.32f);     // only HDR pixels (sun glints, lamps, neon, tail lights) bloom
                bloom.intensity.Override(0.30f);
                bloom.scatter.Override(0.60f);
                bloom.tint.Override(new Color(1f, 0.965f, 0.93f));
                bloom.highQualityFiltering.Override(false);
                bloom.maxIterations.Override(3);
            }
            if (profile.TryGet(out ColorAdjustments adj))
            {
                adj.postExposure.Override(0.42f);
                adj.contrast.Override(13f);
                adj.saturation.Override(4f);
                adj.colorFilter.Override(new Color(0.985f, 0.99f, 1f, 1f));
            }
            if (profile.TryGet(out FilmGrain grain))
            {
                grain.intensity.Override(0.06f);
                grain.response.Override(0.8f);
            }
            if (profile.TryGet(out Vignette vig))
            {
                vig.intensity.Override(0.18f);
                vig.smoothness.Override(0.42f);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            string bloomText = profile.TryGet(out Bloom b2) ? b2.threshold.value.ToString("0.00") + "/" + b2.intensity.value.ToString("0.00") : "n/a";
            string toneText = profile.TryGet(out Tonemapping t2) ? t2.mode.value.ToString() : "n/a";
            sb.AppendLine("post profile: tonemapping=" + toneText + " (ACES=ACES) bloomThreshold/Intensity=" + bloomText + " contrast=" + (profile.TryGet(out ColorAdjustments a2) ? a2.contrast.value.ToString("0.0") : "?"));
        }

        // ---- 3. Lighting settings (AO + bounded lightmap size) -----------------------------------
        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
        if (ls == null) sb.AppendLine("MISSING lighting settings " + LightingSettingsPath);
        else
        {
            var so = new SerializedObject(ls);
            var ao = so.FindProperty("m_AO");
            bool wasAo = ao != null && ao.boolValue;
            if (ao != null) ao.boolValue = true;
            var aoDist = so.FindProperty("m_AOMaxDistance"); if (aoDist != null) aoDist.floatValue = 1.2f;
            var comp = so.FindProperty("m_CompAOExponent"); if (comp != null) comp.floatValue = 1.0f;
            var lms = so.FindProperty("m_LightmapMaxSize"); if (lms != null) lms.intValue = 1024;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ls);
            AssetDatabase.SaveAssetIfDirty(ls);
            sb.AppendLine("V034LightingSettings: AO " + wasAo + " -> " + (ao != null && ao.boolValue) + ", lightmapMaxSize=" + (lms != null ? lms.intValue : -1));
        }

        // ---- 4. QualitySettings aligned to Mobile -------------------------------------------------
        int before = QualitySettings.GetQualityLevel();
        var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        var cur = qs.FindProperty("m_CurrentQuality");
        if (cur != null && cur.intValue != 0)
        {
            cur.intValue = 0;
            qs.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }
        QualitySettings.SetQualityLevel(0, true);
        var names = QualitySettings.names;
        var rpMobile = QualitySettings.GetRenderPipelineAssetAt(0);
        sb.AppendLine("QualitySettings: current " + before + " -> " + QualitySettings.GetQualityLevel() + " (" + (names.Length > 0 ? names[0] : "?") + "), pipeline[0]=" + (rpMobile != null ? rpMobile.name : "null") + ", pipelines=" + string.Join(",", new List<string>(System.Array.ConvertAll(names, n => n)).ToArray()));

        string text = sb.ToString();
        Debug.Log("[V040SkySetup] " + text);
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools/Blender/reports/v040_sky_setup.txt")), text);
    }
}
