using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// v0.3.5 look + street-detail pass on top of V034Builder. Every step is a public static method
/// (run with: unity command script run --file Assets/ViceCity/Editor/V035Builder.cs --entry V035Builder.Step).
///   PackPBR   : CC0 Poly Haven / ambientCG maps -> R=metallic G=AO A=smoothness (inverted roughness) *_G.png
///   Materials : V035 URP materials (CC0 PBR, decals, glass, interiors, neon, fabrics)
///   Wear      : CC0 sets on M_Asphalt / MI_Paving / M_Sand, facade + storefront detail normals
///   Detail    : raised curbs + gutters, road decals, lamp posts + glow, bollards, utility boxes,
///               cafe strip, boardwalk + showers, recessed storefronts + interiors + awnings,
///               rooftop HVAC / parapets, neon blade signs + halos, 5 hero facade modules
///   IOSApply  : ASTC 6x6 albedo / ASTC 4x4 normal guardrails (1K road+buildings, 2K hero car + character)
/// </summary>
public static class V035Builder
{
    public const string Root = "Assets/ViceCity";
    public const string V035 = Root + "/V035";
    public const string TexDir = Root + "/Textures/V035";
    public const string Cc0 = TexDir + "/CC0";
    public const string FacadeN = TexDir + "/FacadeN";
    public const string MatDir = V035 + "/Materials";
    public const string MeshDir = V035 + "/Meshes";
    public const string ScenePath = "Assets/Scenes/ViceCity.unity";
    public const string DetailRootName = "Ocean Drive Detail (v0.3.5)";

    const float ZStart = -134f, ZEnd = 278f;
    const float SidewalkY = 0.18f;

