using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Imports the exported Vice City map into Unity: textures, URP materials,
/// meshes, golden-hour lighting, post-processing, gameplay objects and scene.
/// Run from menu ViceCity/Build Vice City Scene or via -executeMethod ViceCityBuilder.BuildAll.
/// </summary>
public static class ViceCityBuilder
{
    const string Root = "Assets/ViceCity";
    const string TexRoot = Root + "/Textures";
    const string MatRoot = Root + "/Materials";
    const string MeshRoot = Root + "/Meshes";
    const string DataRoot = Root + "/Data";
    const string ScenePath = "Assets/Scenes/ViceCity.unity";
    const string ProfilePath = Root + "/Settings/ViceCityPostProfile.asset";

    static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

    // ---------------------------------------------------------------- colours
    static Color Lin(int r, int g, int b)
    {
        return new Color(r / 255f, g / 255f, b / 255f, 1f).linear;
    }

    static Color Lin(int r, int g, int b, float a)
    {
        return new Color(r / 255f, g / 255f, b / 255f, a).linear;
    }

    // ---------------------------------------------------------------- folders
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    static void EnsureAllFolders()
    {
        EnsureFolder(Root);
        foreach (var sub in new[]
        {
            "Materials/Environment", "Materials/Characters", "Materials/Vehicles", "Materials/Sky",
            "Meshes/Environment", "Meshes/Characters", "Meshes/Vehicles",
            "Shaders", "Scripts", "Editor", "Data", "Settings"
        })
        {
            EnsureFolder(Root + "/" + sub);
        }
        EnsureFolder("Assets/Scenes");
    }

    // ---------------------------------------------------------------- entry
    // ---------------------------------------------------------------- touch controls
    [MenuItem("ViceCity/Touch Controls/Show Touch UI In Editor Play Mode")]
    public static void ToggleTouchControlsInEditor()
    {
        bool value = !EditorPrefs.GetBool(TouchControlsConfig.EditorPrefKey, false);
        EditorPrefs.SetBool(TouchControlsConfig.EditorPrefKey, value);
        Debug.Log("[ViceCity] Touch controls in Editor Play mode: " + (value ? "ON" : "OFF"));
    }

    [MenuItem("ViceCity/Touch Controls/Show Touch UI In Editor Play Mode", true)]
    public static bool ToggleTouchControlsInEditorValidate()
    {
        Menu.SetChecked("ViceCity/Touch Controls/Show Touch UI In Editor Play Mode", EditorPrefs.GetBool(TouchControlsConfig.EditorPrefKey, false));
        return true;
    }

