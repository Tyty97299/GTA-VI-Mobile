using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// iPhone build setup and Xcode project export for GTA VI Mobile (Unity 6000.7, iOS Build Support module).
/// ApplyIPhoneSettings writes every iPhone player setting, the app icon, the dark launch screen,
/// the "Mobile" quality level and the mobile URP asset. It writes absolute values only, so it is safe to run more than once.
/// BuildXcodeProject exports the Xcode project for the ViceCity scene only into Builds/iOS
/// (development build off, script debugging off) and restores the previous active build target.
/// Menu: ViceCity/iOS/Apply iPhone Player Settings, ViceCity/iOS/Build Xcode Project (to Builds/iOS).
/// Batch: -executeMethod iPhoneBuildSetup.ApplyIPhoneSettings
///        -executeMethod iPhoneBuildSetup.BuildXcodeProject
/// </summary>
public static class iPhoneBuildSetup
{
    public const string CompanyName = "GTA VI Mobile";
    public const string ProductName = "GTA VI Mobile";
    public const string BundleIdentifier = "com.tyty97299.gtavimobile";
    public const string BundleVersion = "0.4.1";
    public const string BuildNumber = "10";
    public const string RequestedMinimumOSVersion = "15.0";
    public const string ScenePath = "Assets/Scenes/ViceCity.unity";
    public const string BuildOutputDirectory = "Builds/iOS";
    public const string IconAssetPath = "Assets/ViceCity/Branding/AppIcon_1024.png";
    public const string SplashAssetPath = "Assets/ViceCity/Branding/Splash_Dark.png";
    public const string MobileUrpAssetPath = "Assets/Settings/Mobile_RPAsset.asset";
    public const string QualityLevelName = "Mobile";

    const string LogPrefix = "[iPhoneSetup] ";
    const string SettingsAssetPath = "ProjectSettings/ProjectSettings.asset";
    const string QualityAssetPath = "ProjectSettings/QualitySettings.asset";

    // Dark navy, the top colour of Splash_Dark.png. Used for the launch screen and the Unity splash background.
    static readonly Color SplashBackgroundColor = new Color(0.027f, 0.031f, 0.071f, 1f);

    // ------------------------------------------------------------------ entry points

    [MenuItem("ViceCity/iOS/Apply iPhone Player Settings")]
    public static void ApplyIPhoneSettings()
    {
        bool ok;
        try
        {
            ok = ApplySettingsInternal();
        }
        catch (Exception e)
        {
            Debug.LogError(LogPrefix + "Applying the iPhone settings failed: " + e.Message);
            Debug.LogException(e);
            ok = false;
        }

        if (ok) Debug.Log(LogPrefix + "iPhone player settings applied and verified.");
        else if (Application.isBatchMode) EditorApplication.Exit(1);
    }

    [MenuItem("ViceCity/iOS/Build Xcode Project (to Builds/iOS)")]
    public static void BuildXcodeProject()
    {
        bool ok;
        try
        {
            ok = BuildXcodeProjectInternal();
        }
        catch (Exception e)
        {
            Debug.LogError(LogPrefix + "Xcode project export failed: " + e.Message);
            Debug.LogException(e);
            ok = false;
        }

        if (!ok && Application.isBatchMode) EditorApplication.Exit(1);
    }