    // ------------------------------------------------------------------ generic helpers
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static Scene OpenScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        return scene;
    }

    static void SaveScene(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static Texture2D Tex(string path)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (t == null) Debug.LogWarning("[V035] texture missing: " + path);
        return t;
    }

    static Material Mat(string path)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) Debug.LogWarning("[V035] material missing: " + path);
        return m;
    }

    static Material SaveMat(Material m, string dir, string name)
    {
        EnsureFolder(dir);
        string path = dir + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(m, existing);
            existing.name = name;
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(m);
            return existing;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material NewLit(string name, string dir, Color? baseColor = null, float metallic = 0f, float smoothness = 0.4f,
                           Texture2D baseMap = null, Texture2D normalMap = null, Texture2D maskMap = null,
                           Texture2D emissionMap = null, Color? emission = null, bool twoSided = false, Vector2? tiling = null, float bumpScale = 1f)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name = name;
        Color bc = baseColor ?? Color.white; bc.a = 1f;
        mat.SetColor("_BaseColor", bc);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        if (baseMap != null) { mat.SetTexture("_BaseMap", baseMap); mat.SetTextureScale("_BaseMap", tiling ?? Vector2.one); }
        if (normalMap != null)
        {
            mat.SetTexture("_BumpMap", normalMap);
            mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTextureScale("_BumpMap", tiling ?? Vector2.one);
        }
        if (maskMap != null)
        {
            mat.SetTexture("_MetallicGlossMap", maskMap);
            mat.SetFloat("_Metallic", 1f);
            mat.SetFloat("_Smoothness", 1f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTextureScale("_MetallicGlossMap", tiling ?? Vector2.one);
        }
        if (emissionMap != null)
        {
            mat.SetTexture("_EmissionMap", emissionMap);
            mat.SetColor("_EmissionColor", emission ?? new Color(1.8f, 1.8f, 1.8f));
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
        }
        if (twoSided) mat.SetFloat("_Cull", 0f);
        mat.enableInstancing = true;
        return SaveMat(mat, dir, name);
    }

    static Material NewTransparent(string name, string dir, Texture2D tex, Color tint, float alpha, float metallic, float smoothness, float bumpScale = 1f)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name = name;
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", 5f);
        mat.SetFloat("_DstBlend", 10f);
        mat.SetFloat("_SrcBlendAlpha", 5f);
        mat.SetFloat("_DstBlendAlpha", 10f);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_BlendModePreserveSpecular", 0f);
        mat.SetFloat("_ReceiveShadows", 1f);
        Color c = tint; c.a = alpha;
        mat.SetColor("_BaseColor", c);
        mat.SetColor("_Color", c);
        if (tex != null) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", Vector2.one); }
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetOverrideTag("Queue", "Transparent");
        mat.renderQueue = 3000;
        mat.enableInstancing = true;
        return SaveMat(mat, dir, name);
    }

    static Material NewAdditive(string name, string dir, Texture2D tex, Color color, float intensity)
    {
        var mat = new Material(Shader.Find("ViceCity/Sign"));
        mat.name = name;
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
        mat.enableInstancing = true;
        return SaveMat(mat, dir, name);
    }

    // ------------------------------------------------------------------ 1) CC0 roughness -> Metallic(R)/AO(G)/Smoothness(A) packer
    /// <summary>
    /// URP Lit reads Smoothness (white = glossy) from _MetallicGlossMap alpha, while Poly Haven and
    /// ambientCG ship Roughness (white = rough). This reads the CC0 maps and writes &lt;set&gt;_G.png with
    /// R = metallic, G = AO, B = 0, A = 1 - roughness. Edit-ready, no external tool.
    /// </summary>
    public static void PackPBR()
    {
        EnsureFolder(V035); EnsureFolder(TexDir); EnsureFolder(Cc0);
        string[] sets = { "worn_asphalt", "concrete_pavement", "brushed_concrete", "white_stucco", "coast_sand_01", "Asphalt033", "Ground054" };
        int packed = 0;
        foreach (string s in sets)
        {
            string rough = FirstFile(Cc0 + "/" + s + "_Rough.png", Cc0 + "/" + s + "_Roughness.jpg");
            if (rough == null) { Debug.LogWarning("[V035] no roughness map for " + s); continue; }
            Texture2D tRough = LoadReadable(rough);
            if (tRough == null) { Debug.LogWarning("[V035] cannot read " + rough); continue; }
            Texture2D tAO = LoadReadable(FirstFile(Cc0 + "/" + s + "_AO.png", Cc0 + "/" + s + "_Color.png"));
            Texture2D tMetal = LoadReadable(Cc0 + "/" + s + "_Metal.png");
            int w = tRough.width, h = tRough.height;
            Color[] pr = tRough.GetPixels();
            Color[] pao = tAO != null ? Resample(tAO, w, h) : null;
            Color[] pm = tMetal != null ? Resample(tMetal, w, h) : null;
            var outp = new Color[w * h];
            for (int i = 0; i < outp.Length; i++)
            {
                float roughV = pr[i].grayscale;
                float smooth = Mathf.Clamp01(1f - roughV);
                float met = pm != null ? pm[i].grayscale : 0f;
                float ao = pao != null ? pao[i].grayscale : 1f;
                outp[i] = new Color(met, ao, 0f, smooth);
            }
            var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            outTex.SetPixels(outp);
            outTex.Apply();
            File.WriteAllBytes(Cc0 + "/" + s + "_G.png", outTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(outTex);
            UnityEngine.Object.DestroyImmediate(tRough);
            if (tAO != null) UnityEngine.Object.DestroyImmediate(tAO);
            if (tMetal != null) UnityEngine.Object.DestroyImmediate(tMetal);
            packed++;
        }
        AssetDatabase.Refresh();
        Debug.Log("[V035] PackPBR: packed " + packed + "/" + sets.Length + " sets (R=metallic G=AO A=1-roughness)");
    }

    static string FirstFile(params string[] paths)
    {
        foreach (var p in paths) if (File.Exists(p)) return p;
        return null;
    }

    static Texture2D LoadReadable(string path)
    {
        try
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            return t.LoadImage(File.ReadAllBytes(path)) ? t : null;
        }
        catch (Exception) { return null; }
    }

    static Color[] Resample(Texture2D src, int w, int h)
    {
        if (src.width == w && src.height == h) return src.GetPixels();
        var outp = new Color[w * h];
        Color[] sp = src.GetPixels();
        for (int y = 0; y < h; y++)
        {
            int sy = Mathf.Min(src.height - 1, y * src.height / h);
            for (int x = 0; x < w; x++) outp[y * w + x] = sp[sy * src.width + Mathf.Min(src.width - 1, x * src.width / w)];
        }
        return outp;
    }

    // ------------------------------------------------------------------ texture import (V035 + iOS guardrails)
    static void SetTexture(string path, int maxSize, bool isNormal, bool linear, TextureWrapMode wrap, bool alphaTransparency)
    {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        bool dirty = false;
        var wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (imp.textureType != wantType) { imp.textureType = wantType; dirty = true; }
        bool wantSrgb = !(isNormal || linear);
        if (imp.sRGBTexture != wantSrgb) { imp.sRGBTexture = wantSrgb; dirty = true; }
        if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; dirty = true; }
        if (imp.maxTextureSize != maxSize) { imp.maxTextureSize = maxSize; dirty = true; }
        if (imp.wrapMode != wrap) { imp.wrapMode = wrap; dirty = true; }
        if (imp.alphaIsTransparency != alphaTransparency) { imp.alphaIsTransparency = alphaTransparency; dirty = true; }
        if (imp.textureCompression != TextureImporterCompression.Compressed) { imp.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
        string ext = Path.GetExtension(path).ToLowerInvariant();
        var wantFormat = ext == ".jpg" ? TextureImporterFormat.ASTC_6x6 : (isNormal ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6);
        if (isNormal && ext == ".jpg") wantFormat = TextureImporterFormat.ASTC_4x4;
        var ios = imp.GetPlatformTextureSettings("iPhone");
        if (!ios.overridden || ios.format != wantFormat || ios.maxTextureSize != maxSize)
        {
            ios.overridden = true; ios.name = "iPhone"; ios.format = wantFormat; ios.maxTextureSize = maxSize;
            ios.compressionQuality = 50; imp.SetPlatformTextureSettings(ios); dirty = true;
        }
        if (dirty) imp.SaveAndReimport();
    }

    static void ImportTextureFolder(string folder, int maxSize, bool allowLarger)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string f = Path.GetFileNameWithoutExtension(path);
            bool isN = f.EndsWith("_N") || f.EndsWith("_DetailN") || f.EndsWith("_NormalGL");
            bool linear = f.EndsWith("_G") || f.EndsWith("_AO") || f.EndsWith("_Rough") || f.EndsWith("_Roughness") || f.EndsWith("_Metal") || f.EndsWith("_Cookie") || f.EndsWith("_E") || f.EndsWith("_Emission") || f.EndsWith("_R");
            bool decal = f.StartsWith("T_Decal_");
            bool sprite = f.StartsWith("T_Neon_Halo") || f.StartsWith("T_Glow_Soft") || f.StartsWith("T_Headlight") || f.StartsWith("T_SmokePuff") || f.StartsWith("T_SkidMark");
            bool interior = f.StartsWith("T_Interior_");
            var wrap = (decal || sprite || interior) ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            SetTexture(path, maxSize, isN, linear, wrap, decal || sprite);
        }
    }

    public static void ImportV035Textures()
    {
        EnsureFolder(V035); EnsureFolder(TexDir);
        int before = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
        {
            if (AssetDatabase.GUIDToAssetPath(guid).Contains("/CC0/")) before++;
        }
        // all V035 textures: 1024 cap; folder scan skips CC0 only for the clamp/linear naming (handled in same rules)
        ImportTextureFolder(TexDir, 1024, false);
        Debug.Log("[V035] V035 texture import settings applied (CC0 files=" + before + ")");
    }

    /// <summary>iOS guardrails: ASTC 6x6 albedo, ASTC 4x4 normal maps; 1024 for road/building maps, 2048 for hero car + character.</summary>
    public static void IOSApply()
    {
        // 1K groups: road, decals, props, facades, storefronts, etc.
        string[] groups1k = { TexDir, Root + "/Textures/Ground", Root + "/Textures/Facades", Root + "/Textures/Storefronts", Root + "/Textures/Photo", Root + "/Textures/Procedural", Root + "/Textures/Awnings", Root + "/Textures/Signs", Root + "/Textures/Skyline", Root + "/Textures/Sky", Root + "/Textures/V034", Root + "/V034/Textures", Root + "/Resources/Loading" };
        foreach (string g in groups1k) ImportTextureFolder(g, 1024, false);
        // 2K groups: hero car + character. Albedo/gloss 6x6, normal maps 4x4.
        string[] groups2k = { "Assets/SportCar/Models/SportCar_3/Normal/Textures", "Assets/SportCar/Textures", "Assets/GamedevDreamer/Controller/ThirdPersonController/Character/Textures" };
        foreach (string g in groups2k)
        {
            if (!AssetDatabase.IsValidFolder(g)) { Debug.LogWarning("[V035] missing 2K texture folder " + g); continue; }
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { g }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;
                bool isN = imp.textureType == TextureImporterType.NormalMap;
                var ios = imp.GetPlatformTextureSettings("iPhone");
                var wantFmt = isN ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
                bool dirty = false;
                if (imp.maxTextureSize != 2048) { imp.maxTextureSize = 2048; dirty = true; }
                if (!ios.overridden || ios.format != wantFmt || ios.maxTextureSize != 2048)
                {
                    ios.overridden = true; ios.name = "iPhone"; ios.format = wantFmt; ios.maxTextureSize = 2048; ios.compressionQuality = 50;
                    imp.SetPlatformTextureSettings(ios); dirty = true;
                }
                if (dirty) imp.SaveAndReimport();
            }
        }
        Debug.Log("[V035] iOS import guardrails applied: 1K road/building ASTC 6x6 (+ASTC 4x4 normals), 2K hero car + character");
    }

    // ------------------------------------------------------------------ 2) materials
    public static void Materials()
    {
        EnsureFolder(V035); EnsureFolder(MatDir); EnsureFolder(MeshDir);
        EnsureFolder(MatDir + "/CC0"); EnsureFolder(MatDir + "/Decals"); EnsureFolder(MatDir + "/Props"); EnsureFolder(MatDir + "/Street"); EnsureFolder(MatDir + "/Neon"); EnsureFolder(MatDir + "/Facade");

        // ---- CC0 PBR (Poly Haven / ambientCG 1K, packed mask)
        NewLit("V035_Asphalt", MatDir + "/CC0", baseMap: Tex(Cc0 + "/worn_asphalt_BC.png"), normalMap: Tex(Cc0 + "/worn_asphalt_N.png"), maskMap: Tex(Cc0 + "/worn_asphalt_G.png"), bumpScale: 1.0f);
        NewLit("V035_Pavement", MatDir + "/CC0", baseMap: Tex(Cc0 + "/concrete_pavement_BC.png"), normalMap: Tex(Cc0 + "/concrete_pavement_N.png"), maskMap: Tex(Cc0 + "/concrete_pavement_G.png"), bumpScale: 1.0f);
        NewLit("V035_CurbConcrete", MatDir + "/CC0", baseMap: Tex(Cc0 + "/brushed_concrete_BC.png"), normalMap: Tex(Cc0 + "/brushed_concrete_N.png"), maskMap: Tex(Cc0 + "/brushed_concrete_G.png"), baseColor: new Color(0.86f, 0.85f, 0.82f, 1f), bumpScale: 1.0f);
        NewLit("V035_GutterDark", MatDir + "/CC0", baseMap: Tex(Cc0 + "/brushed_concrete_BC.png"), normalMap: Tex(Cc0 + "/brushed_concrete_N.png"), maskMap: Tex(Cc0 + "/brushed_concrete_G.png"), baseColor: new Color(0.34f, 0.34f, 0.33f, 1f), bumpScale: 1.0f);
        NewLit("V035_Sand", MatDir + "/CC0", baseMap: Tex(Cc0 + "/coast_sand_01_BC.png"), normalMap: Tex(Cc0 + "/coast_sand_01_N.png"), maskMap: Tex(Cc0 + "/coast_sand_01_G.png"), bumpScale: 1.0f);
        NewLit("V035_CrackedAsphalt", MatDir + "/CC0", baseMap: Tex(Cc0 + "/Asphalt033_Color.jpg"), normalMap: Tex(Cc0 + "/Asphalt033_NormalGL.jpg"), maskMap: Tex(Cc0 + "/Asphalt033_G.png"), bumpScale: 1.0f);
        Texture2D stuccoBC = Tex(Cc0 + "/white_stucco_BC.png"), stuccoN = Tex(Cc0 + "/white_stucco_N.png"), stuccoG = Tex(Cc0 + "/white_stucco_G.png");
        NewLit("V035_Stucco_Cream", MatDir + "/Facade", baseColor: new Color(0.96f, 0.91f, 0.80f, 1f), baseMap: stuccoBC, normalMap: stuccoN, maskMap: stuccoG);
        NewLit("V035_Stucco_Coral", MatDir + "/Facade", baseColor: new Color(0.93f, 0.42f, 0.34f, 1f), baseMap: stuccoBC, normalMap: stuccoN, maskMap: stuccoG);
        NewLit("V035_Stucco_Mint", MatDir + "/Facade", baseColor: new Color(0.60f, 0.86f, 0.78f, 1f), baseMap: stuccoBC, normalMap: stuccoN, maskMap: stuccoG);
        NewLit("V035_Stucco_Pink", MatDir + "/Facade", baseColor: new Color(0.95f, 0.66f, 0.72f, 1f), baseMap: stuccoBC, normalMap: stuccoN, maskMap: stuccoG);
        NewLit("V035_Stucco_White", MatDir + "/Facade", baseColor: new Color(0.97f, 0.96f, 0.93f, 1f), baseMap: stuccoBC, normalMap: stuccoN, maskMap: stuccoG);

        // ---- props / street metals / fabrics
        NewLit("V035_MetalDark", MatDir + "/Props", baseColor: new Color(0.09f, 0.10f, 0.11f, 1f), metallic: 0.8f, smoothness: 0.52f);
        NewLit("V035_MetalGrey", MatDir + "/Props", baseColor: new Color(0.46f, 0.48f, 0.50f, 1f), metallic: 0.65f, smoothness: 0.48f);
        NewLit("V035_Chrome", MatDir + "/Props", baseColor: new Color(0.78f, 0.80f, 0.82f, 1f), metallic: 0.95f, smoothness: 0.82f);
        NewLit("V035_UtilityBox", MatDir + "/Props", baseColor: new Color(0.36f, 0.42f, 0.38f, 1f), metallic: 0.35f, smoothness: 0.36f);
        NewLit("V035_Wood", MatDir + "/Props", baseColor: new Color(0.42f, 0.26f, 0.14f, 1f), smoothness: 0.24f);
        NewLit("V035_WoodSlat", MatDir + "/Props", baseColor: new Color(0.50f, 0.36f, 0.22f, 1f), smoothness: 0.20f);
        NewLit("V035_RubberBlack", MatDir + "/Props", baseColor: new Color(0.05f, 0.05f, 0.055f, 1f), smoothness: 0.30f);
        NewLit("V035_VelvetRed", MatDir + "/Props", baseColor: new Color(0.45f, 0.04f, 0.08f, 1f), smoothness: 0.12f);
        NewLit("V035_LeafGreen", MatDir + "/Props", baseColor: new Color(0.14f, 0.34f, 0.12f, 1f), smoothness: 0.30f, twoSided: true);
        NewLit("V035_Terracotta", MatDir + "/Props", baseColor: new Color(0.62f, 0.30f, 0.18f, 1f), smoothness: 0.22f);
        NewLit("V035_MenuWhite", MatDir + "/Props", baseColor: new Color(0.88f, 0.86f, 0.80f, 1f), smoothness: 0.30f, twoSided: true);
        NewLit("V035_Awning_Cream", MatDir + "/Props", baseColor: new Color(0.93f, 0.89f, 0.80f, 1f), smoothness: 0.08f, twoSided: true);
        NewLit("V035_Awning_Coral", MatDir + "/Props", baseColor: new Color(0.86f, 0.24f, 0.20f, 1f), smoothness: 0.08f, twoSided: true);
        NewLit("V035_Awning_Teal", MatDir + "/Props", baseColor: new Color(0.10f, 0.52f, 0.56f, 1f), smoothness: 0.08f, twoSided: true);
        NewLit("V035_Awning_Pink", MatDir + "/Props", baseColor: new Color(0.88f, 0.42f, 0.58f, 1f), smoothness: 0.08f, twoSided: true);
        NewLit("V035_Fabric_Cream", MatDir + "/Props", baseColor: new Color(0.94f, 0.91f, 0.84f, 1f), smoothness: 0.07f, twoSided: true);
        NewLit("V035_Fabric_Teal", MatDir + "/Props", baseColor: new Color(0.08f, 0.50f, 0.55f, 1f), smoothness: 0.07f, twoSided: true);
        NewLit("V035_Fabric_Coral", MatDir + "/Props", baseColor: new Color(0.88f, 0.30f, 0.24f, 1f), smoothness: 0.07f, twoSided: true);
        NewLit("V035_Fabric_Pink", MatDir + "/Props", baseColor: new Color(0.90f, 0.45f, 0.60f, 1f), smoothness: 0.07f, twoSided: true);
        NewLit("V035_BinTeal", MatDir + "/Props", baseColor: new Color(0.06f, 0.40f, 0.44f, 1f), metallic: 0.2f, smoothness: 0.45f);
        NewLit("V035_BinCoral", MatDir + "/Props", baseColor: new Color(0.80f, 0.30f, 0.22f, 1f), metallic: 0.2f, smoothness: 0.45f);

        // ---- glass, frames, interiors
        NewLit("V035_GlassDarkReflective", MatDir + "/Facade", baseColor: new Color(0.03f, 0.05f, 0.07f, 1f), metallic: 0.92f, smoothness: 0.97f);
        NewTransparent("V035_GlassStorefront", MatDir + "/Facade", null, new Color(0.10f, 0.14f, 0.15f, 1f), 0.32f, 0.0f, 0.965f);
        NewLit("V035_FrameDark", MatDir + "/Facade", baseColor: new Color(0.10f, 0.09f, 0.085f, 1f), metallic: 0.55f, smoothness: 0.55f);
        NewLit("V035_Interior_Bar", MatDir + "/Facade", baseMap: Tex(TexDir + "/T_Interior_Bar.png"), emissionMap: Tex(TexDir + "/T_Interior_Bar.png"), emission: new Color(2.1f, 1.8f, 1.5f, 1f), smoothness: 0.2f, bumpScale: 1f);
        NewLit("V035_Interior_Cafe", MatDir + "/Facade", baseMap: Tex(TexDir + "/T_Interior_Cafe.png"), emissionMap: Tex(TexDir + "/T_Interior_Cafe.png"), emission: new Color(1.95f, 1.75f, 1.45f, 1f), smoothness: 0.2f);
        NewLit("V035_Interior_Shop", MatDir + "/Facade", baseMap: Tex(TexDir + "/T_Interior_Shop.png"), emissionMap: Tex(TexDir + "/T_Interior_Shop.png"), emission: new Color(1.75f, 1.68f, 1.58f, 1f), smoothness: 0.2f);

        // ---- emissive neon tubes + lamp lens
        NewLit("V035_NeonPink", MatDir + "/Neon", baseColor: new Color(0.20f, 0.03f, 0.10f, 1f), smoothness: 0.6f, emission: new Color(4.2f, 0.55f, 2.3f, 1f));
        NewLit("V035_NeonCyan", MatDir + "/Neon", baseColor: new Color(0.03f, 0.16f, 0.20f, 1f), smoothness: 0.6f, emission: new Color(0.45f, 3.0f, 4.0f, 1f));
        NewLit("V035_NeonWarm", MatDir + "/Neon", baseColor: new Color(0.20f, 0.12f, 0.04f, 1f), smoothness: 0.6f, emission: new Color(4.4f, 2.6f, 1.1f, 1f));
        NewLit("V035_LampLens", MatDir + "/Neon", baseColor: new Color(1f, 0.92f, 0.78f, 1f), smoothness: 0.8f, emission: new Color(4.0f, 3.1f, 2.0f, 1f));

        // ---- decals (alpha blended URP Lit)
        NewTransparent("V035_Decal_TarCrack", MatDir + "/Decals", Tex(TexDir + "/T_Decal_TarCrack.png"), new Color(0.05f, 0.05f, 0.055f, 1f), 0.88f, 0.0f, 0.30f);
        NewTransparent("V035_Decal_RepairPatch", MatDir + "/Decals", Tex(TexDir + "/T_Decal_RepairPatch.png"), new Color(0.50f, 0.50f, 0.52f, 1f), 0.80f, 0.0f, 0.22f);
        NewTransparent("V035_Decal_Crosswalk", MatDir + "/Decals", Tex(TexDir + "/T_Decal_Crosswalk.png"), Color.white, 0.80f, 0.0f, 0.32f);
        NewTransparent("V035_Decal_OilParked", MatDir + "/Decals", Tex(TexDir + "/T_Decal_OilParked.png"), Color.white, 0.62f, 0.0f, 0.55f);
        NewTransparent("V035_Decal_PuddleMirror", MatDir + "/Decals", Tex(TexDir + "/T_Decal_PuddleMirror.png"), new Color(0.06f, 0.07f, 0.085f, 1f), 0.34f, 0.0f, 0.87f);
        NewTransparent("V035_Decal_SandDrift", MatDir + "/Decals", Tex(TexDir + "/T_Decal_SandDrift.png"), Color.white, 0.96f, 0.0f, 0.08f);
        // additive VCSign glow decals (lamp ground glow + neon halos)
        NewAdditive("V035_GlowWarm", MatDir + "/Decals", Tex(TexDir + "/T_Glow_Soft.png"), new Color(0.95f, 0.72f, 0.42f, 1f), 0.85f);
        NewAdditive("V035_GlowPink", MatDir + "/Decals", Tex(TexDir + "/T_Neon_Halo.png"), new Color(1.0f, 0.32f, 0.70f, 1f), 0.85f);
        NewAdditive("V035_GlowCyan", MatDir + "/Decals", Tex(TexDir + "/T_Neon_Halo.png"), new Color(0.30f, 0.82f, 1.0f, 1f), 0.85f);
        NewAdditive("V035_GlowLamp", MatDir + "/Decals", Tex(TexDir + "/T_Glow_Soft.png"), new Color(1.0f, 0.85f, 0.62f, 1f), 0.55f);

        AssetDatabase.SaveAssets();
        // v0.3.4 gutter puddles were too bright / flat cyan: make them a subtle dark wet film
        var oldPuddle = Mat(Root + "/V034/Materials/Decals/V034_Decal_Puddle.mat");
        if (oldPuddle != null)
        {
            Color pc = new Color(0.07f, 0.085f, 0.10f, 0.22f);
            oldPuddle.SetColor("_BaseColor", pc);
            oldPuddle.SetColor("_Color", pc);
            oldPuddle.SetFloat("_Smoothness", 0.85f);
            oldPuddle.SetFloat("_Metallic", 0.0f);
            EditorUtility.SetDirty(oldPuddle);
        }
        Debug.Log("[V035] materials done");
    }

    // ------------------------------------------------------------------ 3) CC0 on existing road / paving / sand + facade detail normals
    static void SetTiling(Material m, float t)
    {
        var v = new Vector2(t, t);
        foreach (string p in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap" }) if (m.HasProperty(p)) m.SetTextureScale(p, v);
    }

    static void ApplyPBROn(Material m, string set, float tiling, float bump, bool setBase = false)
    {
        if (m == null) return;
        var bc = Tex(Cc0 + "/" + set + "_BC.png");
        var n = Tex(Cc0 + "/" + set + "_N.png");
        var g = Tex(Cc0 + "/" + set + "_G.png");
        if (bc == null || n == null || g == null) { Debug.LogWarning("[V035] CC0 set incomplete: " + set); return; }
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", bc);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", bc);
        if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", n);
        if (m.HasProperty("_MetallicGlossMap")) m.SetTexture("_MetallicGlossMap", g);
        SetTiling(m, tiling);
        m.SetFloat("_BumpScale", bump);
        m.SetFloat("_Metallic", 1f);
        m.SetFloat("_Smoothness", 1f);
        if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1f);
        m.EnableKeyword("_NORMALMAP");
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
    }

    public static void Wear()
    {
        var envMat = Root + "/Materials/Environment/";
        // roads: Poly Haven worn_asphalt (4 m tile, UVs in metres)
        ApplyPBROn(Mat(envMat + "M_Asphalt.mat"), "worn_asphalt", 0.25f, 1.05f);
        // sidewalks: Poly Haven concrete_pavement (2 m tile)
        ApplyPBROn(Mat(envMat + "MI_Paving.mat"), "concrete_pavement", 0.5f, 1.0f);
        // beach sand: Poly Haven coast_sand_01 (4 m tile)
        ApplyPBROn(Mat(envMat + "M_Sand.mat"), "coast_sand_01", 0.25f, 1.0f);

        // facade + storefront detail normals derived from the real BC maps (recessed windows/joints)
        int facades = 0, trimmed = 0;
        string[] dirs = { Root + "/Textures/Facades", Root + "/Textures/Storefronts" };
        foreach (string guid in AssetDatabase.FindAssets("MI_ t:Material", new[] { envMat }))
        {
            string mp = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null || !m.HasProperty("_BaseMap")) continue;
            var bt = m.GetTexture("_BaseMap") as Texture2D;
            if (bt == null) continue;
            string dnp = FacadeN + "/" + bt.name + "_DetailN.png";
            var dn = AssetDatabase.LoadAssetAtPath<Texture2D>(dnp);
            if (dn == null) continue;
            var existingN = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") as Texture2D : null;
            if (existingN == dn) continue;
            m.SetTexture("_BumpMap", dn);
            m.SetFloat("_BumpScale", 1.25f);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            facades++;
        }
        // stucco trims: keep the generated stucco PBR, raise bump for the CC0-like relief
        foreach (string n in new[] { "MI_Stucco_Coral", "MI_Stucco_Peach", "MI_Stucco_Turquoise", "MI_Stucco_Mint", "MI_Stucco_Yellow", "MI_Stucco_Cream", "MI_Stucco_Pink", "MI_Stucco_White", "MI_Stucco_Trim", "MI_Stucco_Roof" })
        {
            var m = Mat(envMat + n + ".mat");
            if (m == null) continue;
            m.SetFloat("_BumpScale", 1.25f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            trimmed++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[V035] Wear: CC0 road/paving/sand wired; facade+storefront detail normals=" + facades + " stucco=" + trimmed);
    }

    // ------------------------------------------------------------------ geometry accumulator
    class Geo
    {
        public string name;
        public bool castShadows = true, receiveShadows = true;
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Material> mats = new List<Material>();
        readonly List<List<int>> tris = new List<List<int>>();

        public int Sub(Material m)
        {
            int i = mats.IndexOf(m);
            if (i >= 0) return i;
            mats.Add(m); tris.Add(new List<int>());
            return mats.Count - 1;
        }

        public void Tri(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            Vector3 nn = Vector3.Cross(b - a, c - a);
            Vector3[] ps = { a, b, c }; Vector2[] us = { ua, ub, uc };
            if (Vector3.Dot(nn, outward) < 0) { var tp = b; b = c; c = tp; var tu = ub; ub = uc; uc = tu; nn = -nn; }
            int sub = Sub(m); int i0 = v.Count; var tn = nn.sqrMagnitude > 1e-12f ? nn.normalized : Vector3.up;
            v.Add(a); n.Add(tn); uv.Add(ua); v.Add(b); n.Add(tn); uv.Add(ub); v.Add(c); n.Add(tn); uv.Add(uc);
            var t = tris[sub]; t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
        }

        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            Vector3 nn = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(nn, outward) < 0) { var tp = b; b = d; d = tp; var tu = ub; ub = ud; ud = tu; nn = -nn; }
            int sub = Sub(m); int i0 = v.Count; var tn = nn.sqrMagnitude > 1e-12f ? nn.normalized : Vector3.up;
            v.Add(a); n.Add(tn); uv.Add(ua); v.Add(b); n.Add(tn); uv.Add(ub); v.Add(c); n.Add(tn); uv.Add(uc); v.Add(d); n.Add(tn); uv.Add(ud);
            var t = tris[sub]; t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2); t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
        }

        public void QuadAuto(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, float uvScale)
        {
            float w = (b - a).magnitude * uvScale, hh = (d - a).magnitude * uvScale;
            Quad(m, a, b, c, d, outward, new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, hh), new Vector2(0, hh));
        }

        public void BoxM(Material m, Matrix4x4 mx, Vector3 size, float uvScale)
        {
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var dir in dirs)
            {
                Vector3 t1, t2;
                if (Mathf.Abs(dir.x) > 0.5f) { t1 = Vector3.forward; t2 = Vector3.up; }
                else if (Mathf.Abs(dir.y) > 0.5f) { t1 = Vector3.right; t2 = Vector3.forward; }
                else { t1 = Vector3.right; t2 = Vector3.up; }
                float s1 = Mathf.Abs(Vector3.Dot(t1, size)) * 0.5f, s2 = Mathf.Abs(Vector3.Dot(t2, size)) * 0.5f;
                float sd = Mathf.Abs(Vector3.Dot(dir, size)) * 0.5f;
                Vector3 ctr = dir * sd;
                Vector3 p0 = mx.MultiplyPoint3x4(ctr - t1 * s1 - t2 * s2);
                Vector3 p1 = mx.MultiplyPoint3x4(ctr + t1 * s1 - t2 * s2);
                Vector3 p2 = mx.MultiplyPoint3x4(ctr + t1 * s1 + t2 * s2);
                Vector3 p3 = mx.MultiplyPoint3x4(ctr - t1 * s1 + t2 * s2);
                Vector3 outward = mx.MultiplyVector(dir).normalized;
                Quad(m, p0, p1, p2, p3, outward, new Vector2(0, 0), new Vector2(2f * s1 * uvScale, 0), new Vector2(2f * s1 * uvScale, 2f * s2 * uvScale), new Vector2(0, 2f * s2 * uvScale));
            }
        }

        public void Box(Material m, Vector3 center, Vector3 size, float yawDeg = 0f, float uvScale = 0.5f)
        {
            BoxM(m, Matrix4x4.TRS(center, Quaternion.Euler(0f, yawDeg, 0f), Vector3.one), size, uvScale);
        }

        public void BoxRot(Material m, Vector3 center, Quaternion rot, Vector3 size, float uvScale = 0.5f)
        {
            BoxM(m, Matrix4x4.TRS(center, rot, Vector3.one), size, uvScale);
        }

        void Fan(Material m, Matrix4x4 mx, Vector3 ctr, float r, int sides, Vector3 localOutward, float uvScale)
        {
            Vector3 nOut = mx.MultiplyVector(localOutward).normalized;
            int sub = Sub(m); int ci = v.Count;
            v.Add(mx.MultiplyPoint3x4(ctr)); n.Add(nOut); uv.Add(new Vector2(0.5f, 0.5f) * r * uvScale * 0.5f);
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 p = ctr + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                v.Add(mx.MultiplyPoint3x4(p)); n.Add(nOut); uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f) * r * uvScale * 0.5f);
            }
            Vector3 wc = mx.MultiplyPoint3x4(ctr);
            Vector3 w0 = mx.MultiplyPoint3x4(ctr + new Vector3(r, 0, 0)), w1 = mx.MultiplyPoint3x4(ctr + new Vector3(Mathf.Cos(2f * Mathf.PI / sides) * r, 0, Mathf.Sin(2f * Mathf.PI / sides) * r));
            bool flip = Vector3.Dot(Vector3.Cross(w0 - wc, w1 - wc), nOut) < 0;
            var t = tris[sub];
            for (int i = 0; i < sides; i++)
            {
                if (flip) { t.Add(ci); t.Add(ci + 1 + i + 1); t.Add(ci + 1 + i); }
                else { t.Add(ci); t.Add(ci + 1 + i); t.Add(ci + 1 + i + 1); }
            }
        }

        public void Cyl(Material m, Matrix4x4 mx, float r, float h, int sides, float uvScale, bool topCap = true, bool bottomCap = false)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r), b1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                Vector3 t0 = b0 + Vector3.up * h, t1 = b1 + Vector3.up * h;
                Vector3 outw = mx.MultiplyVector((b0 + b1).normalized).normalized;
                float u0 = i * (2f * Mathf.PI * r / sides) * uvScale, u1 = (i + 1) * (2f * Mathf.PI * r / sides) * uvScale;
                Quad(m, mx.MultiplyPoint3x4(b0), mx.MultiplyPoint3x4(b1), mx.MultiplyPoint3x4(t1), mx.MultiplyPoint3x4(t0), outw,
                    new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, h * uvScale), new Vector2(u0, h * uvScale));
            }
            if (topCap) Fan(m, mx, new Vector3(0f, h, 0f), r, sides, Vector3.up, uvScale);
            if (bottomCap) Fan(m, mx, Vector3.zero, r, sides, Vector3.down, uvScale);
        }

        public void Cone(Material m, Matrix4x4 mx, float r, float h, int sides, float uvScale)
        {
            Vector3 apex = new Vector3(0f, h, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r), b1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                Vector3 outw = mx.MultiplyVector((b0 + b1).normalized + Vector3.up * 0.6f).normalized;
                float u0 = i * (2f * Mathf.PI * r / sides) * uvScale, u1 = (i + 1) * (2f * Mathf.PI * r / sides) * uvScale;
                Tri(m, mx.MultiplyPoint3x4(apex), mx.MultiplyPoint3x4(b0), mx.MultiplyPoint3x4(b1), outw,
                    new Vector2((u0 + u1) * 0.5f, h * uvScale), new Vector2(u0, 0), new Vector2(u1, 0));
            }
        }

        public GameObject Build(Transform parent, bool isStatic)
        {
            if (mats.Count == 0) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh();
            mesh.name = name;
            mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = mats.Count;
            for (int s = 0; s < mats.Count; s++) mesh.SetTriangles(tris[s], s, false);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats.ToArray();
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = receiveShadows;
            mr.lightProbeUsage = LightProbeUsage.BlendProbes;
            if (isStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            string mp = MeshDir + "/" + mesh.name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(mp) != null) AssetDatabase.DeleteAsset(mp);
            AssetDatabase.CreateAsset(mesh, mp);
            return go;
        }
    }

    // ------------------------------------------------------------------ ground / wall probes
    static float GroundY(float x, float z, float fallback = 0f)
    {
        if (Physics.Raycast(new Vector3(x, 5f, z), Vector3.down, out RaycastHit h, 12f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.isTrigger)
            return h.point.y;
        return fallback;
    }

    // first wall face in front of the west sidewalk (hotel row): x in [-16.4, -13.6].
    // Casts at several heights because the strip has sloped canopies near y = 3.
    static bool WallPoint(float z, out float wx)
    {
        wx = float.NaN;
        foreach (float hgt in new[] { 2.2f, 4.4f, 6.2f, 1.4f })
        {
            var hits = Physics.RaycastAll(new Vector3(-9.8f, hgt, z), Vector3.left, 30f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h.collider.isTrigger) continue;
                if (Mathf.Abs(h.normal.y) > 0.8f) continue;
                if (h.point.x < -16.4f || h.point.x > -13.6f) continue;
                if (float.IsNaN(wx) || h.point.x > wx) wx = h.point.x;
            }
            if (!float.IsNaN(wx)) break;
        }
        return !float.IsNaN(wx);
    }

    static float RoofY(float x, float z, float fallback)
    {
        var hits = Physics.RaycastAll(new Vector3(x, 60f, z), Vector3.down, 70f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NaN;
        foreach (var h in hits)
        {
            if (h.collider.isTrigger) continue;
            string cn = h.collider.name;
            if (cn.IndexOf("Hotel Strip", StringComparison.OrdinalIgnoreCase) < 0 && cn.IndexOf("Hotel Row", StringComparison.OrdinalIgnoreCase) < 0 && cn.IndexOf("City Backdrop", StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (h.normal.y < 0.5f) continue;
            if (float.IsNaN(best) || h.point.y > best) best = h.point.y;
        }
        return float.IsNaN(best) ? fallback : best;
    }

    // ------------------------------------------------------------------ 4) street detail geometry
    class Mod { public float z0, z1, zc, wx, roofY; public bool hasRoof; }

    public static void Detail()
    {
        var scene = OpenScene();
        Physics.SyncTransforms();
        Transform env = GameObject.Find("Environment").transform;
        GameObject old = GameObject.Find(DetailRootName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
        var root = new GameObject(DetailRootName).transform;
        root.SetParent(env, false);

        string P = MatDir + "/Props/", S = MatDir + "/Street/", N = MatDir + "/Neon/", D = MatDir + "/Decals/", F = MatDir + "/Facade/", C = MatDir + "/CC0/";
        Material curb = Mat(C + "V035_CurbConcrete.mat"), gutter = Mat(C + "V035_GutterDark.mat");
        Material metalDark = Mat(P + "V035_MetalDark.mat"), metalGrey = Mat(P + "V035_MetalGrey.mat"), chrome = Mat(P + "V035_Chrome.mat");
        Material utility = Mat(P + "V035_UtilityBox.mat"), wood = Mat(P + "V035_Wood.mat"), woodSlat = Mat(P + "V035_WoodSlat.mat");
        Material rubber = Mat(P + "V035_RubberBlack.mat"), velvet = Mat(P + "V035_VelvetRed.mat"), leaf = Mat(P + "V035_LeafGreen.mat");
        Material terra = Mat(P + "V035_Terracotta.mat"), menuW = Mat(P + "V035_MenuWhite.mat");
        Material[] fabrics = { Mat(P + "V035_Fabric_Cream.mat"), Mat(P + "V035_Fabric_Teal.mat"), Mat(P + "V035_Fabric_Coral.mat"), Mat(P + "V035_Fabric_Pink.mat") };
        Material[] awnings = { Mat(P + "V035_Awning_Cream.mat"), Mat(P + "V035_Awning_Coral.mat"), Mat(P + "V035_Awning_Teal.mat"), Mat(P + "V035_Awning_Pink.mat") };
        Material binTeal = Mat(P + "V035_BinTeal.mat"), binCoral = Mat(P + "V035_BinCoral.mat");
        Material glassDark = Mat(F + "V035_GlassDarkReflective.mat"), glassShop = Mat(F + "V035_GlassStorefront.mat"), frameDark = Mat(F + "V035_FrameDark.mat");
        Material[] interiors = { Mat(F + "V035_Interior_Bar.mat"), Mat(F + "V035_Interior_Cafe.mat"), Mat(F + "V035_Interior_Shop.mat") };
        Material[] stuccos = { Mat(F + "V035_Stucco_Cream.mat"), Mat(F + "V035_Stucco_Coral.mat"), Mat(F + "V035_Stucco_Mint.mat"), Mat(F + "V035_Stucco_Pink.mat"), Mat(F + "V035_Stucco_White.mat") };
        Material neonPink = Mat(N + "V035_NeonPink.mat"), neonCyan = Mat(N + "V035_NeonCyan.mat"), neonWarm = Mat(N + "V035_NeonWarm.mat"), lampLens = Mat(N + "V035_LampLens.mat");
        Material dTar = Mat(D + "V035_Decal_TarCrack.mat"), dPatch = Mat(D + "V035_Decal_RepairPatch.mat"), dCross = Mat(D + "V035_Decal_Crosswalk.mat");
        Material dOil = Mat(D + "V035_Decal_OilParked.mat"), dPuddle = Mat(D + "V035_Decal_PuddleMirror.mat"), dSand = Mat(D + "V035_Decal_SandDrift.mat");
        Material glowWarm = Mat(D + "V035_GlowWarm.mat"), glowLamp = Mat(D + "V035_GlowLamp.mat"), glowPink = Mat(D + "V035_GlowPink.mat"), glowCyan = Mat(D + "V035_GlowCyan.mat");
        var rng = new System.Random(35035);

        // geo groups
        var gCurb = new Geo { name = "V035_Curbs_Gutters", castShadows = false };
        var gDecal = new Geo { name = "V035_Road_Decals", castShadows = false };
        var gGlow = new Geo { name = "V035_Glow_Decals", castShadows = false, receiveShadows = false };
        var gLamp = new Geo { name = "V035_Lamps_Bollards" };
        var gCafe = new Geo { name = "V035_Cafe_Strip" };
        var gBeach = new Geo { name = "V035_Beach_Front" };
        var gShop = new Geo { name = "V035_Storefronts_Awnings" };
        var gRoof = new Geo { name = "V035_Rooftops_Parapets" };
        var gNeon = new Geo { name = "V035_Neon_Blades" };
        var gHero = new Geo { name = "V035_Hero_Facades" };

        // ============================================================ A) raised curbs + gutter strips (Ocean Drive)
        const float curbTop = 0.20f, curbIn = 8.88f, curbOut = 9.42f, gutterIn = 8.40f;
        foreach (float side in new[] { -1f, 1f })
        {
            // segments (west side is cut by the side-street mouth z 23.2..42.8)
            var segs = new List<Vector2>();
            if (side < 0f) { segs.Add(new Vector2(ZStart, 23.2f)); segs.Add(new Vector2(42.8f, ZEnd)); }
            else segs.Add(new Vector2(ZStart, ZEnd));
            foreach (var sg in segs)
            {
                float z0 = sg.x, z1 = sg.y, zc = (z0 + z1) * 0.5f, len = z1 - z0;
                // curb stone: top face at curbTop, face toward the road, small face toward sidewalk
                float xa = side * curbIn, xb = side * curbOut; // a = road side edge
                float xmin = Mathf.Min(xa, xb), xmax = Mathf.Max(xa, xb);
                // top
                gCurb.Quad(curb, new Vector3(xmin, curbTop, z0), new Vector3(xmax, curbTop, z0), new Vector3(xmax, curbTop, z1), new Vector3(xmin, curbTop, z1), Vector3.up,
                    new Vector2(xmin, z0) * 0.5f, new Vector2(xmax, z0) * 0.5f, new Vector2(xmax, z1) * 0.5f, new Vector2(xmin, z1) * 0.5f);
                // road-facing vertical face
                Vector3 faceOut = new Vector3(-side, 0f, 0f);
                gCurb.Quad(curb, new Vector3(xa, 0f, z0), new Vector3(xa, 0f, z1), new Vector3(xa, curbTop, z1), new Vector3(xa, curbTop, z0), faceOut,
                    new Vector2(z0, 0f) * 0.5f, new Vector2(z1, 0f) * 0.5f, new Vector2(z1, curbTop) * 0.5f, new Vector2(z0, curbTop) * 0.5f);
                // sidewalk-facing lip
                Vector3 innerOut = new Vector3(side, 0f, 0f);
                gCurb.Quad(curb, new Vector3(xb, SidewalkY, z0), new Vector3(xb, SidewalkY, z1), new Vector3(xb, curbTop, z1), new Vector3(xb, curbTop, z0), innerOut,
                    new Vector2(z0, 0f) * 0.5f, new Vector2(z1, 0f) * 0.5f, new Vector2(z1, 0.1f) * 0.5f, new Vector2(z0, 0.1f) * 0.5f);
                // end caps
                gCurb.Quad(curb, new Vector3(xmin, 0f, z0), new Vector3(xmax, 0f, z0), new Vector3(xmax, curbTop, z0), new Vector3(xmin, curbTop, z0), Vector3.back,
                    Vector2.zero, new Vector2(0.3f, 0), new Vector2(0.3f, 0.1f), new Vector2(0, 0.1f));
                gCurb.Quad(curb, new Vector3(xmin, 0f, z1), new Vector3(xmax, 0f, z1), new Vector3(xmax, curbTop, z1), new Vector3(xmin, curbTop, z1), Vector3.forward,
                    Vector2.zero, new Vector2(0.3f, 0), new Vector2(0.3f, 0.1f), new Vector2(0, 0.1f));
                // gutter strip on the asphalt side (slightly raised dark band)
                float ga = side * gutterIn, gb = side * curbIn;
                float gmin = Mathf.Min(ga, gb), gmax = Mathf.Max(ga, gb);
                gCurb.Quad(gutter, new Vector3(gmin, 0.012f, z0), new Vector3(gmax, 0.012f, z0), new Vector3(gmax, 0.012f, z1), new Vector3(gmin, 0.012f, z1), Vector3.up,
                    new Vector2(gmin, z0) * 0.4f, new Vector2(gmax, z0) * 0.4f, new Vector2(gmax, z1) * 0.4f, new Vector2(gmin, z1) * 0.4f);
                // concrete gutter lip at the curb base
                gCurb.Quad(gutter, new Vector3(gmax, 0.014f, z0), new Vector3(gmax, 0.014f, z1), new Vector3(gmax, 0.06f, z1), new Vector3(gmax, 0.06f, z0), new Vector3(-side, 0f, 0f),
                    new Vector2(z0, 0f) * 0.4f, new Vector2(z1, 0f) * 0.4f, new Vector2(z1, 0.05f) * 0.4f, new Vector2(z0, 0.05f) * 0.4f);
            }
        }

        // ============================================================ B) road decals
        void FlatDecal(Geo g, Material m, float x, float z, float w, float l, float yaw, float yOff, float groundFallback = 0f)
        {
            float y = GroundY(x, z, groundFallback) + yOff;
            Quaternion q = Quaternion.Euler(90f, yaw, 0f);
            Vector3 c = new Vector3(x, y, z);
            Vector3 rx = q * Vector3.right * (w * 0.5f), rz = q * Vector3.up * (l * 0.5f);
            // quad in XZ plane: corners a(min u,min v) b(max u,min v) c(max u,max v) d(min u,max v); with Euler(90,0,0) up maps to +Z
            g.Quad(m, c - rx - rz, c + rx - rz, c + rx + rz, c - rx + rz, Vector3.up, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        }
        // tar cracks: lanes + side street
        for (int i = 0; i < 34; i++)
        {
            float x = -8.2f + (float)rng.NextDouble() * 16.4f;
            float z = ZStart + 4f + (float)rng.NextDouble() * (ZEnd - ZStart - 8f);
            if (x < -8f && z > 22f && z < 44f) continue;
            FlatDecal(gDecal, dTar, x, z, 2.2f + (float)rng.NextDouble() * 2.2f, 1.6f + (float)rng.NextDouble() * 1.6f, (float)rng.NextDouble() * 360f, 0.024f);
        }
        for (int i = 0; i < 10; i++)
        {
            float x = -76f + i * 6.4f + (float)rng.NextDouble() * 1.5f;
            FlatDecal(gDecal, dTar, x, 31.6f + (float)rng.NextDouble() * 2.6f, 2.6f + (float)rng.NextDouble() * 1.5f, 1.4f + (float)rng.NextDouble() * 0.8f, 90f + (float)(rng.NextDouble() * 30 - 15), 0.024f);
        }
        // repair patches: side street + boulevard
        foreach (float x in new[] { -72f, -58f, -43f, -30f, -17.5f }) FlatDecal(gDecal, dPatch, x, 33.2f + (float)rng.NextDouble() * 1.2f, 1.9f + (float)rng.NextDouble() * 0.6f, 2.3f + (float)rng.NextDouble() * 0.5f, 90f + (float)(rng.NextDouble() * 16 - 8), 0.0195f);
        foreach (var p in new[] { new Vector2(-3.6f, -104f), new Vector2(4.2f, -18f), new Vector2(-5.2f, 96f), new Vector2(3.4f, 168f), new Vector2(-2.8f, 228f) })
            FlatDecal(gDecal, dPatch, p.x, p.y, 1.9f + (float)rng.NextDouble() * 0.5f, 2.4f + (float)rng.NextDouble() * 0.6f, (float)rng.NextDouble() * 12f - 6f, 0.0195f);
        // faded crosswalks at the four signalised boulevard crossings
        foreach (float z in new[] { -69.5f, 48.2f, 80.3f, 129.5f })
        {
            float y = 0.0205f;
            float x0 = -8.6f, x1 = 8.6f, z0 = z - 1.75f, z1 = z + 1.75f;
            gDecal.Quad(dCross, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.up,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        }
        // oil stains under the parked cars (same z list as V034Builder.TrafficAndParked)
        float[] parkZ = { -124f, -99f, -73f, -49f, -20f, 7f, 58f, 74f, 104f, 128f, -110f, -62f, -36f, -6f, 52f, 86f, 114f, 142f, 176f };
        for (int i = 0; i < parkZ.Length; i++)
        {
            float x = (i < 10 ? -7.85f : 7.85f) + 0.25f;
            float z = parkZ[i] + (i % 2 == 0 ? 1.25f : -1.25f);
            FlatDecal(gDecal, dOil, x, z, 1.5f + (float)rng.NextDouble() * 0.5f, 1.0f + (float)rng.NextDouble() * 0.4f, (float)rng.NextDouble() * 40f - 20f, 0.0235f);
        }
        // glossy gutter puddles mirroring the neon
        for (int i = 0; i < 46; i++)
        {
            float side = rng.Next(2) == 0 ? -1f : 1f;
            float z = ZStart + 4f + (float)rng.NextDouble() * (ZEnd - ZStart - 8f);
            float x = side * (8.15f + (float)rng.NextDouble() * 0.55f);
            FlatDecal(gDecal, dPuddle, x, z, 0.9f + (float)rng.NextDouble() * 0.9f, 1.8f + (float)rng.NextDouble() * 2.2f, (float)rng.NextDouble() * 14f - 7f, 0.027f);
        }
        // sand drift where the beach sand meets the boardwalk edge
        for (float z = ZStart + 2f; z <= ZEnd - 2f; z += 3.1f)
        {
            float jitter = ((float)rng.NextDouble() - 0.5f) * 0.3f;
            float x0 = 21.15f + jitter, x1 = 23.55f + jitter, z0 = z - 1.75f, z1 = z + 1.75f, y = 0.203f;
            // u = 0 (opaque sand) at boardwalk edge (x0) fading to u = 1 on the sand (x1)
            gDecal.Quad(dSand, new Vector3(x0, y, z0), new Vector3(x1, 0.16f, z0), new Vector3(x1, 0.16f, z1), new Vector3(x0, y, z1), Vector3.up,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        }

        // ============================================================ C) street lamps (emissive lens + ground glow), bollards, utility boxes
        var placed = new List<Vector3>();
        bool Free(Vector3 p, float r)
        {
            // capsule clear of the ground so sidewalk colliders do not block the check
            if (Physics.CheckCapsule(p + Vector3.up * (r + 0.16f), p + Vector3.up * 1.7f, r, ~0, QueryTriggerInteraction.Ignore)) return false;
            foreach (var q in placed) if ((q - p).sqrMagnitude < (r * 2.2f) * (r * 2.2f)) return false;
            return true;
        }
        void LampPost(float x, float z, float side)
        {
            float y = GroundY(x, z, SidewalkY);
            Vector3 b = new Vector3(x, y, z);
            var m0 = Matrix4x4.TRS(b, Quaternion.identity, Vector3.one);
            gLamp.Cyl(metalDark, m0, 0.17f, 0.35f, 8, 0.5f);                       // base
            gLamp.Cyl(metalDark, Matrix4x4.TRS(b + Vector3.up * 0.35f, Quaternion.identity, Vector3.one), 0.065f, 5.9f, 8, 0.5f);  // pole
            float armLen = 1.55f;
            float ax = x - side * (armLen * 0.5f);
            gLamp.Box(metalDark, new Vector3(ax, y + 6.28f, z), new Vector3(armLen, 0.075f, 0.075f), 0f, 0.5f);
            float hx = x - side * armLen;
            gLamp.Box(metalDark, new Vector3(hx, y + 6.27f, z), new Vector3(0.58f, 0.13f, 0.28f), 0f, 0.5f);
            gLamp.Box(lampLens, new Vector3(hx, y + 6.195f, z), new Vector3(0.46f, 0.035f, 0.2f), 0f, 0.5f);
            placed.Add(new Vector3(x, y, z));
            // warm ground glow under the lamp head (fake spot light) + small halo under the lens
            gGlow.Quad(glowWarm, new Vector3(hx - 2.8f, y + 0.032f, z - 2.8f), new Vector3(hx + 2.8f, y + 0.032f, z - 2.8f), new Vector3(hx + 2.8f, y + 0.032f, z + 2.8f), new Vector3(hx - 2.8f, y + 0.032f, z + 2.8f), Vector3.up,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
            float hy = y + 6.16f;
            gGlow.Quad(glowLamp, new Vector3(hx - 1.5f, hy, z - 1.5f), new Vector3(hx + 1.5f, hy, z - 1.5f), new Vector3(hx + 1.5f, hy, z + 1.5f), new Vector3(hx - 1.5f, hy, z + 1.5f), Vector3.down,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
        }
        int lamps = 0;
        for (float z = ZStart + 8f; z <= ZEnd - 6f; z += 24f)
        {
            float side = (Mathf.RoundToInt(z) % 48 == 0) ? -1f : 1f;
            float zz = z;
            if (side < 0f && zz > 20f && zz < 46f) zz = 18f;   // clear of the side-street mouth
            float x = side * 9.95f;
            Vector3 pos = new Vector3(x, GroundY(x, zz, SidewalkY), zz);
            if (Free(pos, 0.55f)) { LampPost(x, zz, side); lamps++; }
        }
        // glow under the existing v0.3.4 street lamp instances
        var clutter = GameObject.Find("Street Clutter (v0.3.4)");
        int oldGlow = 0;
        if (clutter != null)
        {
            foreach (Transform t in clutter.transform)
            {
                if (!t.name.StartsWith("V034_StreetLamp")) continue;
                Vector3 p = t.position; float sgn = p.x > 0f ? -1f : 1f;
                float gx = p.x + sgn * 1.2f, gz = p.z, gy = GroundY(gx, gz, 0.2f) + 0.034f;
                gGlow.Quad(glowWarm, new Vector3(gx - 2.3f, gy, gz - 2.3f), new Vector3(gx + 2.3f, gy, gz - 2.3f), new Vector3(gx + 2.3f, gy, gz + 2.3f), new Vector3(gx - 2.3f, gy, gz + 2.3f), Vector3.up,
                    new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
                oldGlow++;
            }
        }
        // bollards near the crossings (both curbs)
        int bollards = 0;
        foreach (float z in new[] { -73f, -65f, 44.5f, 52.5f, 76.5f, 84f, 125f, 134f })
        {
            foreach (float side in new[] { -1f, 1f })
            {
                for (int k = -1; k <= 1; k++)
                {
                    float x = side * 9.72f, zz = z + k * 1.55f;
                    float y = GroundY(x, zz, SidewalkY);
                    Vector3 pos = new Vector3(x, y, zz);
                    if (!Free(pos, 0.3f)) continue;
                    var m0 = Matrix4x4.TRS(pos, Quaternion.identity, Vector3.one);
                    gLamp.Cyl(rubber, m0, 0.095f, 0.82f, 10, 0.5f, true);
                    gLamp.Cyl(metalGrey, Matrix4x4.TRS(pos + Vector3.up * 0.62f, Quaternion.identity, Vector3.one), 0.101f, 0.07f, 10, 0.5f, false);
                    gLamp.Cone(metalGrey, Matrix4x4.TRS(pos + Vector3.up * 0.82f, Quaternion.identity, Vector3.one), 0.095f, 0.07f, 10, 0.5f);
                    placed.Add(pos); bollards++;
                }
            }
        }
        // utility boxes along the kerb
        int utilityCount = 0;
        foreach (float z in new[] { -116f, -84f, -26f, 60f, 104f, 152f, 196f, 242f })
        {
            float side = z < -50f || z > 170f ? -1f : 1f;
            if (side < 0f && z > 20f && z < 46f) continue;
            float x = side * 10.15f;
            float y = GroundY(x, z, SidewalkY);
            Vector3 pos = new Vector3(x, y, z);
            if (!Free(pos, 0.45f)) continue;
            gLamp.Box(utility, new Vector3(x, y + 0.55f, z), new Vector3(0.62f, 1.1f, 0.46f), 0f, 0.8f);
            gLamp.Box(metalDark, new Vector3(x, y + 1.125f, z), new Vector3(0.68f, 0.06f, 0.52f), 0f, 0.8f);
            gLamp.Box(metalDark, new Vector3(x + side * 0.315f, y + 0.72f, z), new Vector3(0.02f, 0.46f, 0.34f), 0f, 0.8f);
            gLamp.Box(curb, new Vector3(x, y + 0.04f, z), new Vector3(0.72f, 0.08f, 0.56f), 0f, 0.8f);
            placed.Add(pos); utilityCount++;
        }

        // ============================================================ D) cafe strip on the west sidewalk
        void CafeSet(float cx, float cz, int variant, int colour)
        {
            float y = GroundY(cx, cz, SidewalkY);
            Vector3 c = new Vector3(cx, y, cz);
            Material fab = fabrics[colour % fabrics.Length];
            // umbrella (pole + 8-panel canopy + ribs + finial)
            gCafe.Cyl(metalDark, Matrix4x4.TRS(c, Quaternion.identity, Vector3.one), 0.035f, 2.45f, 8, 0.5f);
            gCafe.Cyl(metalDark, Matrix4x4.TRS(c, Quaternion.identity, Vector3.one), 0.24f, 0.06f, 10, 0.5f);
            gCafe.Cone(fab, Matrix4x4.TRS(c + Vector3.up * 2.08f, Quaternion.identity, Vector3.one), 1.45f, 0.52f, 8, 0.6f);
            gCafe.Cyl(metalDark, Matrix4x4.TRS(c + Vector3.up * 2.52f, Quaternion.identity, Vector3.one), 0.04f, 0.1f, 6, 0.5f);
            // bistro table
            void Table(float tx, float tz)
            {
                Vector3 t = new Vector3(tx, GroundY(tx, tz, SidewalkY), tz);
                gCafe.Cyl(metalDark, Matrix4x4.TRS(t, Quaternion.identity, Vector3.one), 0.22f, 0.03f, 10, 0.5f);
                gCafe.Cyl(metalDark, Matrix4x4.TRS(t + Vector3.up * 0.03f, Quaternion.identity, Vector3.one), 0.035f, 0.68f, 8, 0.5f);
                gCafe.Cyl(metalGrey, Matrix4x4.TRS(t + Vector3.up * 0.71f, Quaternion.identity, Vector3.one), 0.36f, 0.035f, 14, 0.5f, true, true);
            }
            void Chair(float tx, float tz, float faceDeg)
            {
                float ty = GroundY(tx, tz, SidewalkY);
                Quaternion q = Quaternion.Euler(0f, faceDeg, 0f);
                Vector3 t = new Vector3(tx, ty, tz);
                gCafe.BoxRot(metalDark, t + Vector3.up * 0.45f, q, new Vector3(0.40f, 0.035f, 0.40f), 0.8f);
                gCafe.BoxRot(metalDark, t + Vector3.up * 0.66f + q * new Vector3(0f, 0f, -0.19f), q, new Vector3(0.40f, 0.38f, 0.03f), 0.8f);
                foreach (float lx in new[] { -0.17f, 0.17f })
                    foreach (float lz in new[] { -0.17f, 0.17f })
                        gCafe.BoxRot(rubber, t + Vector3.up * 0.225f + q * new Vector3(lx, 0f, lz), q, new Vector3(0.025f, 0.45f, 0.025f), 0.8f);
            }
            Table(cx, cz);
            Chair(cx - 0.62f, cz, 90f);
            Chair(cx + 0.62f, cz, 270f);
            if (variant % 2 == 0)
            {
                Table(cx, cz + 1.55f);
                Chair(cx - 0.62f, cz + 1.55f, 90f);
                Chair(cx + 0.05f, cz + 2.2f, 180f);
            }
            // velvet rope stanchions on the road side of the terrace
            void Post(float sx, float sz)
            {
                float sy = GroundY(sx, sz, SidewalkY);
                Vector3 p = new Vector3(sx, sy, sz);
                gCafe.Cyl(chrome, Matrix4x4.TRS(p, Quaternion.identity, Vector3.one), 0.16f, 0.03f, 10, 0.5f);
                gCafe.Cyl(chrome, Matrix4x4.TRS(p + Vector3.up * 0.03f, Quaternion.identity, Vector3.one), 0.03f, 0.92f, 8, 0.5f);
                gCafe.Cyl(chrome, Matrix4x4.TRS(p + Vector3.up * 0.95f, Quaternion.identity, Vector3.one), 0.055f, 0.07f, 8, 0.5f, true, true);
            }
            Post(cx + 0.95f, cz - 0.75f);
            Post(cx + 0.95f, cz + 0.75f);
            // sagging velvet rope (two tilted segments)
            gCafe.BoxRot(velvet, new Vector3(cx + 0.95f, y + 0.86f, cz - 0.36f), Quaternion.Euler(22f, 0f, 0f), new Vector3(0.03f, 0.03f, 0.82f), 0.8f);
            gCafe.BoxRot(velvet, new Vector3(cx + 0.95f, y + 0.86f, cz + 0.36f), Quaternion.Euler(-22f, 0f, 0f), new Vector3(0.03f, 0.03f, 0.82f), 0.8f);
            // A-frame menu board + potted palm on the other sets
            if (variant % 2 == 1)
            {
                float mx = cx + 0.85f, mz = cz + 2.35f, my = GroundY(mx, mz, SidewalkY);
                gCafe.BoxRot(menuW, new Vector3(mx - 0.13f, my + 0.42f, mz), Quaternion.Euler(0f, 0f, 14f), new Vector3(0.03f, 0.86f, 0.56f), 1.0f);
                gCafe.BoxRot(menuW, new Vector3(mx + 0.13f, my + 0.42f, mz), Quaternion.Euler(0f, 0f, -14f), new Vector3(0.03f, 0.86f, 0.56f), 1.0f);
                gCafe.BoxRot(metalDark, new Vector3(mx, my + 0.86f, mz), Quaternion.identity, new Vector3(0.06f, 0.04f, 0.58f), 1.0f);
                float px = cx - 0.55f, pz = cz + 2.5f, py = GroundY(px, pz, SidewalkY);
                Vector3 p = new Vector3(px, py, pz);
                gCafe.Cone(terra, Matrix4x4.TRS(p, Quaternion.identity, Vector3.one), 0.30f, 0.46f, 10, 0.8f);
                gCafe.Cyl(terra, Matrix4x4.TRS(p + Vector3.up * 0.42f, Quaternion.identity, Vector3.one), 0.33f, 0.05f, 10, 0.8f, false, true);
                gCafe.Cyl(wood, Matrix4x4.TRS(p + Vector3.up * 0.45f, Quaternion.identity, Vector3.one), 0.035f, 0.55f, 6, 0.8f);
                for (int k = 0; k < 6; k++)
                {
                    Quaternion rq = Quaternion.Euler(0f, k * 60f, 0f) * Quaternion.Euler(0f, 0f, 0f);
                    Vector3 dir = rq * Vector3.right;
                    gCafe.BoxRot(leaf, p + Vector3.up * 1.15f + dir * 0.28f, rq * Quaternion.Euler(0f, 0f, -32f), new Vector3(0.68f, 0.015f, 0.16f), 0.8f);
                }
                gCafe.Box(rubber, p + Vector3.up * 0.98f, new Vector3(0.16f, 0.12f, 0.16f), 0f, 0.8f);
            }
        }
        int cafeSets = 0;
        var cafeCenters = new List<Vector3>();
        for (float z = -128f; z <= 272f; z += 12f)
        {
            if (z > 14f && z < 48f) continue;               // side-street mouth
            bool okSet = false;
            foreach (float dz in new[] { 0f, 2.4f, -2.4f, 4.6f, -4.6f })
            {
                float cx = -13.15f - (float)rng.NextDouble() * 0.3f;
                float cz = z + dz;
                if (cz > 14f && cz < 48f) continue;
                // keep clear of the wall
                if (!WallPoint(cz, out float wx) || cx < wx + 0.85f) continue;
                if (WallPoint(cz + 2.0f, out float wx2) && cx < wx2 + 0.75f) continue;
                Vector3 pos = new Vector3(cx, GroundY(cx, cz, SidewalkY), cz);
                bool near = false;
                foreach (var cc in cafeCenters) if ((cc - pos).sqrMagnitude < 5.6f * 5.6f) { near = true; break; }
                if (near) continue;
                if (!Free(pos, 0.55f)) continue;
                CafeSet(cx, cz, cafeSets, cafeSets * 3 + 1);
                cafeCenters.Add(pos); placed.Add(pos);
                cafeSets++; okSet = true; break;
            }
            if (!okSet) continue;
        }

        // ============================================================ E) beach front: boardwalk, showers, bins
        const float bwX0 = 18.35f, bwX1 = 21.75f, bwTop = 0.195f;
        {
            float z = ZStart;
            int planks = 0;
            while (z < ZEnd)
            {
                float z1 = Mathf.Min(ZEnd, z + 0.165f);
                gBeach.Quad(woodSlat, new Vector3(bwX0, bwTop, z), new Vector3(bwX1, bwTop, z), new Vector3(bwX1, bwTop, z1), new Vector3(bwX0, bwTop, z1), Vector3.up,
                    new Vector2(0f, z * 0.5f), new Vector2(1.7f, z * 0.5f), new Vector2(1.7f, z1 * 0.5f), new Vector2(0f, z1 * 0.5f));
                z += 0.185f; planks++;
            }
            // edge stringers (east + west sides)
            gBeach.Box(wood, new Vector3(bwX0 - 0.04f, 0.10f, (ZStart + ZEnd) * 0.5f), new Vector3(0.08f, 0.19f, ZEnd - ZStart), 0f, 0.5f);
            gBeach.Box(wood, new Vector3(bwX1 + 0.04f, 0.10f, (ZStart + ZEnd) * 0.5f), new Vector3(0.08f, 0.19f, ZEnd - ZStart), 0f, 0.5f);
        }
        int showers = 0, bins = 0;
        foreach (float z in new[] { -112f, -64f, -8f, 52f, 112f, 172f, 232f })
        {
            float x = 22.45f, y = GroundY(x, z, 0.12f);
            Vector3 p = new Vector3(x, y, z);
            gBeach.Cyl(chrome, Matrix4x4.TRS(p, Quaternion.identity, Vector3.one), 0.014f, 2.15f, 6, 0.6f, false);       // post? replaced below
            gBeach.Cyl(chrome, Matrix4x4.TRS(p, Quaternion.identity, Vector3.one), 0.05f, 2.25f, 8, 0.6f);                 // main pole
            gBeach.Cyl(chrome, Matrix4x4.TRS(p, Quaternion.identity, Vector3.one), 0.24f, 0.06f, 10, 0.6f);                 // base plate
            gBeach.Box(chrome, new Vector3(x - 0.28f, y + 2.24f, z), new Vector3(0.6f, 0.05f, 0.05f), 0f, 0.6f);           // arm toward the boardwalk
            gBeach.Cyl(chrome, Matrix4x4.TRS(new Vector3(x - 0.55f, y + 2.14f, z), Quaternion.identity, Vector3.one), 0.15f, 0.045f, 10, 0.6f); // shower head
            gBeach.Cyl(metalDark, Matrix4x4.TRS(new Vector3(x - 0.05f, y + 1.0f, z), Quaternion.identity, Vector3.one), 0.035f, 0.06f, 8, 0.6f); // button
            showers++;
        }
        foreach (float z in new[] { -120f, -78f, -30f, 24f, 86f, 146f, 204f, 256f })
        {
            float x = 22.0f, y = GroundY(x, z, 0.12f);
            Vector3 p = new Vector3(x, y, z);
            Material bin = ((int)(Mathf.Abs(z) / 10f) % 2 == 0) ? binTeal : binCoral;
            gBeach.Cyl(bin, Matrix4x4.TRS(p, Quaternion.identity, Vector3.one), 0.27f, 0.86f, 12, 0.6f);
            gBeach.Cyl(metalDark, Matrix4x4.TRS(p + Vector3.up * 0.86f, Quaternion.identity, Vector3.one), 0.285f, 0.05f, 12, 0.6f, true, true);
            bins++;
        }

        // ============================================================ F) hotel wall scan -> storefronts, awnings, neon, hero facades, roofs
        var modules = new List<Mod>();
        {
            var runs = new List<Vector2>();
            float runStart = float.NaN, last = 0f;
            for (float z = ZStart; z <= ZEnd; z += 0.5f)
            {
                bool has = WallPoint(z, out float wx);
                if (has) { if (float.IsNaN(runStart)) runStart = z; last = z; }
                else if (!float.IsNaN(runStart)) { if (last - runStart >= 3.0f) runs.Add(new Vector2(runStart, last)); runStart = float.NaN; }
            }
            if (!float.IsNaN(runStart) && last - runStart >= 3.0f) runs.Add(new Vector2(runStart, last));
            foreach (var run in runs)
            {
                float z0 = run.x + 0.4f, z1 = run.y - 0.4f;
                for (float z = z0; z + 3.4f <= z1; z += 3.7f)
                {
                    float mz0 = z, mz1 = z + 3.5f, zc = (mz0 + mz1) * 0.5f;
                    float wxMax = -99f; bool ok = true;
                    for (int s = 0; s <= 4; s++)
                    {
                        if (!WallPoint(mz0 + (mz1 - mz0) * s / 4f, out float w)) { ok = false; break; }
                        if (w > wxMax) wxMax = w;
                    }
                    if (!ok) continue;
                    float ry = RoofY(wxMax - 3.2f, zc, float.NaN);
                    modules.Add(new Mod { z0 = mz0, z1 = mz1, zc = zc, wx = wxMax, roofY = float.IsNaN(ry) ? 0f : ry, hasRoof = !float.IsNaN(ry) });
                }
            }
        }
        int storefronts = 0, awnings2 = 0, blades = 0;
        for (int mi = 0; mi < modules.Count; mi++)
        {
            var md = modules[mi];
            float wx = md.wx, z0 = md.z0 + 0.08f, z1 = md.z1 - 0.08f, zc = md.zc;
            Vector3 outX = Vector3.right;

            // ---- storefront: recessed glass pane + dark frame + interior backdrop + glossy trim strip
            float px = wx + 0.045f;            // glass plane
            float ix = wx + 0.018f;            // interior backdrop (in front of the wall face)
            float fx = wx + 0.14f;             // frame front
            float gy = GroundY(wx + 0.8f, zc, SidewalkY);
            // interior backdrop quad
            gShop.Quad(interiors[mi % 3], new Vector3(ix, gy + 0.42f, z0), new Vector3(ix, gy + 0.42f, z1), new Vector3(ix, gy + 2.95f, z1), new Vector3(ix, gy + 2.95f, z0), outX,
                new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1));
            // glass pane
            gShop.Quad(glassShop, new Vector3(px, gy + 0.42f, z0), new Vector3(px, gy + 0.42f, z1), new Vector3(px, gy + 2.95f, z1), new Vector3(px, gy + 2.95f, z0), outX,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
            // frame: sill, lintel, posts, centre mullion / door stile
            gShop.Box(frameDark, new Vector3(wx + 0.09f, gy + 0.21f, zc), new Vector3(0.16f, 0.42f, z1 - z0 + 0.16f), 0f, 0.8f);
            gShop.Box(frameDark, new Vector3(wx + 0.09f, gy + 3.09f, zc), new Vector3(0.16f, 0.28f, z1 - z0 + 0.16f), 0f, 0.8f);
            gShop.Box(frameDark, new Vector3(fx, gy + 1.70f, z0 - 0.04f), new Vector3(0.12f, 2.56f, 0.12f), 0f, 0.8f);
            gShop.Box(frameDark, new Vector3(fx, gy + 1.70f, z1 + 0.04f), new Vector3(0.12f, 2.56f, 0.12f), 0f, 0.8f);
            gShop.Box(frameDark, new Vector3(fx, gy + 1.70f, zc), new Vector3(0.10f, 2.56f, 0.07f), 0f, 0.8f);
            // reflective dark-glass trim strip above the storefront
            gShop.Box(glassDark, new Vector3(wx + 0.07f, gy + 3.42f, zc), new Vector3(0.07f, 0.24f, z1 - z0 + 0.1f), 0f, 0.8f);
            gShop.Box(frameDark, new Vector3(wx + 0.055f, gy + 3.585f, zc), new Vector3(0.10f, 0.08f, z1 - z0 + 0.14f), 0f, 0.8f);
            gShop.Box(frameDark, new Vector3(wx + 0.055f, gy + 3.27f, zc), new Vector3(0.10f, 0.08f, z1 - z0 + 0.14f), 0f, 0.8f);
            storefronts++;

            // ---- fabric awning over every other storefront
            if (mi % 3 != 2)
            {
                Material aw = awnings[(mi + storefronts) % awnings.Length];
                float topY = gy + 3.38f, outXa = wx + 1.28f, outY = gy + 2.82f, len = z1 - z0 + 0.2f;
                Vector3 a0 = new Vector3(wx + 0.03f, topY, z0 - 0.1f), a1 = new Vector3(wx + 0.03f, topY, z1 + 0.1f);
                Vector3 b0 = new Vector3(outXa, outY, z0 - 0.1f), b1 = new Vector3(outXa, outY, z1 + 0.1f);
                Vector3 nrm = Vector3.Cross(a1 - a0, b0 - a0).normalized; if (nrm.y < 0) nrm = -nrm;
                gShop.QuadAuto(aw, a0, a1, b1, b0, Vector3.up, 0.5f);
                // valance
                gShop.QuadAuto(aw, b0, b1, b1 + Vector3.down * 0.24f, b0 + Vector3.down * 0.24f, new Vector3(1f, 0f, 0f), 0.5f);
                awnings2++;
            }

            // ---- rooftop: parapet lip + AC units, vents, dishes, water tanks
            if (md.hasRoof && md.roofY > 6f)
            {
                float r = md.roofY;
                Material st = stuccos[mi % stuccos.Length];
                // parapet lip at the facade top
                gRoof.Box(st, new Vector3(wx - 0.18f, r + 0.26f, zc), new Vector3(0.42f, 0.52f, md.z1 - md.z0 + 0.12f), 0f, 0.5f);
                gRoof.Box(st, new Vector3(wx - 0.18f, r + 0.55f, zc), new Vector3(0.56f, 0.08f, md.z1 - md.z0 + 0.24f), 0f, 0.5f);
                // AC unit on the roof
                if (mi % 4 != 3)
                {
                    float ax = wx - 4.6f - (float)rng.NextDouble() * 1.6f, az = zc + (float)(rng.NextDouble() * 1.2 - 0.6);
                    float ay = RoofY(ax, az, r);
                    Vector3 ac = new Vector3(ax, ay, az);
                    gRoof.Box(metalGrey, ac + Vector3.up * 0.48f, new Vector3(1.45f, 0.86f, 1.0f), 0f, 0.5f);
                    gRoof.Box(metalDark, ac + Vector3.up * 0.93f, new Vector3(1.5f, 0.06f, 1.05f), 0f, 0.5f);
                    gRoof.Cyl(metalDark, Matrix4x4.TRS(ac + Vector3.up * 0.95f, Quaternion.identity, Vector3.one), 0.36f, 0.05f, 12, 0.5f);
                    gRoof.Cyl(metalDark, Matrix4x4.TRS(ac + new Vector3(-0.45f, 0.9f, 0.3f), Quaternion.identity, Vector3.one), 0.09f, 0.34f, 8, 0.5f);
                    gRoof.Box(metalDark, ac + new Vector3(0.2f, 0.25f, 0.52f), new Vector3(0.8f, 0.5f, 0.04f), 0f, 0.5f);
                }
                // exhaust vents
                if (mi % 3 == 1)
                {
                    float vx = wx - 7.5f, vz = zc + 0.8f, vy = RoofY(vx, vz, r);
                    gRoof.Cyl(metalGrey, Matrix4x4.TRS(new Vector3(vx, vy, vz), Quaternion.identity, Vector3.one), 0.16f, 0.7f, 8, 0.5f);
                    gRoof.Cone(metalDark, Matrix4x4.TRS(new Vector3(vx, vy + 0.7f, vz), Quaternion.identity, Vector3.one), 0.26f, 0.18f, 8, 0.5f);
                }
                // satellite dish
                if (mi % 5 == 2)
                {
                    float dx = wx - 6.2f, dz = zc - 1.4f, dy = RoofY(dx, dz, r);
                    gRoof.Cyl(metalDark, Matrix4x4.TRS(new Vector3(dx, dy, dz), Quaternion.identity, Vector3.one), 0.04f, 1.1f, 6, 0.5f);
                    gRoof.Cyl(metalGrey, Matrix4x4.TRS(new Vector3(dx, dy + 1.05f, dz), Quaternion.Euler(58f, 20f, 0f), Vector3.one), 0.42f, 0.05f, 12, 0.5f, true, true);
                }
                // water tank every 7th module
                if (mi % 7 == 4)
                {
                    float tx = wx - 8.2f, tz = zc + (float)(rng.NextDouble() - 0.5), ty = RoofY(tx, tz, r);
                    Vector3 t0 = new Vector3(tx, ty, tz);
                    foreach (float lx in new[] { -0.45f, 0.45f })
                        foreach (float lz in new[] { -0.45f, 0.45f })
                            gRoof.Cyl(metalDark, Matrix4x4.TRS(t0 + new Vector3(lx, 0f, lz), Quaternion.identity, Vector3.one), 0.05f, 0.9f, 6, 0.5f);
                    gRoof.Cyl(wood, Matrix4x4.TRS(t0 + Vector3.up * 0.9f, Quaternion.identity, Vector3.one), 0.78f, 1.6f, 12, 0.5f);
                    gRoof.Cone(metalDark, Matrix4x4.TRS(t0 + Vector3.up * 2.5f, Quaternion.identity, Vector3.one), 0.86f, 0.46f, 12, 0.5f);
                }
            }

            // ---- neon blade sign + halo (every other module)
            if (mi % 2 == 0)
            {
                float sy = 4.35f + (mi % 3) * 0.25f, sz = z1 + 0.25f;
                bool pink = (blades % 2 == 0);
                Material tube = pink ? neonPink : neonCyan;
                Material halo = pink ? glowPink : glowCyan;
                float bx0 = wx + 0.02f, bx1 = wx + 1.0f, by0 = sy, by1 = sy + 1.5f, th = 0.09f;
                // dark backing plate spanning wall -> blade
                gNeon.Box(metalDark, new Vector3(wx + 0.18f, (by0 + by1) * 0.5f, sz), new Vector3(0.36f, 0.10f, 0.10f), 0f, 0.5f);
                gNeon.Box(metalDark, new Vector3((bx0 + bx1) * 0.5f + 0.08f, (by0 + by1) * 0.5f, sz), new Vector3(bx1 - bx0, by1 - by0, th), 0f, 0.5f);
                // neon tube perimeter (4 thin emissive boxes, slightly proud on both faces)
                float tc = 0.045f, zP = th * 0.5f + 0.018f;
                foreach (float zs in new[] { -1f, 1f })
                {
                    float zt = sz + zs * zP;
                    gNeon.Box(tube, new Vector3((bx0 + bx1) * 0.5f + 0.12f, by1 - 0.07f, zt), new Vector3(bx1 - bx0 - 0.2f, tc, tc), 0f, 0.5f);
                    gNeon.Box(tube, new Vector3((bx0 + bx1) * 0.5f + 0.12f, by0 + 0.07f, zt), new Vector3(bx1 - bx0 - 0.2f, tc, tc), 0f, 0.5f);
                    gNeon.Box(tube, new Vector3(bx1 - 0.02f, (by0 + by1) * 0.5f, zt), new Vector3(tc, by1 - by0 - 0.18f, tc), 0f, 0.5f);
                    // inner wave stroke
                    gNeon.Box(tube, new Vector3((bx0 + bx1) * 0.5f + 0.16f, (by0 + by1) * 0.5f, zt), new Vector3(bx1 - bx0 - 0.48f, tc, tc), 25f, 0.5f);
                    // soft halo quad, additive (Cull Off so one quad covers both sides)
                    Vector3 hc = new Vector3((bx0 + bx1) * 0.5f + 0.16f, (by0 + by1) * 0.5f, zt + zs * 0.03f);
                    gGlow.Quad(halo, hc + new Vector3(-1.25f, -1.05f, 0f), hc + new Vector3(1.25f, -1.05f, 0f), hc + new Vector3(1.25f, 1.05f, 0f), hc + new Vector3(-1.25f, 1.05f, 0f), new Vector3(0f, 0f, zs),
                        new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
                }
                blades++;
            }
        }

        // ============================================================ G) 5 hero facade modules (stepped parapet, fins, porthole, neon bands)
        float[] heroTargets = { -78f, -30f, 70f, 122f, 206f };
        int heroes = 0;
        var used = new HashSet<int>();
        foreach (float target in heroTargets)
        {
            int best = -1; float bestD = 99f;
            for (int i = 0; i < modules.Count; i++)
            {
                if (used.Contains(i) || !modules[i].hasRoof || modules[i].roofY < 7f) continue;
                float d = Mathf.Abs(modules[i].zc - target);
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0 || bestD > 5f) continue;
            used.Add(best);
            var md = modules[best];
            float wx = md.wx, zc = md.zc, r = md.roofY;
            Material st = stuccos[heroes % stuccos.Length];
            Material trim = Mat(F + "V035_Stucco_White.mat");
            Material tube = heroes % 2 == 0 ? neonCyan : neonPink;
            float span = 2.5f, baseY = 3.55f, topY = r + 2.5f, dx = wx + 0.02f;
            // two tall pilaster fins
            foreach (float sz in new[] { -span, span })
            {
                gHero.Box(st, new Vector3(dx + 0.2f, (baseY + topY) * 0.5f, zc + sz), new Vector3(0.44f, topY - baseY, 0.52f), 0f, 0.6f);
                gHero.Box(trim, new Vector3(dx + 0.34f, topY - 0.2f, zc + sz), new Vector3(0.24f, 0.34f, 0.62f), 0f, 0.6f);
                gHero.Box(tube, new Vector3(dx + 0.44f, (baseY + r) * 0.5f + 0.6f, zc + sz), new Vector3(0.06f, r - baseY - 1.6f, 0.075f), 0f, 0.6f);
            }
            // centre field panel (slightly proud stucco)
            gHero.Box(st, new Vector3(dx + 0.11f, (baseY + r) * 0.5f + 0.3f, zc), new Vector3(0.24f, r - baseY + 0.3f, span * 2f - 0.5f), 0f, 0.6f);
            // stepped parapet blocks
            gHero.Box(st, new Vector3(dx + 0.26f, r + 0.75f, zc), new Vector3(0.56f, 1.5f, 2.7f), 0f, 0.6f);
            gHero.Box(trim, new Vector3(dx + 0.26f, r + 1.56f, zc), new Vector3(0.70f, 0.14f, 2.95f), 0f, 0.6f);
            gHero.Box(st, new Vector3(dx + 0.22f, r + 0.42f, zc - 1.85f), new Vector3(0.46f, 0.84f, 1.0f), 0f, 0.6f);
            gHero.Box(st, new Vector3(dx + 0.22f, r + 0.42f, zc + 1.85f), new Vector3(0.46f, 0.84f, 1.0f), 0f, 0.6f);
            // sunburst rays on the parapet top
            for (int k = -2; k <= 2; k++)
                gHero.BoxRot(st, new Vector3(dx + 0.30f, r + 1.95f + (2 - Mathf.Abs(k)) * 0.16f, zc + k * 0.42f), Quaternion.Euler(0f, 0f, 0f), new Vector3(0.18f, 0.62f - Mathf.Abs(k) * 0.07f, 0.16f), 0.6f);
            // horizontal neon bands under the roofline
            gHero.Box(tube, new Vector3(dx + 0.26f, r - 0.35f, zc), new Vector3(0.06f, 0.075f, span * 2f - 0.6f), 0f, 0.6f);
            gHero.Box(tube, new Vector3(dx + 0.26f, r - 1.35f, zc), new Vector3(0.06f, 0.075f, span * 2f - 0.6f), 0f, 0.6f);
            // porthole window (dark reflective glass disc + emissive ring)
            float py = Mathf.Max(baseY + 2.2f, r - 3.1f);
            gHero.Cyl(glassDark, Matrix4x4.TRS(new Vector3(dx + 0.22f, py, zc), Quaternion.Euler(0f, 0f, -90f), Vector3.one), 0.52f, 0.07f, 16, 0.6f, true);
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI * 2f / 16f;
                Vector3 p = new Vector3(dx + 0.30f, py + Mathf.Sin(a) * 0.60f, zc + Mathf.Cos(a) * 0.60f);
                gHero.BoxRot(tube, p, Quaternion.Euler(-a * Mathf.Rad2Deg + 90f, 0f, 0f), new Vector3(0.055f, 0.24f, 0.055f), 0.6f);
            }
            // vertical dark-glass trim strips flanking the porthole
            gHero.Box(glassDark, new Vector3(dx + 0.235f, py, zc - 1.35f), new Vector3(0.05f, 2.6f, 0.16f), 0f, 0.6f);
            gHero.Box(glassDark, new Vector3(dx + 0.235f, py, zc + 1.35f), new Vector3(0.05f, 2.6f, 0.16f), 0f, 0.6f);
            // exterior pipe from the roof down the fin
            gHero.Cyl(metalDark, Matrix4x4.TRS(new Vector3(dx + 0.24f, baseY, zc + span + 0.42f), Quaternion.identity, Vector3.one), 0.07f, topY - baseY - 0.4f, 8, 0.5f);
            gHero.Box(metalDark, new Vector3(dx + 0.16f, r - 2.2f, zc + span + 0.42f), new Vector3(0.18f, 0.06f, 0.2f), 0f, 0.5f);
            heroes++;
            placed.Add(new Vector3(wx, 0f, zc));
        }
        // also add neon-warm accent tubes on a few storefront fascias (warm white)
        for (int mi = 1; mi < modules.Count; mi += 6)
            gNeon.Box(neonWarm, new Vector3(modules[mi].wx + 0.085f, 3.72f, modules[mi].zc), new Vector3(0.045f, 0.06f, modules[mi].z1 - modules[mi].z0 - 0.6f), 0f, 0.5f);

        // ============================================================ build combined objects
        gCurb.receiveShadows = true;
        gDecal.receiveShadows = true;
        gCurb.Build(root, true); gDecal.Build(root, true); gGlow.Build(root, true);
        gLamp.Build(root, true); gCafe.Build(root, true); gBeach.Build(root, true);
        gShop.Build(root, true); gRoof.Build(root, true); gNeon.Build(root, true); gHero.Build(root, true);

        SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[V035] detail: modules=" + modules.Count + " storefronts=" + storefronts + " awnings=" + awnings2 + " blades=" + blades + " heroes=" + heroes
            + " lamps(new)=" + lamps + " lampGlow(old)=" + oldGlow + " bollards=" + bollards + " utilityBoxes=" + utilityCount + " cafeSets=" + cafeSets
            + " showers=" + showers + " beachBins=" + bins + " curbs=2 sides, boardwalk=" + (ZEnd - ZStart).ToString("0") + "m");
    }

    // ------------------------------------------------------------------ run everything
    public static void All()
    {
        PackPBR();
        ImportV035Textures();
        Materials();
        Wear();
        Detail();
        IOSApply();
        AssetDatabase.SaveAssets();
        Debug.Log("[V035] All done");
    }
}