    [MenuItem("ViceCity/Build Vice City Scene")]
    public static void BuildAll()
    {
        Debug.Log("[ViceCity] BuildAll start");
        EnsureAllFolders();
        AssetDatabase.Refresh();
        BuildTextureImporters();
        BuildMaterials();
        BuildMeshes();
        BuildTrafficPrefabs();
        BuildScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ViceCity] BuildAll complete");
    }

    // ---------------------------------------------------------------- textures
    static void BuildTextureImporters()
    {
        if (!Directory.Exists(TexRoot)) { Debug.LogError("[ViceCity] missing textures folder"); return; }
        int count = 0;
        foreach (string file in Directory.GetFiles(TexRoot, "*.png", SearchOption.AllDirectories))
        {
            string assetPath = file.Replace('\\', '/');
            string name = Path.GetFileNameWithoutExtension(assetPath);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) continue;

            bool isNormal = name.EndsWith("_N") || name.EndsWith("_N_A") || name.EndsWith("_N_B");
            bool isRough = name.EndsWith("_R");
            bool isSign = name.StartsWith("T_Sign_") || name.StartsWith("T_StreetSign_");
            bool isFoam = name.StartsWith("T_Foam");

            imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = !isNormal && !isRough;
            imp.alphaIsTransparency = isSign || isFoam;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.wrapMode = isSign ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.mipmapEnabled = true;
            imp.maxTextureSize = 1024;
            imp.textureCompression = TextureImporterCompression.Compressed;
            imp.SaveAndReimport();
            count++;
        }
        Debug.Log("[ViceCity] configured " + count + " textures");
    }

    static Texture2D Tex(string relPathNoExt)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/" + relPathNoExt + ".png");
    }

    // ---------------------------------------------------------------- materials
    static Material SaveMat(Material mat, string folder, string name)
    {
        string path = MatRoot + "/" + folder + "/" + name + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mat, path);
        mat.name = name;
        Mats[name] = mat;
        return mat;
    }

    static Material MakeLit(string name, string folder, Color baseCol, float metallic, float smoothness,
        string baseTex = null, string normalTex = null, float bumpScale = 1f,
        string emissionTex = null, Color? emissionColor = null, bool twoSided = false)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) { Debug.LogError("[ViceCity] URP Lit shader not found"); shader = Shader.Find("Standard"); }
        var mat = new Material(shader);
        mat.SetColor("_BaseColor", baseCol);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_WorkflowMode", 1f);
        if (baseTex != null)
        {
            var t = Tex(baseTex);
            if (t != null) mat.SetTexture("_BaseMap", t);
            else Debug.LogWarning("[ViceCity] missing base texture " + baseTex);
        }
        if (normalTex != null)
        {
            var n = Tex(normalTex);
            if (n != null)
            {
                mat.SetTexture("_BumpMap", n);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
        }
        if (emissionTex != null || emissionColor.HasValue)
        {
            if (emissionTex != null)
            {
                var e = Tex(emissionTex);
                if (e != null) mat.SetTexture("_EmissionMap", e);
                else Debug.LogWarning("[ViceCity] missing emission texture " + emissionTex);
            }
            mat.SetColor("_EmissionColor", emissionColor ?? Color.white);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
        }
        if (twoSided) mat.SetFloat("_Cull", 0f);
        return SaveMat(mat, folder, name);
    }

    static void BuildMaterials()
    {
        Mats.Clear();

        // ---- simple PBR instances (ported from ue_20_materials.py / ue_50_phase2_assets.py)
        var simple = new (string n, int r, int g, int b, float m, float rough)[]
        {
            ("MI_MetalDark", 16, 16, 18, 0.85f, 0.38f),
            ("MI_Chrome", 200, 202, 208, 1.0f, 0.14f),
            ("MI_Rubber", 10, 10, 12, 0.0f, 0.90f),
            ("MI_Wood", 112, 66, 36, 0.0f, 0.72f),
            ("MI_WoodDark", 70, 42, 26, 0.0f, 0.78f),
            ("MI_Glass", 18, 70, 92, 0.72f, 0.06f),
            ("MI_DarkGlass", 8, 12, 18, 0.62f, 0.05f),
            ("MI_WhitePaint", 224, 218, 206, 0.0f, 0.50f),
            ("MI_BlackPlastic", 16, 16, 18, 0.0f, 0.55f),
            ("MI_LeafDark", 22, 60, 24, 0.0f, 0.80f),
            ("MI_RoadPaintWhite", 236, 232, 222, 0.0f, 0.55f),
            ("MI_RoadPaintYellow", 242, 194, 56, 0.0f, 0.55f),
            ("MI_CarPaint_Red", 196, 38, 32, 0.35f, 0.22f),
            ("MI_CarPaint_Teal", 26, 140, 150, 0.35f, 0.22f),
            ("MI_CarPaint_Cream", 238, 226, 196, 0.30f, 0.24f),
            ("MI_CarPaint_Pink", 236, 146, 168, 0.30f, 0.24f),
            ("MI_CarPaint_Navy", 26, 38, 84, 0.35f, 0.22f),
            ("MI_CarPaint_Yellow", 242, 190, 60, 0.30f, 0.24f),
            ("MI_CarPaint_White", 236, 232, 224, 0.30f, 0.24f),
            ("MI_CarPaint_Coral", 236, 92, 60, 0.35f, 0.22f),
            ("MI_CarPaint_Mint", 118, 206, 190, 0.30f, 0.24f),
        };
        foreach (var s in simple)
            MakeLit(s.n, "Environment", Lin(s.r, s.g, s.b), s.m, 1f - s.rough);

        // ---- cloth (two-sided, from M_Cloth)
        var cloth = new (string n, int r, int g, int b)[]
        {
            ("MI_Cloth_White", 236, 230, 220), ("MI_Cloth_Coral", 228, 96, 76), ("MI_Cloth_Teal", 36, 150, 156),
            ("MI_Cloth_Yellow", 238, 190, 88), ("MI_Cloth_Pink", 232, 126, 156), ("MI_Cloth_Orange", 236, 132, 58),
            ("MI_Cloth_Blue", 52, 86, 156), ("MI_Cloth_Cream", 244, 232, 210),
        };
        foreach (var c in cloth)
            MakeLit(c.n, "Environment", Lin(c.r, c.g, c.b), 0f, 1f - 0.86f, twoSided: true);

        // ---- awning stripes
        foreach (string style in new[] { "coral", "teal", "yellow", "pink", "orange" })
            MakeLit("MI_Awning_" + style, "Environment", Color.white, 0f, 1f - 0.86f, "Awnings/T_Awning_" + style, twoSided: true);

        // ---- emissive instances (neon, lamps, traffic lights)
        var emits = new (string n, int r, int g, int b, float inten)[]
        {
            ("MI_Emit_Warm", 255, 208, 142, 6f),
            ("MI_Emit_LampWarm", 255, 214, 158, 14f),
            ("MI_Emit_NeonPink", 255, 58, 148, 10f),
            ("MI_Emit_NeonCyan", 46, 226, 255, 10f),
            ("MI_Emit_NeonMagenta", 250, 70, 230, 10f),
            ("MI_Emit_RedLight", 255, 34, 22, 9f),
            ("MI_Emit_GreenLight", 40, 255, 130, 8f),
            ("MI_Emit_Headlight", 255, 236, 200, 12f),
            ("MI_Emit_Tail", 255, 24, 16, 6f),
            ("MI_Emit_Amber", 255, 150, 40, 8f),
        };
        foreach (var e in emits)
        {
            Color c = Lin(e.r, e.g, e.b);
            MakeLit(e.n, "Environment", c * 0.06f, 0f, 0.65f, emissionColor: c * (e.inten * 0.42f));
        }

        // ---- stucco (with stucco normal map)
        var stucco = new (string n, int r, int g, int b, float rough)[]
        {
            ("MI_Stucco_White", 232, 226, 214, 0.85f),
            ("MI_Stucco_Cream", 238, 214, 170, 0.85f),
            ("MI_Stucco_Pink", 236, 144, 164, 0.85f),
            ("MI_Stucco_Coral", 240, 116, 88, 0.85f),
            ("MI_Stucco_Peach", 242, 158, 110, 0.85f),
            ("MI_Stucco_Turquoise", 52, 170, 176, 0.82f),
            ("MI_Stucco_Mint", 118, 204, 188, 0.84f),
            ("MI_Stucco_Yellow", 242, 202, 122, 0.85f),
            ("MI_Stucco_Lavender", 170, 154, 206, 0.85f),
            ("MI_Stucco_Roof", 122, 108, 98, 0.90f),
            ("MI_Stucco_Concrete", 150, 146, 138, 0.90f),
            ("MI_Stucco_Trim", 244, 240, 230, 0.80f),
            ("MI_Stucco_BushGreen", 40, 86, 36, 0.92f),
            ("MI_Stucco_BushLight", 72, 116, 52, 0.92f),
            ("MI_Stucco_BushDark", 22, 52, 28, 0.92f),
            ("MI_Stucco_Red", 196, 44, 36, 0.70f),
        };
        foreach (var s in stucco)
            MakeLit(s.n, "Environment", Lin(s.r, s.g, s.b), 0f, 1f - s.rough, normalTex: "Ground/T_Stucco_N", bumpScale: 0.6f);

        // ---- facades (12 Art Deco hotels)
        string[] ids = { "coral", "tides", "palms", "aurora", "miramar", "neptune", "solana", "veranda", "starlite", "flamingo", "breakwater", "oceana" };
        foreach (string id in ids)
        {
            MakeLit("MI_Facade_" + id, "Environment", Color.white, 0f, 0.28f,
                baseTex: "Facades/T_Facade_" + id + "_BC",
                normalTex: null,
                emissionTex: "Facades/T_Facade_" + id + "_E",
                emissionColor: Color.white * 2.4f);
        }

        // ---- storefronts
        foreach (string st in new[] { "cafe", "boutique", "lobby", "bar", "icecream" })
        {
            MakeLit("MI_Storefront_" + st, "Environment", Color.white, 0f, 0.72f,
                baseTex: "Storefronts/T_Storefront_" + st + "_BC",
                emissionTex: "Storefronts/T_Storefront_" + st + "_E",
                emissionColor: Color.white * (st == "bar" ? 2.1f : 1.7f));
        }

        // ---- skyline tiles
        foreach (string nm in new[] { "Cream", "Pink", "Teal" })
            MakeLit("MI_Skyline_" + nm, "Environment", Color.white, 0f, 0.10f, baseTex: "Skyline/T_Skyline_" + nm);

        // ---- neon rooftop signs (custom additive shader)
        var signShader = Shader.Find("ViceCity/Sign");
        string[] signNames = { "CORAL", "TIDES", "PALMS", "AURORA", "MIRAMAR", "NEPTUNE", "SOLANA", "VERANDA", "STARLITE", "FLAMINGO", "BREAKWATER", "OCEANA", "HOTEL", "VACANCY" };
        foreach (string sn in signNames)
        {
            var mat = new Material(signShader);
            mat.SetTexture("_MainTex", Tex("Signs/T_Sign_" + sn));
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Intensity", 3.4f);
            SaveMat(mat, "Environment", "MI_Sign_" + sn);
        }

        // ---- street name signs
        MakeLit("MI_StreetSign_Ocean", "Environment", Color.white, 0f, 0.45f, baseTex: "Signs/T_StreetSign_Ocean", twoSided: true);
        MakeLit("MI_StreetSign_Espanola", "Environment", Color.white, 0f, 0.45f, baseTex: "Signs/T_StreetSign_Espanola", twoSided: true);

        // ---- ground / nature (from M_Asphalt, M_Concrete, M_Sand, M_PalmBark, M_PalmLeaf)
        MakeLit("M_Asphalt", "Environment", Color.white, 0f, 0.34f, baseTex: "Ground/T_Asphalt_BC", normalTex: "Ground/T_Asphalt_N", bumpScale: 0.9f);
        MakeLit("M_Concrete", "Environment", Color.white, 0f, 0.14f, baseTex: "Ground/T_Concrete_BC", normalTex: "Ground/T_Concrete_N", bumpScale: 0.8f);
        MakeLit("M_Sand", "Environment", Color.white, 0f, 0.10f, baseTex: "Ground/T_Sand_BC", normalTex: "Ground/T_Sand_N", bumpScale: 0.7f);
        MakeLit("M_PalmBark", "Environment", Color.white, 0f, 0.12f, baseTex: "Ground/T_PalmBark_BC", normalTex: "Ground/T_PalmBark_N", bumpScale: 1.0f);
        MakeLit("M_PalmLeaf", "Environment", Color.white, 0f, 0.38f, baseTex: "Ground/T_PalmLeaf_BC", twoSided: true);

        // ---- water (custom URP shader, ported from build_water)
        var water = new Material(Shader.Find("ViceCity/Water"));
        water.SetTexture("_NormalA", Tex("Ground/T_Water_N_A"));
        water.SetTexture("_NormalB", Tex("Ground/T_Water_N_B"));
        water.SetVector("_ScrollA", new Vector4(0.06f, 0.02f, 0, 0));
        water.SetVector("_ScrollB", new Vector4(-0.04f, 0.05f, 0, 0));
        water.SetFloat("_NormalScale", 1.0f);
        water.SetColor("_ShallowColor", Lin(40, 150, 150));
        water.SetColor("_DeepColor", Lin(8, 52, 86));
        water.SetColor("_SkyTint", Lin(255, 190, 130));
        water.SetFloat("_Smoothness", 0.88f);
        water.SetFloat("_Specular", 1.0f);
        SaveMat(water, "Environment", "M_Water");

        // ---- shore foam (custom unlit transparent shader, ported from build_foam)
        var foam = new Material(Shader.Find("ViceCity/Foam"));
        foam.SetTexture("_MainTex", Tex("Ground/T_Foam"));
        foam.SetColor("_Tint", Lin(255, 248, 238));
        foam.SetFloat("_Opacity", 1.0f);
        SaveMat(foam, "Environment", "M_ShoreFoam");

        // ---- player materials
        var player = new (string n, int r, int g, int b, float m, float rough)[]
        {
            ("MI_Player_Jacket", 32, 184, 178, 0f, 0.72f),
            ("MI_Player_Shirt", 250, 246, 236, 0f, 0.80f),
            ("MI_Player_Pants", 28, 42, 66, 0f, 0.85f),
            ("MI_Player_Skin", 214, 152, 108, 0f, 0.60f),
            ("MI_Player_Hair", 44, 28, 22, 0f, 0.72f),
            ("MI_Player_Shoes", 245, 245, 240, 0f, 0.45f),
            ("MI_Player_Shades", 12, 14, 18, 0.3f, 0.12f),
        };
        foreach (var p in player)
            MakeLit(p.n, "Characters", Lin(p.r, p.g, p.b), p.m, 1f - p.rough);

        // ---- sports car materials
        var car = new (string n, int r, int g, int b, float m, float rough)[]
        {
            ("MI_Car_Body", 255, 79, 42, 0.55f, 0.22f),
            ("MI_Car_Body2", 20, 22, 26, 0.35f, 0.32f),
            ("MI_Car_Glass", 14, 26, 36, 0.60f, 0.06f),
            ("MI_Car_Trim", 16, 17, 20, 0.10f, 0.55f),
            ("MI_Car_Tire", 11, 11, 12, 0f, 0.92f),
            ("MI_Car_Rim", 204, 208, 214, 0.92f, 0.22f),
            ("MI_Car_Plate", 238, 238, 226, 0f, 0.50f),
        };
        foreach (var c in car)
            MakeLit(c.n, "Vehicles", Lin(c.r, c.g, c.b), c.m, 1f - c.rough);
        MakeLit("MI_Car_HeadLight", "Vehicles", Lin(255, 244, 214) * 0.1f, 0f, 0.6f, emissionColor: Lin(255, 244, 214) * 3.0f);
        MakeLit("MI_Car_TailLight", "Vehicles", Lin(255, 36, 24) * 0.1f, 0f, 0.6f, emissionColor: Lin(255, 36, 24) * 3.4f);

        // ---- golden hour skybox material
        var sky = new Material(Shader.Find("ViceCity/Skybox"));
        sky.SetColor("_TopColor", Lin(114, 84, 50));
        sky.SetColor("_MidColor", Lin(190, 132, 70));
        sky.SetColor("_HorizonColor", Lin(255, 208, 130));
        sky.SetColor("_GroundColor", Lin(90, 70, 54));
        sky.SetColor("_SunColor", Lin(255, 244, 212));
        sky.SetVector("_SunDir", new Vector4(0.551f, 0.182f, 0.817f, 0f));
        sky.SetFloat("_SunSize", 0.036f);
        sky.SetFloat("_Exposure", 0.95f);
        SaveMat(sky, "Sky", "Sky_GoldenHour");

        Debug.Log("[ViceCity] built " + Mats.Count + " materials");
    }

    // ---------------------------------------------------------------- meshes
    class MeshData
    {
        public Mesh mesh;
        public string[] matNames;
    }

    static MeshData LoadVCMesh(string name, string folder)
    {
        string bytesPath = DataRoot + "/" + name + ".vcmesh.bytes";
        if (!File.Exists(bytesPath)) { Debug.LogError("[ViceCity] missing mesh data " + bytesPath); return null; }

        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv0 = new List<Vector2>();
        var uv1 = new List<Vector2>();
        var colors = new List<Color>();
        var tris = new List<List<int>>();
        var matNames = new List<string>();

        using (var br = new BinaryReader(File.OpenRead(bytesPath)))
        {
            char[] magic = br.ReadChars(4);
            int groups = br.ReadInt32();
            for (int g = 0; g < groups; g++)
            {
                int matLen = br.ReadInt32();
                string matName = System.Text.Encoding.UTF8.GetString(br.ReadBytes(matLen));
                int vc = br.ReadInt32();
                int tc = br.ReadInt32();
                int baseIndex = verts.Count;
                for (int i = 0; i < vc; i++) verts.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                for (int i = 0; i < vc; i++) normals.Add(new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                for (int i = 0; i < vc; i++) uv0.Add(new Vector2(br.ReadSingle(), br.ReadSingle()));
                for (int i = 0; i < vc; i++) uv1.Add(new Vector2(br.ReadSingle(), br.ReadSingle()));
                for (int i = 0; i < vc; i++) colors.Add(new Color(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()));
                var t = new List<int>(tc * 3);
                for (int i = 0; i < tc * 3; i++) t.Add(br.ReadInt32() + baseIndex);
                tris.Add(t);
                matNames.Add(matName);
            }
        }

        var mesh = new Mesh();
        mesh.name = name;
        mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uv0);
        mesh.SetUVs(1, uv1);
        mesh.SetColors(colors);
        mesh.subMeshCount = tris.Count;
        for (int s = 0; s < tris.Count; s++) mesh.SetTriangles(tris[s], s, false);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();

        string assetPath = MeshRoot + "/" + folder + "/" + name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(mesh, assetPath);

        return new MeshData { mesh = mesh, matNames = matNames.ToArray() };
    }

    static readonly Dictionary<string, MeshData> Meshes = new Dictionary<string, MeshData>();

    static void BuildMeshes()
    {
        Meshes.Clear();
        string[] env = { "SM_Road", "SM_Beach", "SM_Ocean", "SM_ShoreFoam", "SM_ArtDeco_Strip", "SM_Skyline", "SM_StreetProps", "SM_Palms", "SM_BeachProps", "SM_ParkedCars" };
        foreach (string n in env) Meshes[n] = LoadVCMesh(n, "Environment");
        foreach (string n in new[] { "SM_Player_Torso", "SM_Player_ArmL", "SM_Player_ArmR", "SM_Player_LegL", "SM_Player_LegR" })
            Meshes[n] = LoadVCMesh(n, "Characters");
        foreach (string n in new[] { "SM_SportsCar", "SM_CarWheel" }) Meshes[n] = LoadVCMesh(n, "Vehicles");
        Debug.Log("[ViceCity] imported " + Meshes.Count + " meshes");
    }

    static Material[] ResolveMaterials(string[] names)
    {
        var arr = new Material[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            if (!Mats.TryGetValue(names[i], out arr[i]))
            {
                Debug.LogWarning("[ViceCity] no material for group " + names[i]);
                arr[i] = Mats["MI_WhitePaint"];
            }
        }
        return arr;
    }

    static GameObject AddMeshObject(Transform parent, string goName, string meshName, bool addCollider, bool castShadows, bool receiveShadows = true)
    {
        var go = new GameObject(goName);
        if (parent != null) go.transform.SetParent(parent, false);
        if (!Meshes.TryGetValue(meshName, out MeshData md) || md == null) return go;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = md.mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = ResolveMaterials(md.matNames);
        mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = receiveShadows;
        if (addCollider)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = md.mesh;
        }
        return go;
    }

    static Transform AddPart(Transform parent, string goName, string meshName, Vector3 localPos)
    {
        var go = new GameObject(goName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        var md = Meshes[meshName];
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = md.mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = ResolveMaterials(md.matNames);
        return go.transform;
    }

    // ---------------------------------------------------------------- traffic car prefabs
    const string TrafficPrefabFolder = Root + "/Resources/Traffic";

    static readonly (string name, int r, int g, int b)[] TrafficColours =
    {
        ("Teal", 26, 140, 150),
        ("Cream", 238, 226, 196),
        ("Pink", 236, 146, 168),
        ("Yellow", 242, 190, 60),
        ("Navy", 26, 38, 84),
        ("White", 236, 232, 224),
        ("Mint", 118, 206, 190),
        ("Coral", 236, 92, 60),
    };

    /// <summary>Material group names stored in a .vcmesh.bytes file.</summary>
    static string[] ReadMeshMaterialNames(string name)
    {
        string bytesPath = DataRoot + "/" + name + ".vcmesh.bytes";
        var names = new List<string>();
        using (var br = new BinaryReader(File.OpenRead(bytesPath)))
        {
            br.ReadChars(4);
            int groups = br.ReadInt32();
            for (int g = 0; g < groups; g++)
            {
                int matLen = br.ReadInt32();
                string matName = System.Text.Encoding.UTF8.GetString(br.ReadBytes(matLen));
                int vc = br.ReadInt32();
                int tc = br.ReadInt32();
                br.BaseStream.Seek((long)vc * 56 + (long)tc * 12, SeekOrigin.Current);
                names.Add(matName);
            }
        }
        return names.ToArray();
    }

    static Material CarMat(string matName)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/Vehicles/" + matName + ".mat");
        if (m == null)
        {
            Debug.LogWarning("[ViceCity] traffic prefabs: missing material " + matName);
            m = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/Vehicles/MI_Car_Body.mat");
        }
        return m;
    }

    [MenuItem("ViceCity/Build Traffic Car Prefabs")]
    public static void BuildTrafficPrefabs()
    {
        EnsureFolder(TrafficPrefabFolder);
        EnsureFolder(MatRoot + "/Vehicles");

        Material baseBody = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/Vehicles/MI_Car_Body.mat");
        Mesh bodyMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshRoot + "/Vehicles/SM_SportsCar.asset");
        Mesh wheelMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshRoot + "/Vehicles/SM_CarWheel.asset");
        if (baseBody == null || bodyMesh == null || wheelMesh == null)
        {
            Debug.LogError("[ViceCity] traffic prefabs: missing car assets (run BuildAll once)");
            return;
        }

        string[] bodyNames = ReadMeshMaterialNames("SM_SportsCar");
        string[] wheelNames = ReadMeshMaterialNames("SM_CarWheel");
        var bodyBaseMats = new Material[bodyNames.Length];
        for (int i = 0; i < bodyNames.Length; i++) bodyBaseMats[i] = CarMat(bodyNames[i]);
        var wheelMats = new Material[wheelNames.Length];
        for (int i = 0; i < wheelNames.Length; i++) wheelMats[i] = CarMat(wheelNames[i]);
        int paintIndex = System.Array.IndexOf(bodyNames, "MI_Car_Body");

        PhysicsMaterial slippery = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(Root + "/Settings/CarSlippery.physicMaterial");
        if (slippery == null)
        {
            slippery = new PhysicsMaterial("CarSlippery")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f
            };
            AssetDatabase.CreateAsset(slippery, Root + "/Settings/CarSlippery.physicMaterial");
        }

        foreach (var c in TrafficColours)
        {
            string matPath = MatRoot + "/Vehicles/MI_Car_Body_" + c.name + ".mat";
            Material bodyMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (bodyMat == null)
            {
                bodyMat = new Material(baseBody);
                AssetDatabase.CreateAsset(bodyMat, matPath);
            }
            bodyMat.name = "MI_Car_Body_" + c.name;
            bodyMat.SetColor("_BaseColor", Lin(c.r, c.g, c.b));
            EditorUtility.SetDirty(bodyMat);

            var root = new GameObject("TrafficCar_" + c.name);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1100f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.5f;
            rb.useGravity = true;
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.62f, 0f);
            box.size = new Vector3(1.92f, 1.25f, 4.6f);
            box.material = slippery;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(visual, false);
            bodyGo.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            var bodyMr = bodyGo.AddComponent<MeshRenderer>();
            var bodyMats = (Material[])bodyBaseMats.Clone();
            if (paintIndex >= 0) bodyMats[paintIndex] = bodyMat;
            bodyMr.sharedMaterials = bodyMats;

            Transform Wheel(string wn, float x, float y, float z)
            {
                var wg = new GameObject(wn);
                wg.transform.SetParent(visual, false);
                wg.transform.localPosition = new Vector3(x, y, z);
                wg.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
                wg.AddComponent<MeshRenderer>().sharedMaterials = wheelMats;
                return wg.transform;
            }
            Transform fl = Wheel("WheelFL", -0.84f, 0.34f, 1.35f);
            Transform fr = Wheel("WheelFR", 0.84f, 0.34f, 1.35f);
            Transform rl = Wheel("WheelRL", -0.84f, 0.34f, -1.35f);
            Transform rr = Wheel("WheelRR", 0.84f, 0.34f, -1.35f);

            var car = root.AddComponent<CarController>();
            car.rb = rb;
            car.visual = visual;
            car.frontWheels = new[] { fl, fr };
            car.rearWheels = new[] { rl, rr };
            car.vehicleClass = VehicleClass.Sports;

            var ai = root.AddComponent<TrafficAI>();
            ai.car = car;
            ai.enabled = false;
            var ec = root.AddComponent<EnterableCar>();
            ec.car = car;
            ec.ai = ai;
            ec.hasDriver = true;

            string prefabPath = TrafficPrefabFolder + "/TrafficCar_" + c.name + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ViceCity] built " + TrafficColours.Length + " traffic car prefabs in " + TrafficPrefabFolder);
    }

    // ---------------------------------------------------------------- post profile
    static void ConfigurePostProfile()
    {
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath) != null) AssetDatabase.DeleteAsset(ProfilePath);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.55f);
        bloom.scatter.Override(0.62f);
        bloom.tint.Override(new Color(1f, 0.92f, 0.80f));
        bloom.highQualityFiltering.Override(false);

        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);

        var ca = profile.Add<ColorAdjustments>(true);
        ca.postExposure.Override(0.45f);
        ca.contrast.Override(12f);
        ca.saturation.Override(10f);
        ca.colorFilter.Override(new Color(1f, 0.95f, 0.85f));

        var wb = profile.Add<WhiteBalance>(true);
        wb.temperature.Override(8f);
        wb.tint.Override(2f);

        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.26f);
        vig.smoothness.Override(0.45f);
        vig.color.Override(new Color(0.10f, 0.05f, 0.02f));

        var grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.12f);
        grain.response.Override(0.8f);

        foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- scene
    static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---- render settings: golden hour sky, fog, ambient
        RenderSettings.skybox = Mats["Sky_GoldenHour"];
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 0.9f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0018f;
        RenderSettings.fogColor = new Color(0.95f, 0.64f, 0.36f, 1f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.reflectionIntensity = 1.0f;

        // ---- sun (ported from ue_40_level.py: pitch -10.5, yaw 214, colour 255/201/148)
        var sunGo = new GameObject("Golden Hour Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Lin(255, 201, 148);
        sun.intensity = 3.0f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.92f;
        sun.shadowBias = 0.05f;
        sun.shadowNormalBias = 0.5f;
        sunGo.transform.rotation = Quaternion.LookRotation(new Vector3(-0.551f, -0.182f, -0.817f), Vector3.up);
        RenderSettings.sun = sun;

        // ---- global post-processing volume
        ConfigurePostProfile();
        var volGo = new GameObject("Global Volume");
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);

        // ---- environment meshes (same grouping as ue_40_level.py)
        var envRoot = new GameObject("Environment").transform;
        AddMeshObject(envRoot, "Boulevard, Side Street & Sidewalks", "SM_Road", true, true);
        AddMeshObject(envRoot, "Beach Sand", "SM_Beach", true, true);
        AddMeshObject(envRoot, "Ocean", "SM_Ocean", false, false, true);
        AddMeshObject(envRoot, "Shore Foam", "SM_ShoreFoam", false, false, false);
        AddMeshObject(envRoot, "Art Deco Hotel Strip", "SM_ArtDeco_Strip", true, true);
        AddMeshObject(envRoot, "City Backdrop", "SM_Skyline", true, true);
        AddMeshObject(envRoot, "Street Furniture & Signals", "SM_StreetProps", false, true);
        AddMeshObject(envRoot, "Palm Trees", "SM_Palms", false, true);
        AddMeshObject(envRoot, "Beach Umbrellas, Loungers & Lifeguard Tower", "SM_BeachProps", false, true);
        AddMeshObject(envRoot, "Parked Cars", "SM_ParkedCars", true, true);

        // ---- camera
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 62f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 4000f;
        cam.allowHDR = true;
        cam.allowMSAA = true;
        cam.clearFlags = CameraClearFlags.Skybox;
        camGo.AddComponent<AudioListener>();
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.renderShadows = true;
        camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        camGo.transform.position = new Vector3(8.8f, 2.45f, -94.8f);
        camGo.transform.rotation = Quaternion.Euler(8f, 7f, 0f);
        var follow = camGo.AddComponent<ThirdPersonCamera>();

        // ---- player character (parts from g_player.py)
        var playerGo = new GameObject("Player");
        playerGo.transform.position = new Vector3(12.3f, 0.22f, -88f);
        var cc = playerGo.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.36f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.slopeLimit = 45f;
        cc.stepOffset = 0.35f;
        cc.skinWidth = 0.04f;

        var model = new GameObject("Model").transform;
        model.SetParent(playerGo.transform, false);
        Transform torso = AddPart(model, "Torso", "SM_Player_Torso", new Vector3(0f, 0.94f, 0f));
        Transform armL = AddPart(model, "ArmL", "SM_Player_ArmL", new Vector3(-0.255f, 1.51f, 0f));
        Transform armR = AddPart(model, "ArmR", "SM_Player_ArmR", new Vector3(0.255f, 1.51f, 0f));
        Transform legL = AddPart(model, "LegL", "SM_Player_LegL", new Vector3(-0.095f, 0.94f, 0f));
        Transform legR = AddPart(model, "LegR", "SM_Player_LegR", new Vector3(0.095f, 0.94f, 0f));
        model.localRotation = Quaternion.Euler(0f, 0f, 0f);

        var player = playerGo.AddComponent<PlayerController>();
        player.cameraTransform = camGo.transform;
        player.followCam = follow;
        player.model = model;
        player.torso = torso;
        player.armL = armL;
        player.armR = armR;
        player.legL = legL;
        player.legR = legR;

        // ---- sports car (body + wheel from g_sportscar.py)
        var carGo = new GameObject("SportsCar");
        carGo.transform.position = new Vector3(4.6f, 0.02f, -76f);
        carGo.transform.rotation = Quaternion.identity; // car +Z points east along the boulevard
        var rb = carGo.AddComponent<Rigidbody>();
        rb.mass = 1100f;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.5f;
        rb.useGravity = true;
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        var box = carGo.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.62f, 0f);
        box.size = new Vector3(1.92f, 1.25f, 4.6f);
        var carFriction = new PhysicsMaterial("CarSlippery")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum,
            bounciness = 0f
        };
        box.material = carFriction;

        var visual = new GameObject("Visual").transform;
        visual.SetParent(carGo.transform, false);
        visual.localRotation = Quaternion.identity; // mesh already faces Unity +Z

        // body local rotation identity under Visual
        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(visual, false);
        var bodyMd = Meshes["SM_SportsCar"];
        bodyGo.AddComponent<MeshFilter>().sharedMesh = bodyMd.mesh;
        bodyGo.AddComponent<MeshRenderer>().sharedMaterials = ResolveMaterials(bodyMd.matNames);

        Transform Wheel(string wn, float x, float y, float z)
        {
            var wg = new GameObject(wn);
            wg.transform.SetParent(visual, false);
            wg.transform.localPosition = new Vector3(x, y, z);
            var md = Meshes["SM_CarWheel"];
            wg.AddComponent<MeshFilter>().sharedMesh = md.mesh;
            wg.AddComponent<MeshRenderer>().sharedMaterials = ResolveMaterials(md.matNames);
            return wg.transform;
        }
        // Unity local: x right, y up, z forward (Unreal x fwd=1.35, y right=0.84, z up=0.34)
        Transform fl = Wheel("WheelFL", -0.84f, 0.34f, 1.35f);
        Transform fr = Wheel("WheelFR", 0.84f, 0.34f, 1.35f);
        Transform rl = Wheel("WheelRL", -0.84f, 0.34f, -1.35f);
        Transform rr = Wheel("WheelRR", 0.84f, 0.34f, -1.35f);

        var car = carGo.AddComponent<CarController>();
        car.rb = rb;
        car.visual = visual;
        car.frontWheels = new[] { fl, fr };
        car.rearWheels = new[] { rl, rr };
        car.player = player;
        player.car = car;

        // ---- ambient traffic spawner (pooled cars are created at runtime from Resources/Traffic prefabs)
        var trafficGo = new GameObject("Traffic System");
        trafficGo.AddComponent<CarSpawner>();

        // camera follow target
        follow.target = playerGo.transform;
        follow.distance = 5.4f;
        follow.height = 1.5f;
        follow.yaw = 0f;
        follow.pitch = 12f;

        // ---- on-screen touch controls (runtime-built UI; MobileTouchControls also bootstraps itself in Play mode)
        var touchGo = new GameObject("Mobile Touch Controls");
        touchGo.AddComponent<MobileTouchControls>();

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log("[ViceCity] scene saved=" + saved + " -> " + ScenePath);
    }
}