    /// <summary>Switches the editor back to the desktop standalone build target (for Editor play tests on Windows or macOS).</summary>
    [MenuItem("ViceCity/iOS/Restore Desktop Build Target (Standalone)")]
    public static void RestoreDesktopBuildTarget()
    {
        BuildTarget desktopTarget = BuildTarget.StandaloneWindows64;
#if UNITY_EDITOR_OSX
        desktopTarget = BuildTarget.StandaloneOSX;
#endif
        BuildTarget current = EditorUserBuildSettings.activeBuildTarget;
        if (current == desktopTarget)
        {
            Debug.Log(LogPrefix + "The active build target is already " + current + ".");
            return;
        }

        Debug.Log(LogPrefix + "Switching the active build target from " + current + " back to " + desktopTarget + ".");
        bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(desktopTarget), desktopTarget);
        Debug.Log(LogPrefix + (ok ? "Active build target is now " : "Could not switch the active build target to ") + EditorUserBuildSettings.activeBuildTarget + ".");
        if (!ok && Application.isBatchMode) EditorApplication.Exit(1);
    }

    /// <summary>True when the Unity editor has the iOS Build Support module loaded and on disk.</summary>
    public static bool IsIosBuildSupportInstalled()
    {
        string detail;
        return IsIosBuildSupportInstalled(out detail);
    }

    static bool IsIosBuildSupportInstalled(out string detail)
    {
        string moduleFolder = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "iOSSupport");
        bool folderExists = Directory.Exists(moduleFolder);
        bool supportedByEditor = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS);
        detail = "module folder " + moduleFolder + " exists: " + folderExists + "; editor reports iOS as a supported build target: " + supportedByEditor;
        return folderExists && supportedByEditor;
    }

    // ------------------------------------------------------------------ player settings

    static bool ApplySettingsInternal()
    {
        // Brand new PNG files may not be in the asset database yet on the very first run.
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath) == null ||
            AssetDatabase.LoadAssetAtPath<Texture2D>(SplashAssetPath) == null)
        {
            AssetDatabase.Refresh();
        }

        // Import settings for the two branding textures: RGB, no alpha, no mipmaps, uncompressed.
        ConfigureBrandingTexture(IconAssetPath, 1024);
        ConfigureBrandingTexture(SplashAssetPath, 512);

        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath);
        if (icon == null)
        {
            Debug.LogError(LogPrefix + "App icon not found at " + IconAssetPath + ". No setting was changed.");
            return false;
        }
        Texture2D splash = AssetDatabase.LoadAssetAtPath<Texture2D>(SplashAssetPath);
        if (splash == null)
        {
            Debug.LogError(LogPrefix + "Splash image not found at " + SplashAssetPath + ". No setting was changed.");
            return false;
        }

        // ---- general player settings
        PlayerSettings.companyName = CompanyName;
        PlayerSettings.productName = ProductName;
        PlayerSettings.bundleVersion = BundleVersion;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleIdentifier);
        PlayerSettings.colorSpace = ColorSpace.Linear;

        // ---- iOS player settings: iPhone only, device SDK (arm64), automatic signing, full screen
        PlayerSettings.iOS.buildNumber = BuildNumber;
        PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneOnly;
        PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;
        PlayerSettings.iOS.requiresFullScreen = true;
        PlayerSettings.iOS.targetOSVersionString = RequestedMinimumOSVersion;

        // ---- landscape left + right only (the touch UI is laid out for landscape)
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        // ---- IL2CPP and Metal only (no OpenGL ES)
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.iOS, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.iOS, new[] { GraphicsDeviceType.Metal });

        // ---- XR/VR: the project has no XR plug-in package or loader. Keep the remaining VR switch off.
        PlayerSettings.enable360StereoCapture = false;

        // ---- app icon: every iPhone icon slot gets the 1024 px artwork, Unity resizes it per slot
        int iconSlots = 0;
        foreach (IconKind kind in Enum.GetValues(typeof(IconKind)))
        {
            int[] sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.iOS, kind);
            if (sizes == null || sizes.Length == 0) continue;
            var textures = new Texture2D[sizes.Length];
            for (int i = 0; i < textures.Length; i++) textures[i] = icon;
            PlayerSettings.SetIcons(NamedBuildTarget.iOS, textures, kind);
            iconSlots += sizes.Length;
        }

        // ---- launch screen: plain dark background + Splash_Dark.png
        PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
        PlayerSettings.iOS.SetiPadLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
        PlayerSettings.iOS.SetLaunchScreenImage(splash, iOSLaunchScreenImageType.iPhonePortraitImage);
        PlayerSettings.iOS.SetLaunchScreenImage(splash, iOSLaunchScreenImageType.iPhoneLandscapeImage);
        PlayerSettings.iOS.SetLaunchScreenImage(splash, iOSLaunchScreenImageType.iPadImage);

        // ---- ProjectSettings.asset: launch background colour, dark Unity splash, ASTC, no ARKit
        UnityEngine.Object[] settingsAssets = AssetDatabase.LoadAllAssetsAtPath(SettingsAssetPath);
        if (settingsAssets == null || settingsAssets.Length == 0)
        {
            Debug.LogError(LogPrefix + "Could not open " + SettingsAssetPath + ". No setting was changed.");
            return false;
        }
        var settings = new SerializedObject(settingsAssets[0]);
        SetColor(settings, "iOSLaunchScreenBackgroundColor", SplashBackgroundColor);
        SetColor(settings, "iOSLaunchScreeniPadBackgroundColor", SplashBackgroundColor);
        SetColor(settings, "m_SplashScreenBackgroundColor", SplashBackgroundColor);
        SetInt(settings, "iOSLaunchScreenFillPct", 100);
        SetInt(settings, "iOSLaunchScreeniPadFillPct", 100);
        SetInt(settings, "iOSLaunchScreenSize", 100);
        SetInt(settings, "iOSLaunchScreeniPadSize", 100);
        SetBool(settings, "iOSRequireARKit", false);
        bool astcSet = SetIosTextureCompressionAstc(settings);
        settings.ApplyModifiedPropertiesWithoutUndo();

        Color launchBackground = settings.FindProperty("iOSLaunchScreenBackgroundColor").colorValue;
        bool arkitRequired = settings.FindProperty("iOSRequireARKit").boolValue;
        AssetDatabase.SaveAssets();

        // ---- quality level "Mobile" (the desktop level "PC" and the current active level are not touched)
        TuneMobileQualityLevel();

        // ---- URP asset that the "Mobile" quality level uses
        TuneMobileRenderPipeline();

        // ---- read back what the editor now holds
        string minOS = PlayerSettings.iOS.targetOSVersionString;
        Debug.Log(LogPrefix + "Company / product: '" + PlayerSettings.companyName + "' / '" + PlayerSettings.productName + "'");
        Debug.Log(LogPrefix + "Bundle id: " + PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS) + ", version " + PlayerSettings.bundleVersion + " (" + PlayerSettings.iOS.buildNumber + ")");
        Debug.Log(LogPrefix + "Device: " + PlayerSettings.iOS.targetDevice + ", SDK: " + PlayerSettings.iOS.sdkVersion + ", min iOS: " + minOS + ", full screen: " + PlayerSettings.iOS.requiresFullScreen + ", automatic signing: " + PlayerSettings.iOS.appleEnableAutomaticSigning);
        if (minOS != RequestedMinimumOSVersion)
        {
            Debug.Log(LogPrefix + "Note: requested minimum iOS " + RequestedMinimumOSVersion + ", Unity " + Application.unityVersion + " supports " + minOS + " as the lowest value, so " + minOS + " is used. iPhone 15 Pro and newer ship with iOS 17 or later.");
        }
        Debug.Log(LogPrefix + "Orientation: " + PlayerSettings.defaultInterfaceOrientation + " (portrait " + PlayerSettings.allowedAutorotateToPortrait + ", upside down " + PlayerSettings.allowedAutorotateToPortraitUpsideDown + ", landscape left " + PlayerSettings.allowedAutorotateToLandscapeLeft + ", landscape right " + PlayerSettings.allowedAutorotateToLandscapeRight + ")");
        Debug.Log(LogPrefix + "Backend: " + PlayerSettings.GetScriptingBackend(NamedBuildTarget.iOS) + ", graphics APIs: " + string.Join(", ", Array.ConvertAll(PlayerSettings.GetGraphicsAPIs(BuildTarget.iOS), api => api.ToString())) + ", colour space: " + PlayerSettings.colorSpace);
        Debug.Log(LogPrefix + "Icons: " + iconSlots + " iPhone slots set to " + IconAssetPath + " (" + CountAssignedIcons() + " slots read back).");
        Debug.Log(LogPrefix + "Launch screen: image + background, background colour readback (" + launchBackground.r.ToString("0.000") + ", " + launchBackground.g.ToString("0.000") + ", " + launchBackground.b.ToString("0.000") + ", " + launchBackground.a.ToString("0.000") + ").");
        Debug.Log(LogPrefix + "Texture compression: " + (astcSet ? "ASTC is the default format for iPhone." : "ASTC was NOT set (property m_BuildTargetDefaultTextureCompressionFormat not found)."));
        Debug.Log(LogPrefix + "XR/VR: enable360StereoCapture = " + PlayerSettings.enable360StereoCapture + ", ARKit required = " + arkitRequired + ".");
        return true;
    }

    static int CountAssignedIcons()
    {
        int filled = 0;
        try
        {
            foreach (IconKind kind in Enum.GetValues(typeof(IconKind)))
            {
                Texture2D[] textures = PlayerSettings.GetIcons(NamedBuildTarget.iOS, kind);
                if (textures == null) continue;
                for (int i = 0; i < textures.Length; i++)
                {
                    if (textures[i] != null) filled++;
                }
            }
        }
        catch (Exception)
        {
            // Readback only; the YAML check after the run confirms the result.
        }
        return filled;
    }

    static void ConfigureBrandingTexture(string path, int maxSize)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
        if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
        if (importer.alphaSource != TextureImporterAlphaSource.None) { importer.alphaSource = TextureImporterAlphaSource.None; changed = true; }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
        if (importer.isReadable) { importer.isReadable = false; changed = true; }
        if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
        if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; changed = true; }
        if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
        if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }

        TextureImporterPlatformSettings iphone = importer.GetPlatformTextureSettings("iPhone");
        if (!iphone.overridden || iphone.maxTextureSize != maxSize || iphone.format != TextureImporterFormat.RGB24 || iphone.textureCompression != TextureImporterCompression.Uncompressed)
        {
            iphone.name = "iPhone";
            iphone.overridden = true;
            iphone.maxTextureSize = maxSize;
            iphone.format = TextureImporterFormat.RGB24;
            iphone.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(iphone);
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
            Debug.Log(LogPrefix + "Import settings updated for " + path + ".");
        }
    }

    // ------------------------------------------------------------------ ProjectSettings.asset helpers

    /// <summary>
    /// Sets the default texture compression format for iOS to ASTC (value 3) in
    /// m_BuildTargetDefaultTextureCompressionFormat. There is no public PlayerSettings.iOS API for this.
    /// </summary>
    static bool SetIosTextureCompressionAstc(SerializedObject settings)
    {
        SerializedProperty list = settings.FindProperty("m_BuildTargetDefaultTextureCompressionFormat");
        if (list == null || !list.isArray) return false;

        for (int i = 0; i < list.arraySize; i++)
        {
            SerializedProperty entry = list.GetArrayElementAtIndex(i);
            SerializedProperty target = entry.FindPropertyRelative("m_BuildTarget");
            if (target != null && target.stringValue == "iPhone")
            {
                WriteAstcFormat(entry);
                return true;
            }
        }

        // No iPhone entry yet (the project only has an Android entry): add one.
        list.InsertArrayElementAtIndex(list.arraySize);
        SerializedProperty added = list.GetArrayElementAtIndex(list.arraySize - 1);
        SerializedProperty addedTarget = added.FindPropertyRelative("m_BuildTarget");
        if (addedTarget == null) return false;
        addedTarget.stringValue = "iPhone";
        WriteAstcFormat(added);
        return true;
    }

    static void WriteAstcFormat(SerializedProperty entry)
    {
        SerializedProperty formats = entry.FindPropertyRelative("m_Formats");
        if (formats == null || !formats.isArray) return;
        formats.arraySize = 1;
        formats.GetArrayElementAtIndex(0).intValue = (int)TextureCompressionFormat.ASTC;
    }

    // ------------------------------------------------------------------ quality + URP

    static void TuneMobileQualityLevel()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(QualityAssetPath);
        if (assets == null || assets.Length == 0)
        {
            Debug.LogError(LogPrefix + "Could not open " + QualityAssetPath + ".");
            return;
        }
        var quality = new SerializedObject(assets[0]);
        SerializedProperty levels = quality.FindProperty("m_QualitySettings");
        if (levels == null || !levels.isArray)
        {
            Debug.LogError(LogPrefix + "Quality levels were not found in " + QualityAssetPath + ".");
            return;
        }

        for (int i = 0; i < levels.arraySize; i++)
        {
            SerializedProperty level = levels.GetArrayElementAtIndex(i);
            SerializedProperty levelName = level.FindPropertyRelative("name");
            if (levelName == null || levelName.stringValue != QualityLevelName) continue;

            SetRelativeValue(level, "vSyncCount", 0f);           // no vSync; MobilePerformance.cs sets 60 fps on the phone
            SetRelativeValue(level, "antiAliasing", 0f);         // MSAA is set on the URP asset (2x)
            SetRelativeValue(level, "shadows", 2f);              // main-light shadows stay on
            SetRelativeValue(level, "shadowResolution", 2f);     // High
            SetRelativeValue(level, "shadowDistance", 110f);     // v0.4.0: 110 m shadow range (3 cascades on the URP asset)
            SetRelativeValue(level, "pixelLightCount", 2f);
            SetRelativeValue(level, "anisotropicTextures", 1f);  // per-texture
            SetRelativeValue(level, "realtimeReflectionProbes", 1f); // v0.3.3: boulevard reflection probes
            SetRelativeValue(level, "softParticles", 0f);
            SetRelativeValue(level, "softVegetation", 0f);
            quality.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(assets[0]);
            AssetDatabase.SaveAssets();
            SerializedProperty savedLevel = levels.GetArrayElementAtIndex(i);
            Debug.Log(LogPrefix + "Quality level '" + QualityLevelName + "' tuned: " + DescribeLevel(savedLevel) + " The desktop quality level and the current quality level were not changed.");
            return;
        }

        Debug.LogWarning(LogPrefix + "Quality level '" + QualityLevelName + "' was not found in " + QualityAssetPath + ".");
    }

    static void TuneMobileRenderPipeline()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(MobileUrpAssetPath);
        if (assets == null || assets.Length == 0)
        {
            Debug.LogError(LogPrefix + "URP asset not found at " + MobileUrpAssetPath + ".");
            return;
        }
        var rp = new SerializedObject(assets[0]);

        // HDR stays ON. The scene uses Bloom with threshold 1.05 (neon signs glow above 1.0);
        // with HDR off the colour buffer clamps at 1.0 and the glow is lost. iPhone 15 Pro and newer handle it.
        // Set m_SupportsHDR to 0 in Mobile_RPAsset.asset to try without HDR (see BUILD-IOS.md).
        SetBool(rp, "m_SupportsHDR", true);
        SetNumber(rp, "m_HDRColorBufferPrecision", 0);       // 32 bit, the cheaper HDR buffer

        // v0.3.3: native render scale, 2x MSAA, depth texture for the water shader and SSAO.
        SetNumber(rp, "m_MSAA", 2);
        SetNumber(rp, "m_RenderScale", 1.0f);

        // v0.4.0: 110 m shadow range, 3 cascades (splits 0.14 / 0.42 stay as in the asset), 2048 px main-light shadow map, soft shadows, no extra shadow paths.
        SetNumber(rp, "m_ShadowDistance", 110f);
        SetNumber(rp, "m_ShadowCascadeCount", 3);
        SetNumber(rp, "m_MainLightShadowmapResolution", 2048);
        SetBool(rp, "m_AdditionalLightShadowsSupported", false);
        SetBool(rp, "m_SoftShadowsSupported", true);
        SetBool(rp, "m_SupportsLightCookies", false);
        SetBool(rp, "m_RequireDepthTexture", true);
        SetBool(rp, "m_RequireOpaqueTexture", false);

        rp.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(assets[0]);
        AssetDatabase.SaveAssets();
        Debug.Log(LogPrefix + "URP asset " + MobileUrpAssetPath + " tuned: HDR on (32 bit), MSAA 2x, render scale 1.0, shadow distance 110, 3 cascades, 2048 px shadow map, soft shadows on, depth texture on, extra-light shadows off, light cookies off.");
    }

    // ------------------------------------------------------------------ serialized property helpers

    static void SetNumber(SerializedObject so, string name, float value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p == null) { Debug.LogWarning(LogPrefix + "Property " + name + " was not found; skipped."); return; }
        ApplyNumber(p, name, value);
    }

    static void SetInt(SerializedObject so, string name, int value)
    {
        SetNumber(so, name, value);
    }

    static void SetBool(SerializedObject so, string name, bool value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p == null) { Debug.LogWarning(LogPrefix + "Property " + name + " was not found; skipped."); return; }
        if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value;
        else ApplyNumber(p, name, value ? 1f : 0f);
    }

    /// <summary>Writes a number into an Integer, Enum, Float or Boolean serialized property.</summary>
    static void ApplyNumber(SerializedProperty p, string name, float value)
    {
        switch (p.propertyType)
        {
            case SerializedPropertyType.Integer:
            case SerializedPropertyType.Enum:
                p.intValue = Mathf.RoundToInt(value);
                break;
            case SerializedPropertyType.Float:
                p.floatValue = value;
                break;
            case SerializedPropertyType.Boolean:
                p.boolValue = value > 0.5f;
                break;
            default:
                Debug.LogWarning(LogPrefix + "Property " + name + " has unsupported type " + p.propertyType + "; skipped.");
                break;
        }
    }

    static void SetRelativeValue(SerializedProperty parent, string name, float value)
    {
        SerializedProperty p = parent.FindPropertyRelative(name);
        if (p == null) { Debug.LogWarning(LogPrefix + "Property " + name + " was not found; skipped."); return; }
        ApplyNumber(p, name, value);
    }

    static string DescribeLevel(SerializedProperty level)
    {
        string[] names = { "vSyncCount", "antiAliasing", "shadows", "shadowResolution", "shadowDistance", "pixelLightCount", "anisotropicTextures", "realtimeReflectionProbes", "softParticles", "softVegetation" };
        string text = "";
        for (int i = 0; i < names.Length; i++)
        {
            SerializedProperty p = level.FindPropertyRelative(names[i]);
            if (p == null) continue;
            string value;
            if (p.propertyType == SerializedPropertyType.Float) value = p.floatValue.ToString("0.##");
            else if (p.propertyType == SerializedPropertyType.Boolean) value = p.boolValue.ToString();
            else value = p.intValue.ToString();
            text += names[i] + "=" + value + ", ";
        }
        return text.TrimEnd(',', ' ') + ".";
    }

    static void SetColor(SerializedObject so, string name, Color value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p == null) { Debug.LogWarning(LogPrefix + "Property " + name + " was not found; skipped."); return; }
        if (p.propertyType == SerializedPropertyType.Color)
        {
            p.colorValue = value;
            return;
        }
        SerializedProperty rgba = p.FindPropertyRelative("rgba");
        if (rgba != null)
        {
            Color32 c = value;
            uint packed = (uint)c.r | ((uint)c.g << 8) | ((uint)c.b << 16) | ((uint)c.a << 24);
            rgba.longValue = packed;
        }
        else
        {
            Debug.LogWarning(LogPrefix + "Property " + name + " is not a colour; skipped.");
        }
    }

    // ------------------------------------------------------------------ Xcode project export

    static bool BuildXcodeProjectInternal()
    {
        string moduleDetail;
        if (!IsIosBuildSupportInstalled(out moduleDetail))
        {
            Debug.LogError(LogPrefix + "The iOS Build Support module is not installed for Unity " + Application.unityVersion + " (" + moduleDetail + "). " +
                "Install it in Unity Hub: Installs > " + Application.unityVersion + " > Add modules > iOS Build Support. Then run the export again. No files were built.");
            return false;
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            Debug.LogError(LogPrefix + "Scene " + ScenePath + " was not found. No files were built.");
            return false;
        }

        // Always write the current settings first so the export cannot pick up stale values.
        if (!ApplySettingsInternal())
        {
            Debug.LogError(LogPrefix + "The iPhone settings could not be applied, so the export was stopped. No files were built.");
            return false;
        }

        string projectRoot = Path.GetDirectoryName(Application.dataPath);
        string outputDirectory = Path.Combine(projectRoot, "Builds", "iOS");
        string projectFile = Path.Combine(outputDirectory, "Unity-iPhone.xcodeproj", "project.pbxproj");

        BuildTarget previousTarget = EditorUserBuildSettings.activeBuildTarget;
        bool restoreTarget = false;
        bool succeeded = false;

        try
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                Debug.Log(LogPrefix + "Switching the active build target to iOS for the export (current: " + previousTarget + ").");
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS))
                {
                    Debug.LogError(LogPrefix + "Could not switch the active build target to iOS, so the Xcode project was not exported. The active build target is still " + EditorUserBuildSettings.activeBuildTarget + ".");
                    return false;
                }
            }
            restoreTarget = previousTarget != BuildTarget.iOS;

            Directory.CreateDirectory(outputDirectory);
            Debug.Log(LogPrefix + "Exporting the Xcode project: scene " + ScenePath + " only, output " + outputDirectory + ", development build off, script debugging off.");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputDirectory,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null)
            {
                Debug.LogError(LogPrefix + "Xcode project export failed: BuildPipeline.BuildPlayer returned no report.");
                return false;
            }

            BuildSummary summary = report.summary;
            bool projectExists = File.Exists(projectFile);
            if (summary.result == BuildResult.Succeeded && projectExists)
            {
                Debug.Log(LogPrefix + "Xcode project exported to " + outputDirectory + " (result: " + summary.result + ", errors: " + summary.totalErrors + ", warnings: " + summary.totalWarnings + ", size: " + (summary.totalSize / (1024f * 1024f)).ToString("0.0") + " MB, time: " + summary.totalTime.TotalSeconds.ToString("0") + " s).");
                succeeded = true;
            }
            else
            {
                Debug.LogError(LogPrefix + "Xcode project export failed: result " + summary.result + ", errors: " + summary.totalErrors + ", Unity-iPhone.xcodeproj present: " + projectExists + ". See the first build error above in this log.");
            }
        }
        catch (BuildFailedException e)
        {
            Debug.LogError(LogPrefix + "Xcode project export failed: " + e.Message);
        }
        catch (Exception e)
        {
            Debug.LogError(LogPrefix + "Xcode project export failed with an unexpected error: " + e.Message);
            Debug.LogException(e);
        }
        finally
        {
            if (restoreTarget && EditorUserBuildSettings.activeBuildTarget != previousTarget)
            {
                Debug.Log(LogPrefix + "Restoring the active build target to " + previousTarget + ".");
                bool restored = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(previousTarget), previousTarget);
                Debug.Log(LogPrefix + (restored ? "Active build target restored to " : "Could not restore the active build target to ") + EditorUserBuildSettings.activeBuildTarget + ".");
            }
        }

        return succeeded;
    }
}
