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
/// v0.3.4 editor pass: swaps the hero meshes for realistic free models (SportCar_3, R1, PalmTreePack,
/// GamedevDreamer armature), wires PBR materials, road wear, decals, street clutter, static flags and probes.
/// Every step is a public static method so it can be run on its own (unity command script run --entry ...).
/// </summary>
public static partial class V034Builder
{
    public const string Root = "Assets/ViceCity";
    public const string V034 = Root + "/V034";
    public const string MatDir = V034 + "/Materials";
    public const string TexDir = Root + "/Textures/V034";
    public const string PrefabDir = V034 + "/Prefabs";
    public const string MeshDir = V034 + "/Meshes";
    public const string ScenePath = "Assets/Scenes/ViceCity.unity";

    public const string Car3Fbx = "Assets/SportCar/Models/SportCar_3/Normal/SportCar_3.fbx";
    public const string WheelFbx = "Assets/SportCar/Models/Wheel/Wheel.fbx";
    public const string Car3TexDir = "Assets/SportCar/Models/SportCar_3/Normal/Textures";
    public const string R1Fbx = "Assets/HYPER SPORT/V1 Race Cars/R1/R1 FBX/R1 .fbx";
    public const string R1TexDir = "Assets/HYPER SPORT/V1 Race Cars/R1/R1 TEXTURES";
    public const string PalmFbx = "Assets/PalmTreePack/Models/Palm1/Palm_1_1.fbx";
    public const string PalmTexDir = "Assets/PalmTreePack/Textures/Palm";
    public const string PlayerPrefab = "Assets/GamedevDreamer/Prefabs/PlayerArmature.prefab";

    // ------------------------------------------------------------------ helpers
    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    static void EnsureDirs()
    {
        EnsureFolder(V034); EnsureFolder(MatDir); EnsureFolder(TexDir); EnsureFolder(PrefabDir); EnsureFolder(MeshDir);
        EnsureFolder(MatDir + "/Car3"); EnsureFolder(MatDir + "/R1"); EnsureFolder(MatDir + "/Palm");
        EnsureFolder(MatDir + "/Props"); EnsureFolder(MatDir + "/Decals"); EnsureFolder(MatDir + "/Road");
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
        if (t == null) Debug.LogWarning("[V034] texture missing: " + path);
        return t;
    }

    static Material Mat(string path)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) Debug.LogWarning("[V034] material missing: " + path);
        return m;
    }

    public static void SetInstancing(Material m)
    {
        if (m == null) return;
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
    }

    static Material SaveMat(Material m, string dir, string name)
    {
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

    static Material NewClearCoat(string name, string dir, Texture2D baseMap, Texture2D flakeNormal, Texture2D mask, Color tint, float smoothness = 0.88f)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Complex Lit"));
        mat.name = name;
        mat.SetColor("_BaseColor", tint);
        mat.SetTexture("_BaseMap", baseMap);
        mat.SetTexture("_BumpMap", flakeNormal);
        mat.SetTexture("_MetallicGlossMap", mask);
        mat.SetFloat("_BumpScale", 0.35f);
        mat.SetFloat("_Metallic", 1f);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_GlossMapScale", 1f);
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetFloat("_ClearCoat", 1f);
        mat.SetFloat("_ClearCoatMask", 0.85f);
        mat.SetFloat("_ClearCoatSmoothness", 0.9f);
        mat.EnableKeyword("_CLEARCOAT");
        mat.enableInstancing = true;
        return SaveMat(mat, dir, name);
    }

    static Material NewTransparentLit(string name, string dir, Texture2D tex, Color tint, float alpha, float metallic, float smoothness, Vector2? tiling = null)
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.name = name;
        mat.SetFloat("_Surface", 1f);          // transparent
        mat.SetFloat("_Blend", 0f);            // alpha
        mat.SetFloat("_SrcBlend", 5f);         // SrcAlpha
        mat.SetFloat("_DstBlend", 10f);        // OneMinusSrcAlpha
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
        if (tex != null) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", tiling ?? Vector2.one); }
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetOverrideTag("Queue", "Transparent");
        mat.renderQueue = 3000;
        mat.enableInstancing = true;
        return SaveMat(mat, dir, name);
    }

    static Mesh FindMesh(Transform root, string name)
    {
        if (root == null) return null;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && mf.sharedMesh.name == name) return mf.sharedMesh;
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name && t.GetComponent<MeshFilter>() != null) return t.GetComponent<MeshFilter>().sharedMesh;
        return null;
    }

    static GameObject InstantiateAsset(string path)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null) { Debug.LogError("[V034] asset missing: " + path); return null; }
        return UnityEngine.Object.Instantiate(asset);
    }

    // ------------------------------------------------------------------ mesh simplify (vertex clustering)
    /// <summary>Real geometry reduction: vertex clustering decimation that keeps UVs and submeshes. LODs only.</summary>
    public static Mesh Simplify(Mesh src, float targetRatio, string assetName)
    {
        if (src == null) return null;
        Vector3[] v = src.vertices;
        Vector2[] uv = src.uv;
        Vector3[] nrm = src.normals;
        int subCount = src.subMeshCount;
        int totalTris = src.triangles.Length / 3;
        int targetTris = Mathf.Max(24, Mathf.RoundToInt(totalTris * targetRatio));

        Bounds b = src.bounds;
        float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));

        Mesh Build(float cell)
        {
            var map = new Dictionary<long, int>();
            var sv = new List<Vector3>(); var suv = new List<Vector2>(); var sn = new List<Vector3>();
            var remap = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                long kx = (long)Mathf.Floor((v[i].x - b.min.x) / cell);
                long ky = (long)Mathf.Floor((v[i].y - b.min.y) / cell);
                long kz = (long)Mathf.Floor((v[i].z - b.min.z) / cell);
                long key = (kx & 0x1FFFFF) | ((ky & 0x1FFFFF) << 21) | ((kz & 0x1FFFFF) << 42);
                if (!map.TryGetValue(key, out int idx))
                {
                    idx = sv.Count; map[key] = idx;
                    sv.Add(Vector3.zero); suv.Add(uv.Length > 0 ? uv[i] : Vector2.zero); sn.Add(nrm.Length > 0 ? nrm[i] : Vector3.up);
                }
                remap[i] = idx;
            }
            // cluster positions = average
            var count = new int[sv.Count];
            for (int i = 0; i < v.Length; i++) { int idx = remap[i]; sv[idx] = sv[idx] + v[i]; count[idx]++; }
            for (int i = 0; i < sv.Count; i++) sv[i] = sv[i] / Mathf.Max(1, count[i]);
            var trisBySub = new List<List<int>>();
            var seen = new HashSet<long>();
            for (int s = 0; s < subCount; s++)
            {
                var list = new List<int>();
                int[] t = src.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    int a = remap[t[i]], bb = remap[t[i + 1]], c = remap[t[i + 2]];
                    if (a == bb || bb == c || a == c) continue;
                    // drop duplicate faces in the same submesh
                    long faceKey = ((long)s << 48) ^ (long)(Mathf.Min(a, Mathf.Min(bb, c)) | (Mathf.Max(a, Mathf.Max(bb, c)) << 16) | ((a + bb + c - Mathf.Min(a, Mathf.Min(bb, c)) - Mathf.Max(a, Mathf.Max(bb, c))) << 32));
                    if (!seen.Add(faceKey)) continue;
                    list.Add(a); list.Add(bb); list.Add(c);
                }
                trisBySub.Add(list);
            }
            var m = new Mesh();
            m.name = assetName;
            m.indexFormat = sv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(sv);
            m.SetUVs(0, suv);
            m.SetNormals(sn);
            m.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++) m.SetTriangles(trisBySub[s], s, false);
            m.RecalculateBounds();
            m.RecalculateNormals();
            return m;
        }

        float lo = maxDim * 0.004f, hi = maxDim * 0.25f;
        Mesh best = null; int bestDiff = int.MaxValue;
        for (int iter = 0; iter < 14; iter++)
        {
            float mid = (lo + hi) * 0.5f;
            Mesh m = Build(mid);
            int tris = m.triangles.Length / 3;
            int diff = Mathf.Abs(tris - targetTris);
            if (diff < bestDiff) { bestDiff = diff; if (best != null) UnityEngine.Object.DestroyImmediate(best); best = m; }
            else UnityEngine.Object.DestroyImmediate(m);
            if (tris > targetTris) lo = mid; else hi = mid;
        }
        best.name = assetName;
        string path = MeshDir + "/" + assetName + ".asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(best, path);
        return best;
    }

    // ------------------------------------------------------------------ texture import settings
    public static void ImportSettings()
    {
        // v0.3.4 procedural wear/decal textures: 1024 max, ASTC on iPhone, normal maps + linear masks handled by suffix.
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir });
        int changed = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string file = Path.GetFileNameWithoutExtension(path);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            bool isN = file.EndsWith("_N");
            bool isG = file.EndsWith("_G");
            bool isCookie = file.Contains("HeadlightCookie");
            bool isFx = file.Contains("HeadlightCone") || file.Contains("SmokePuff") || file.Contains("SkidMark");
            bool dirty = false;
            var wantType = isN ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != wantType) { imp.textureType = wantType; dirty = true; }
            bool wantSrgb = !(isN || isG || isCookie);
            if (imp.sRGBTexture != wantSrgb) { imp.sRGBTexture = wantSrgb; dirty = true; }
            if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; dirty = true; }
            if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; dirty = true; }
            bool alphaTrans = file.StartsWith("T_Decal_") || isFx;
            if (imp.alphaIsTransparency != alphaTrans) { imp.alphaIsTransparency = alphaTrans; dirty = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat && file.StartsWith("T_Decal_")) { imp.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (imp.textureCompression != TextureImporterCompression.Compressed) { imp.textureCompression = TextureImporterCompression.Compressed; dirty = true; }
            var ios = imp.GetPlatformTextureSettings("iPhone");
            if (!ios.overridden || ios.format != TextureImporterFormat.ASTC_6x6 || ios.maxTextureSize != 1024)
            {
                ios.overridden = true; ios.name = "iPhone"; ios.format = TextureImporterFormat.ASTC_6x6; ios.maxTextureSize = 1024;
                ios.compressionQuality = 50; imp.SetPlatformTextureSettings(ios); dirty = true;
            }
            if (dirty) { imp.SaveAndReimport(); changed++; }
        }
        Debug.Log("[V034] import settings: V034 textures updated " + changed + "/" + guids.Length);
    }

    // ------------------------------------------------------------------ materials
    public static void Materials()
    {
        EnsureDirs();
        // ---- road / paving wear (v0.3.4 generated)
        NewLit("V034_Road", MatDir + "/Road", baseMap: Tex(TexDir + "/T_RoadWear_BC.png"), normalMap: Tex(TexDir + "/T_RoadWear_N.png"), maskMap: Tex(TexDir + "/T_RoadWear_G.png"), tiling: new Vector2(0.25f, 0.25f));
        NewLit("V034_Paving", MatDir + "/Road", baseMap: Tex(TexDir + "/T_PavingWear_BC.png"), normalMap: Tex(TexDir + "/T_PavingWear_N.png"), maskMap: Tex(TexDir + "/T_PavingWear_G.png"), tiling: new Vector2(0.5f, 0.5f));

        // ---- decals
        NewTransparentLit("V034_Decal_Puddle", MatDir + "/Decals", Tex(TexDir + "/T_Decal_Puddle.png"), new Color(0.16f, 0.19f, 0.22f, 1f), 0.62f, 0.05f, 0.96f);
        NewTransparentLit("V034_Decal_Oil", MatDir + "/Decals", Tex(TexDir + "/T_Decal_Oil.png"), new Color(0.05f, 0.05f, 0.055f, 1f), 0.55f, 0.0f, 0.45f);
        NewTransparentLit("V034_Decal_WallAO", MatDir + "/Decals", Tex(TexDir + "/T_Decal_WallAO.png"), new Color(0.08f, 0.07f, 0.065f, 1f), 0.62f, 0f, 0.15f);
        NewTransparentLit("V034_Decal_Grime", MatDir + "/Decals", Tex(TexDir + "/T_Decal_GrimeStreak.png"), new Color(0.10f, 0.085f, 0.075f, 1f), 0.55f, 0f, 0.15f);
        NewTransparentLit("V034_Decal_Gutter", MatDir + "/Decals", Tex(TexDir + "/T_Decal_Gutter.png"), new Color(0.09f, 0.085f, 0.08f, 1f), 0.5f, 0f, 0.2f);

        // ---- palm
        var trunkTex = Tex(PalmTexDir + "/Trunk/4/Palm_Trunk_4_Albedo.png");
        var leafTex = Tex(PalmTexDir + "/Leafs/Palm_1_filled.psd");
        NewLit("V034_Palm_Trunk", MatDir + "/Palm", baseMap: trunkTex, smoothness: 0.22f, bumpScale: 0.8f);
        var frond = new Material(Shader.Find("ViceCity/PalmWind"));
        frond.name = "V034_Palm_Leaf";
        frond.SetTexture("_BaseMap", leafTex);
        frond.SetColor("_BaseColor", new Color(1f, 1f, 1f, 1f));
        frond.SetFloat("_Cutoff", 0.35f);
        frond.SetColor("_SSSColor", new Color(0.55f, 0.72f, 0.22f, 1f));
        frond.SetFloat("_Translucency", 0.55f);
        // v0.4.0 palm wind: displacement is in world metres (0.20 m at the frond tips, 0.04 m flutter),
        // weight from object-space height above the palm origin (the old palm mesh has no vertex colours).
        frond.SetFloat("_WindMode", 0f);
        frond.SetFloat("_PalmHeight", 43.7f);
        frond.SetFloat("_WindStrength", 0.20f);
        frond.SetFloat("_WindSpeed", 1.0f);
        frond.SetFloat("_SwayPower", 2.0f);
        frond.SetFloat("_Flutter", 0.04f);
        frond.enableInstancing = true;
        frond = SaveMat(frond, MatDir + "/Palm", "V034_Palm_Leaf");

        // ---- SportCar_3 (Car_3_Normal_1) materials
        string cd = MatDir + "/Car3", ct = Car3TexDir;
        var paintN = Tex(Root + "/Textures/Photo/T_CarPaint_N.png");
        var paintG = Tex(Root + "/Textures/Photo/T_CarPaint_G.png");
        var bodyTex = Tex(ct + "/Body_Base_Color_1.png");
        NewClearCoat("V034_Car3_Body", cd, bodyTex, paintN, paintG, new Color(1f, 1f, 1f, 1f));
        NewLit("V034_Car3_Plastic", cd, baseMap: Tex(ct + "/Plastic_Base_Color.png"), metallic: 0.05f, smoothness: 0.42f);
        NewLit("V034_Car3_Windows", cd, baseMap: Tex(ct + "/Windows_Base_Color.png"), metallic: 0.35f, smoothness: 0.9f, baseColor: new Color(0.55f, 0.62f, 0.68f, 1f));
        NewLit("V034_Car3_FrontWindow", cd, baseMap: Tex(ct + "/Front_Window_Base_Color.png"), metallic: 0.3f, smoothness: 0.93f, baseColor: new Color(0.5f, 0.58f, 0.64f, 1f));
        NewLit("V034_Car3_UnderCar", cd, baseMap: Tex(ct + "/Mud_Base_Color.png"), metallic: 0.1f, smoothness: 0.2f);
        NewLit("V034_Car3_Mud", cd, baseMap: Tex(ct + "/Mud_Base_Color.png"), metallic: 0.0f, smoothness: 0.18f);
        NewLit("V034_Car3_Steel", cd, metallic: 0.92f, smoothness: 0.72f, baseColor: new Color(0.62f, 0.64f, 0.67f, 1f));
        NewLit("V034_Car3_Projector", cd, baseMap: Tex(ct + "/Front_Light_Base_Color.png"), metallic: 0.6f, smoothness: 0.92f, emissionMap: Tex(ct + "/Front_Light_Base_Color.png"), emission: new Color(1.4f, 1.3f, 1.1f, 1f));
        NewLit("V034_Car3_HeadLight", cd, baseMap: Tex(ct + "/Front_Light_Base_Color.png"), metallic: 0.5f, smoothness: 0.9f, emissionMap: Tex(ct + "/Front_Light_Base_Color.png"), emission: new Color(2.6f, 2.35f, 1.9f, 1f));
        NewLit("V034_Car3_Rear_Light", cd, baseMap: Tex(ct + "/Rear_Light_Base_Color.png"), metallic: 0.3f, smoothness: 0.8f, emissionMap: Tex(ct + "/Rear_Light_Base_Color.png"), emission: new Color(2.4f, 0.32f, 0.18f, 1f));
        NewLit("V034_Car3_Wheel", cd, baseMap: Tex("Assets/SportCar/Textures/Wheel.png"), metallic: 0.35f, smoothness: 0.55f);

        // ---- R1 (HYPER SPORT) uses the pack's own URP Lit materials; make instancing-safe copies for traffic colours
        string rt = R1TexDir;
        string[] colourNames = { "red", "yellow", "blue green", "dark" };
        foreach (string cn in colourNames)
        {
            string safe = cn.Replace(" ", "");
            NewLit("V034_R1_Body_" + safe, MatDir + "/R1", baseMap: Tex(rt + "/R1 Body " + cn + ".png"), normalMap: Tex(rt + "/R1 Body Normal.png"), emissionMap: Tex(rt + "/R1 Body lumi.png"), emission: new Color(1.6f, 1.6f, 1.6f, 1f), metallic: 0.45f, smoothness: 0.86f, bumpScale: 0.8f);
            NewLit("V034_R1_Wheel_" + safe, MatDir + "/R1", baseMap: Tex(rt + "/R1 Wheel " + cn + ".png"), normalMap: Tex(rt + "/R1 wheel Normal.png"), emissionMap: Tex(rt + "/R1 Wheel lumi.png"), emission: new Color(1.2f, 1.2f, 1.2f, 1f), metallic: 0.5f, smoothness: 0.6f, bumpScale: 0.8f);
        }
        NewLit("V034_R1_Glass", MatDir + "/R1", baseMap: Tex(rt + "/R1 Windscreen.png"), metallic: 0.3f, smoothness: 0.94f, baseColor: new Color(0.45f, 0.52f, 0.58f, 1f));
        NewLit("V034_R1_Steering", MatDir + "/R1", baseMap: Tex(rt + "/R1 Steering wheel.png"), metallic: 0.1f, smoothness: 0.5f);
        NewLit("V034_R1_HeadLight", MatDir + "/R1", metallic: 0.4f, smoothness: 0.9f, baseColor: new Color(0.85f, 0.88f, 0.92f, 1f), emission: new Color(2.6f, 2.4f, 2.0f, 1f));
        NewLit("V034_R1_RearLight", MatDir + "/R1", metallic: 0.3f, smoothness: 0.85f, baseColor: new Color(0.5f, 0.05f, 0.04f, 1f), emission: new Color(2.6f, 0.24f, 0.12f, 1f));

        AssetDatabase.SaveAssets();
        Debug.Log("[V034] materials done");
    }


    // ------------------------------------------------------------------ combine helpers
    class MeshAcc
    {
        public List<Vector3> v = new List<Vector3>();
        public List<Vector3> n = new List<Vector3>();
        public List<Vector2> uv = new List<Vector2>();
        public List<List<int>> tris = new List<List<int>>();
        public List<Material> mats = new List<Material>();
        public int Sub(Material m)
        {
            int i = mats.IndexOf(m);
            if (i >= 0) return i;
            mats.Add(m); tris.Add(new List<int>());
            return mats.Count - 1;
        }
        public void Add(Mesh m, Matrix4x4 toSpace, Material[] srcMats)
        {
            if (m == null) return;
            Vector3[] mv = m.vertices, mn = m.normals; Vector2[] muv = m.uv;
            Matrix4x4 nm = toSpace.inverse.transpose;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                Material mat = srcMats != null && s < srcMats.Length && srcMats[s] != null ? srcMats[s] : srcMats != null && srcMats.Length > 0 ? srcMats[0] : null;
                int sub = Sub(mat);
                int baseIndex = v.Count;
                for (int i = 0; i < mv.Length; i++)
                {
                    v.Add(toSpace.MultiplyPoint3x4(mv[i]));
                    n.Add((mn.Length > 0 ? nm.MultiplyVector(mn[i]) : Vector3.up).normalized);
                    uv.Add(muv.Length > 0 ? muv[i] : Vector2.zero);
                }
                int[] t = m.GetTriangles(s);
                var list = tris[sub];
                for (int i = 0; i < t.Length; i++) list.Add(baseIndex + t[i]);
            }
        }
        public Mesh ToMesh(string name)
        {
            var m = new Mesh();
            m.name = name;
            m.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.subMeshCount = tris.Count;
            for (int s = 0; s < tris.Count; s++) m.SetTriangles(tris[s], s, false);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Collects every renderer under root into one mesh in 'space' local coordinates, one submesh per material.</summary>
    static Mesh CombineAll(Transform root, Transform space, out Material[] mats)
    {
        var acc = new MeshAcc();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Matrix4x4 toSpace = space.worldToLocalMatrix * r.transform.localToWorldMatrix;
            acc.Add(mf.sharedMesh, toSpace, r.sharedMaterials);
        }
        mats = acc.mats.ToArray();
        return acc.ToMesh("combined");
    }

    /// <summary>Builds a LODGroup on the root with real decimated meshes for the far LODs.</summary>
    static LODGroup AddLods(GameObject lodRoot, Renderer[] lod0, Vector3 extraOffset, float scale, string baseName, float ratio1, float ratio2, float[] heights)
    {
        var acc = new MeshAcc();
        Transform space = lodRoot.transform;
        foreach (var r in lod0)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            acc.Add(mf.sharedMesh, space.worldToLocalMatrix * r.transform.localToWorldMatrix, r.sharedMaterials);
        }
        Material[] mats = acc.mats.ToArray();
        Mesh full = acc.ToMesh(baseName + "_full");

        Mesh m1 = Simplify(full, ratio1, baseName + "_LOD1");
        Mesh m2 = Simplify(full, ratio2, baseName + "_LOD2");
        UnityEngine.Object.DestroyImmediate(full);

        Renderer AddLod(int idx, Mesh mesh)
        {
            var go = new GameObject(baseName + "_LOD" + idx);
            go.transform.SetParent(lodRoot.transform, false);
            go.transform.localPosition = extraOffset;
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.On;
            return mr;
        }
        Renderer r1 = AddLod(1, m1);
        Renderer r2 = AddLod(2, m2);

        var group = lodRoot.AddComponent<LODGroup>();
        group.SetLODs(new[]
        {
            new LOD(heights[0], lod0),
            new LOD(heights[1], new[] { r1 }),
            new LOD(heights[2], new[] { r2 })
        });
        group.fadeMode = LODFadeMode.None;
        group.animateCrossFading = false;
        group.RecalculateBounds();
        return group;
    }

    // ------------------------------------------------------------------ hero car
    [MenuItem("ViceCity/v0.3.4/Swap Hero Car")]
    public static void HeroCar()
    {
        var scene = OpenScene();
        var carGo = GameObject.Find("SportsCar");
        if (carGo == null) { Debug.LogError("[V034] SportsCar not found"); return; }
        var visual = carGo.transform.Find("Visual");
        if (visual == null) { Debug.LogError("[V034] Visual not found"); return; }
        // idempotent: remove everything under Visual
        for (int i = visual.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(visual.GetChild(i).gameObject);

        const float s = 0.5f;
        float groundOff = 1.56f * s;

        GameObject car3 = InstantiateAsset(Car3Fbx);
        if (car3 == null) return;
        car3.name = "Car3Temp";
        Transform tBody1 = car3.transform.Find("Body1");
        if (tBody1 == null) { Debug.LogError("[V034] Car3 Body1 missing"); UnityEngine.Object.DestroyImmediate(car3); return; }
        Mesh bodyMesh = tBody1.GetComponent<MeshFilter>().sharedMesh;
        Material[] bodyMats =
        {
            Mat(MatDir + "/Car3/V034_Car3_Body.mat"), Mat(MatDir + "/Car3/V034_Car3_Plastic.mat"), Mat(MatDir + "/Car3/V034_Car3_FrontWindow.mat"),
            Mat(MatDir + "/Car3/V034_Car3_UnderCar.mat"), Mat(MatDir + "/Car3/V034_Car3_Projector.mat"), Mat(MatDir + "/Car3/V034_Car3_Windows.mat")
        };

        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(visual, false);
        bodyGo.transform.localPosition = new Vector3(0f, groundOff, 0f);
        bodyGo.transform.localRotation = Quaternion.identity;
        bodyGo.transform.localScale = Vector3.one * s;
        bodyGo.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
        var bodyMr = bodyGo.AddComponent<MeshRenderer>();
        bodyMr.sharedMaterials = bodyMats;
        bodyMr.shadowCastingMode = ShadowCastingMode.On;

        // child part meshes keep their FBX local transforms (relative to the model root)
        (string node, string mat)[] parts =
        {
            ("FLight", "/Car3/V034_Car3_HeadLight.mat"), ("Mud1", "/Car3/V034_Car3_Mud.mat"), ("Plastics", "/Car3/V034_Car3_Plastic.mat"),
            ("RLight", "/Car3/V034_Car3_Rear_Light.mat"), ("Steels", "/Car3/V034_Car3_Steel.mat"), ("Windows1", "/Car3/V034_Car3_Windows.mat")
        };
        foreach (var p in parts)
        {
            Transform src = car3.transform.Find(p.node);
            if (src == null) { Debug.LogWarning("[V034] Car3 part missing " + p.node); continue; }
            var go = new GameObject(p.node);
            go.transform.SetParent(bodyGo.transform, false);
            go.transform.localPosition = src.localPosition;
            go.transform.localRotation = src.localRotation;
            go.transform.localScale = src.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mat(MatDir + p.mat);
            mr.shadowCastingMode = ShadowCastingMode.On;
        }

        // wheels
        GameObject wheelSrc = InstantiateAsset(WheelFbx);
        Mesh wheelMesh = null;
        if (wheelSrc != null)
        {
            foreach (var mf in wheelSrc.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) { wheelMesh = mf.sharedMesh; break; }
            UnityEngine.Object.DestroyImmediate(wheelSrc);
        }
        Material wheelMat = Mat(MatDir + "/Car3/V034_Car3_Wheel.mat");
        Transform Wheel(string wn, float x, float y, float z)
        {
            var wg = new GameObject(wn);
            wg.transform.SetParent(visual, false);
            wg.transform.localPosition = new Vector3(x * s, y * s, z * s);
            wg.transform.localRotation = Quaternion.identity;
            wg.transform.localScale = Vector3.one * s;
            wg.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
            var mr = wg.AddComponent<MeshRenderer>();
            mr.sharedMaterial = wheelMat;
            return wg.transform;
        }
        Transform fl = Wheel("WheelFL", -1.58f, 0.80f, 2.65f);
        Transform fr = Wheel("WheelFR", 1.62f, 0.80f, 2.65f);
        Transform rl = Wheel("WheelRL", -1.58f, 0.80f, -2.75f);
        Transform rr = Wheel("WheelRR", 1.62f, 0.80f, -2.75f);
        UnityEngine.Object.DestroyImmediate(car3);

        // LODs for the hero car: LOD1 ~40 %, LOD2 ~12 %, using real decimated meshes
        var lod0 = new List<Renderer> { bodyMr };
        foreach (var r in bodyGo.GetComponentsInChildren<Renderer>(true)) if (r != bodyMr) lod0.Add(r);
        foreach (var w in new[] { fl, fr, rl, rr }) lod0.Add(w.GetComponent<Renderer>());
        var lg = AddLods(visual.gameObject, lod0.ToArray(), Vector3.zero, 1f, "SM_SportsCar_v034", 0.40f, 0.12f, new[] { 0.16f, 0.06f, 0.02f });

        var car = carGo.GetComponent<CarController>();
        if (car != null)
        {
            car.frontWheels = new[] { fl, fr };
            car.rearWheels = new[] { rl, rr };
            car.wheelRadius = 0.38f;
            EditorUtility.SetDirty(car);
        }
        SaveScene(scene);
        Debug.Log("[V034] hero car swapped: tris lod0=" + (bodyMesh.triangles.Length / 3 + 4 * (wheelMesh != null ? wheelMesh.triangles.Length / 3 : 0)) + " lod0Renderers=" + lod0.Count + " lodGroup=" + (lg != null));
    }

    // ------------------------------------------------------------------ R1 visual builder (traffic + parked)
    static readonly (string variant, string body, string wheel)[] R1Colours =
    {
        ("Teal", "bluegreen", "bluegreen"), ("Cream", "yellow", "yellow"), ("Pink", "red", "red"), ("Yellow", "yellow", "yellow"),
        ("Navy", "dark", "dark"), ("White", "yellow", "yellow"), ("Mint", "bluegreen", "bluegreen"), ("Coral", "red", "red"), ("Sedan", "yellow", "yellow")
    };

    /// <summary>Builds the R1 LOD hierarchy under 'visual' (Visual/Body + LOD1/LOD2 + LODGroup on Visual). Returns the model root.</summary>
    static GameObject BuildR1Visual(Transform visual, string bodyColour, string wheelColour, out Transform[] front, out Transform[] rear)
    {
        for (int i = visual.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(visual.GetChild(i).gameObject);

        GameObject r1 = InstantiateAsset(R1Fbx);
        if (r1 == null) { front = new Transform[0]; rear = new Transform[0]; return null; }
        r1.name = "R1Temp";

        Material bodyMat = Mat(MatDir + "/R1/V034_R1_Body_" + bodyColour + ".mat");
        Material wheelMat = Mat(MatDir + "/R1/V034_R1_Wheel_" + wheelColour + ".mat");
        Material glassMat = Mat(MatDir + "/R1/V034_R1_Glass.mat");
        Material steerMat = Mat(MatDir + "/R1/V034_R1_Steering.mat");
        Material headMat = Mat(MatDir + "/R1/V034_R1_HeadLight.mat");
        Material rearMat = Mat(MatDir + "/R1/V034_R1_RearLight.mat");

        const float s = 0.74f;
        Transform[] lodNodes = { r1.transform.Find("R1_LOD0"), r1.transform.Find("R1_LOD1"), r1.transform.Find("R1_LOD2") };
        if (lodNodes[0] == null) { Debug.LogError("[V034] R1_LOD0 missing"); UnityEngine.Object.DestroyImmediate(r1); front = new Transform[0]; rear = new Transform[0]; return null; }

        void ApplyMats(Transform t)
        {
            foreach (var mr in t.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.name;
                Material[] ms = mr.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    string mn = ms[i] != null ? ms[i].name : "";
                    if (mn.Contains("005")) ms[i] = bodyMat;
                    else if (mn.Contains("074")) ms[i] = wheelMat;
                    else if (mn.Contains("075")) ms[i] = glassMat;
                    else if (mn.Contains("028")) ms[i] = steerMat;
                    else if (mn.Contains("080") || mn.Contains("081")) ms[i] = headMat;
                    else if (mn.Contains("082") || mn.Contains("083")) ms[i] = rearMat;
                    else ms[i] = bodyMat;
                }
                mr.sharedMaterials = ms;
            }
        }
        // LOD0 body node keeps the name "Body" so CarController finds it
        GameObject bodyGo = lodNodes[0].gameObject;
        bodyGo.transform.SetParent(visual, false);
        bodyGo.name = "Body";
        Transform l1 = lodNodes[1], l2 = lodNodes[2];
        // compute offset: lift so the lowest renderer point sits at y = 0.03
        ApplyMats(bodyGo.transform);
        float minY = float.MaxValue;
        foreach (var mr in bodyGo.GetComponentsInChildren<Renderer>(true))
        {
            var b = mr.bounds;
            // bounds are in world space of the temp hierarchy; convert to the bodyGo local frame
            Vector3 local = bodyGo.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            if (local.y < minY) minY = local.y;
        }
        float offY = 0.03f - minY * s;
        Vector3 lod0Lp = bodyGo.transform.localPosition;
        bodyGo.transform.localScale = Vector3.one * s;
        bodyGo.transform.localPosition = new Vector3(lod0Lp.x * s, offY, lod0Lp.z * s);
        bodyGo.transform.localRotation = Quaternion.identity;

        void PlaceLod(Transform t, int idx)
        {
            Vector3 lp = t.localPosition;
            t.SetParent(visual, false);
            t.name = "LOD" + idx;
            ApplyMats(t);
            t.localScale = Vector3.one * s;
            t.localPosition = new Vector3(lp.x * s, offY + (lp.y - lod0Lp.y) * s, lp.z * s);
            t.localRotation = Quaternion.identity;
        }
        if (l1 != null) PlaceLod(l1, 1);
        if (l2 != null) PlaceLod(l2, 2);
        UnityEngine.Object.DestroyImmediate(r1);

        // wheel pivots (children of Body, LOD0 names contain "wheel_LOD0")
        var f = new List<Transform>(); var r = new List<Transform>();
        foreach (Transform c in bodyGo.transform)
        {
            string n = c.name;
            if (n.IndexOf("wheel", StringComparison.OrdinalIgnoreCase) < 0 || n.IndexOf("Steering", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if (n.IndexOf("Front", StringComparison.OrdinalIgnoreCase) >= 0) f.Add(c); else if (n.IndexOf("Rear", StringComparison.OrdinalIgnoreCase) >= 0) r.Add(c);
        }
        front = f.ToArray(); rear = r.ToArray();

        // LODGroup on Visual
        var lod0 = new List<Renderer>(bodyGo.GetComponentsInChildren<Renderer>(true));
        var group = visual.gameObject.AddComponent<LODGroup>();
        var lods = new List<LOD> { new LOD(0.14f, lod0.ToArray()) };
        if (l1 != null) lods.Add(new LOD(0.055f, l1.GetComponentsInChildren<Renderer>(true)));
        if (l2 != null) lods.Add(new LOD(0.022f, l2.GetComponentsInChildren<Renderer>(true)));
        group.SetLODs(lods.ToArray());
        group.fadeMode = LODFadeMode.None;
        group.animateCrossFading = false;
        group.RecalculateBounds();
        return bodyGo;
    }

    [MenuItem("ViceCity/v0.3.4/Swap Traffic + Parked Cars")]
    public static void TrafficAndParked()
    {
        var scene = OpenScene();
        // ---- traffic prefabs
        string trafficDir = Root + "/Resources/Traffic";
        foreach (var col in R1Colours)
        {
            string path = trafficDir + "/TrafficCar_" + col.variant + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[V034] no traffic prefab " + path); continue; }
            var contents = PrefabUtility.LoadPrefabContents(path);
            var visual = contents.transform.Find("Visual");
            if (visual == null) { PrefabUtility.UnloadPrefabContents(contents); continue; }
            var lgs = contents.GetComponents<LODGroup>();
            foreach (var old in lgs) UnityEngine.Object.DestroyImmediate(old);
            var oldGroup = visual.GetComponent<LODGroup>();
            if (oldGroup != null) UnityEngine.Object.DestroyImmediate(oldGroup);
            Transform[] front, rear;
            BuildR1Visual(visual, col.body, col.wheel, out front, out rear);
            var car = contents.GetComponent<CarController>();
            if (car != null && front.Length >= 2 && rear.Length >= 2)
            {
                car.frontWheels = front; car.rearWheels = rear;
                // wheel radius: R1 wheel diameter 0.96 * 0.74 / 2
                car.wheelRadius = 0.355f;
            }
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
            Debug.Log("[V034] traffic prefab rebuilt: " + col.variant + " front=" + front.Length + " rear=" + rear.Length);
        }

        // ---- parked cars: hide old low-poly renderer (keep its mesh collider), place realistic instanced cars
        GameObject oldParked = GameObject.Find("Parked Cars");
        if (oldParked != null)
        {
            var mr = oldParked.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = false;
            var mf = oldParked.GetComponent<MeshFilter>();
            if (mf != null) { mf.sharedMesh = null; }
        }
        GameObject oldRoot = GameObject.Find("Parked Cars (v0.3.4)");
        if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot);

        // static parked-car prefab (LOD model only, no scripts, no collider)
        EnsureFolder(PrefabDir);
        var parkedPrefabs = new Dictionary<string, GameObject>();
        foreach (string v in new[] { "red", "yellow", "bluegreen", "dark" })
        {
            string pp = PrefabDir + "/V034_ParkedCar_" + v + ".prefab";
            var tmp = new GameObject("ParkedCar_" + v);
            var vis = new GameObject("Visual").transform;
            vis.SetParent(tmp.transform, false);
            Transform[] f, r;
            BuildR1Visual(vis, v, v, out f, out r);
            var saved = PrefabUtility.SaveAsPrefabAsset(tmp, pp);
            UnityEngine.Object.DestroyImmediate(tmp);
            parkedPrefabs[v] = saved;
        }

        var root = new GameObject("Parked Cars (v0.3.4)").transform;
        root.SetParent(GameObject.Find("Environment").transform, false);
        float[] zs = { -124f, -99f, -73f, -49f, -20f, 7f, 58f, 74f, 104f, 128f, -110f, -62f, -36f, -6f, 52f, 86f, 114f, 142f, 176f };
        string[] order = { "red", "yellow", "bluegreen", "dark" };
        int n = 0;
        for (int i = 0; i < zs.Length; i++)
        {
            float x = i < 10 ? -7.85f : 7.85f;
            string v = order[i % order.Length];
            var go = (GameObject)PrefabUtility.InstantiatePrefab(parkedPrefabs[v], root);
            go.name = "Parked Car " + (i + 1).ToString("00") + " (" + v + ")";
            go.transform.position = new Vector3(x, 0.03f, zs[i]);
            go.transform.rotation = Quaternion.Euler(0f, (i % 2 == 0) ? 0f : 180f, 0f);
            n++;
        }
        SaveScene(scene);
        Debug.Log("[V034] traffic + parked cars rebuilt, parked instances=" + n);
    }

    // ------------------------------------------------------------------ palms
    [MenuItem("ViceCity/v0.3.4/Swap Palms")]
    public static void Palms()
    {
        var scene = OpenScene();
        EnsureFolder(PrefabDir);
        string palmPrefabPath = PrefabDir + "/V034_Palm.prefab";

        // ---- build palm prefab
        GameObject fbx = InstantiateAsset(PalmFbx);
        if (fbx == null) return;
        Mesh palmMesh = null;
        foreach (var mf in fbx.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) { palmMesh = mf.sharedMesh; break; }
        UnityEngine.Object.DestroyImmediate(fbx);
        if (palmMesh == null) { Debug.LogError("[V034] palm mesh missing"); return; }

        Material trunk = Mat(MatDir + "/Palm/V034_Palm_Trunk.mat");
        Material leaf = Mat(MatDir + "/Palm/V034_Palm_Leaf.mat");
        Material[] palmMats = { trunk, trunk, leaf };   // submesh order: Palm_Center, Palm_Trunk, Palm_Leaf

        var palmRoot = new GameObject("V034_Palm");
        var l0 = new GameObject("LOD0");
        l0.transform.SetParent(palmRoot.transform, false);
        l0.AddComponent<MeshFilter>().sharedMesh = palmMesh;
        var l0r = l0.AddComponent<MeshRenderer>();
        l0r.sharedMaterials = palmMats;
        l0r.shadowCastingMode = ShadowCastingMode.On;
        l0r.receiveShadows = true;

        // decimated far LODs (real vertex clustering reduction, same materials/wind)
        Mesh m1 = Simplify(palmMesh, 0.42f, "SM_Palm_v034_LOD1");
        Mesh m2 = Simplify(palmMesh, 0.16f, "SM_Palm_v034_LOD2");
        GameObject Add(int i, Mesh m)
        {
            var g = new GameObject("LOD" + i);
            g.transform.SetParent(palmRoot.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterials = palmMats;
            return g;
        }
        GameObject g1 = Add(1, m1), g2 = Add(2, m2);
        var group = palmRoot.AddComponent<LODGroup>();
        group.SetLODs(new[]
        {
            new LOD(0.30f, new[] { l0r }),
            new LOD(0.12f, new[] { g1.GetComponent<Renderer>() }),
            new LOD(0.035f, new[] { g2.GetComponent<Renderer>() })
        });
        group.fadeMode = LODFadeMode.None;
        group.animateCrossFading = false;
        group.RecalculateBounds();
        // trunk collider (the old palm prefab had a trunk MeshCollider on LOD0)
        var cap = palmRoot.AddComponent<CapsuleCollider>();
        cap.radius = 1.6f; cap.height = 30f; cap.center = new Vector3(0f, 15f, 0f); cap.direction = 1;
        var prefab = PrefabUtility.SaveAsPrefabAsset(palmRoot, palmPrefabPath);
        UnityEngine.Object.DestroyImmediate(palmRoot);

        // ---- replace every old palm instance in the scene
        var roots = new List<Transform>();
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t.name == "LP_Palm_Tree_02_LOD" && t.parent != null) roots.Add(t.parent);
        }
        const float scaleFactor = 5.72f / 43.7f;   // old LOD0 was 5.72 m tall, new palm mesh is 43.7 units tall
        int swapped = 0;
        foreach (var old in roots)
        {
            Vector3 pos = old.position; Quaternion rot = old.rotation; float sc = old.lossyScale.y * scaleFactor;
            string nm = old.name;
            Transform parent = old.parent;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.name = nm;
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = new Vector3(sc, sc, sc);
            UnityEngine.Object.DestroyImmediate(old.gameObject);
            swapped++;
        }
        SaveScene(scene);
        Debug.Log("[V034] palms swapped=" + swapped + " prefabTris lod0=" + (palmMesh.triangles.Length / 3) + " lod1=" + (m1.triangles.Length / 3) + " lod2=" + (m2.triangles.Length / 3));
    }

    // ------------------------------------------------------------------ player character
    [MenuItem("ViceCity/v0.3.4/Swap Player Character")]
    public static void Player()
    {
        var scene = OpenScene();
        var playerGo = GameObject.Find("Player");
        if (playerGo == null) { Debug.LogError("[V034] Player not found"); return; }
        var model = playerGo.transform.Find("Model");
        if (model == null) { Debug.LogError("[V034] Player/Model not found"); return; }

        // keep the old character as a separate light "FleeingDriver" prefab (CarSpawner clones it for drivers)
        BuildFleeingDriverPrefab(model);

        // remove old limb parts
        foreach (string nm in new[] { "Torso", "ArmL", "ArmR", "LegL", "LegR" })
        {
            Transform old = model.Find(nm);
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        }
        Transform oldHuman = model.Find("Human");
        if (oldHuman != null) UnityEngine.Object.DestroyImmediate(oldHuman.gameObject);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        if (prefab == null) { Debug.LogError("[V034] player prefab missing " + PlayerPrefab); return; }
        var human = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
        human.name = "Human";
        human.transform.localPosition = Vector3.zero;
        human.transform.localRotation = Quaternion.identity;
        human.transform.localScale = Vector3.one;

        var anim = human.GetComponent<Animator>();
        if (anim == null) anim = human.AddComponent<Animator>();
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        if (anim.runtimeAnimatorController == null)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/GamedevDreamer/Controller/ThirdPersonController/Character/Animations/ThirdPerson.controller");
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
        }
        var rig = human.GetComponent<PlayerRig>();
        if (rig == null) rig = human.AddComponent<PlayerRig>();

        // weapon anchor: WeaponSystem parents gun models to player.armR; keep one at the right hand bone
        Transform anchor = model.Find("ArmR");
        if (anchor != null) UnityEngine.Object.DestroyImmediate(anchor.gameObject);
        var anchorGo = new GameObject("ArmR");
        Transform hand = null;
        foreach (var t in human.GetComponentsInChildren<Transform>(true))
            if (t.name.IndexOf("RightHand", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("Hand_R", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("Right_Hand", StringComparison.OrdinalIgnoreCase) >= 0) { hand = t; break; }
        if (hand != null)
        {
            anchorGo.transform.SetParent(hand, false);
            anchorGo.transform.localPosition = Vector3.zero;
            anchorGo.transform.localRotation = Quaternion.Euler(-100f, 0f, 0f);
        }
        else anchorGo.transform.SetParent(human.transform, false);

        var player = playerGo.GetComponent<PlayerController>();
        if (player != null)
        {
            player.rig = rig;
            player.torso = null; player.armL = null; player.armR = anchorGo.transform; player.legL = null; player.legR = null;
            EditorUtility.SetDirty(player);
        }
        EditorUtility.SetDirty(rig);

        // 2K textures: ASTC on iPhone
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/GamedevDreamer/Controller/ThirdPersonController/Character/Textures" }))
        {
            string tp = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(tp) as TextureImporter;
            if (imp == null) continue;
            imp.maxTextureSize = 2048;
            var ios = imp.GetPlatformTextureSettings("iPhone");
            ios.overridden = true; ios.name = "iPhone"; ios.format = TextureImporterFormat.ASTC_6x6; ios.maxTextureSize = 2048;
            imp.SetPlatformTextureSettings(ios);
            imp.SaveAndReimport();
        }
        SaveScene(scene);
        Debug.Log("[V034] player swapped: rig=" + (rig != null) + " animator=" + (anim != null) + " controller=" + (anim != null && anim.runtimeAnimatorController != null) + " hand=" + (hand != null ? hand.name : "null"));
    }

    static void BuildFleeingDriverPrefab(Transform model)
    {
        string path = Root + "/Resources/FleeingDriver.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
        var parts = new[] { ("Torso", "SM_Player_Torso", new Vector3(0f, 0.94f, 0f)), ("ArmL", "SM_Player_ArmL", new Vector3(-0.255f, 1.51f, 0f)), ("ArmR", "SM_Player_ArmR", new Vector3(0.255f, 1.51f, 0f)), ("LegL", "SM_Player_LegL", new Vector3(-0.095f, 0.94f, 0f)), ("LegR", "SM_Player_LegR", new Vector3(0.095f, 0.94f, 0f)) };
        var root = new GameObject("FleeingDriver");
        EnsureFolder(Root + "/Resources");
        foreach (var p in parts)
        {
            Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Meshes/Characters/" + p.Item2 + ".asset");
            Transform old = model.Find(p.Item1);
            var go = new GameObject(p.Item1);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = p.Item3;
            if (m != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = m;
                Material[] mats = null;
                if (old != null && old.GetComponent<Renderer>() != null) mats = old.GetComponent<Renderer>().sharedMaterials;
                if (mats != null && mats.Length > 0) go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            }
        }
        PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
    }

    /// <summary>Parents the weapon anchor ArmR under the rig's right hand bone (so gun models follow the hand).</summary>
    public static void FixPlayerAnchor()
    {
        var scene = OpenScene();
        var playerGo = GameObject.Find("Player");
        if (playerGo == null) return;
        var model = playerGo.transform.Find("Model");
        var human = model != null ? model.Find("Human") : null;
        if (human == null) { Debug.LogError("[V034] Player/Model/Human missing"); return; }
        Transform hand = null;
        foreach (var t in human.GetComponentsInChildren<Transform>(true))
            if (t.name.IndexOf("Right_Hand", StringComparison.OrdinalIgnoreCase) >= 0 || t.name.IndexOf("RightHand", StringComparison.OrdinalIgnoreCase) >= 0) { hand = t; break; }
        // remove every old anchor (there may be one under Human and one under the hand bone)
        foreach (var t in human.GetComponentsInChildren<Transform>(true).ToArray())
            if (t != null && t.name == "ArmR" && t != human) UnityEngine.Object.DestroyImmediate(t.gameObject);
        foreach (var t in model.GetComponentsInChildren<Transform>(true).ToArray())
            if (t != null && t.name == "ArmR" && t.parent == model) UnityEngine.Object.DestroyImmediate(t.gameObject);
        // strip the template scripts (StarterAssets ThirdPersonController moved the model with its own gravity)
        foreach (var mb in human.GetComponents<MonoBehaviour>())
        {
            if (mb == null || mb is PlayerRig) continue;
            string tn = mb.GetType().FullName ?? "";
            if (tn.StartsWith("StarterAssets") || tn.StartsWith("UnityEngine.InputSystem"))
            {
                if (mb is UnityEngine.InputSystem.PlayerInput pi) pi.enabled = false;
                UnityEngine.Object.DestroyImmediate(mb);
            }
        }
        var ownCc = human.GetComponent<CharacterController>();
        if (ownCc != null) UnityEngine.Object.DestroyImmediate(ownCc);
        var ownAnim = human.GetComponent<Animator>();
        if (ownAnim != null) { ownAnim.applyRootMotion = false; ownAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate; ownAnim.updateMode = AnimatorUpdateMode.Normal; }
        human.localPosition = Vector3.zero;
        human.localRotation = Quaternion.identity;
        var anchorGo = new GameObject("ArmR");
        if (hand != null)
        {
            anchorGo.transform.SetParent(hand, false);
            anchorGo.transform.localPosition = Vector3.zero;
            anchorGo.transform.localRotation = Quaternion.Euler(-100f, 0f, 0f);
            anchorGo.transform.localScale = Vector3.one;
        }
        else anchorGo.transform.SetParent(human, false);
        var player = playerGo.GetComponent<PlayerController>();
        if (player != null) { player.armR = anchorGo.transform; EditorUtility.SetDirty(player); }
        SaveScene(scene);
        Debug.Log("[V034] player anchor ArmR under " + (hand != null ? hand.name : "Human") + " (player.armR=" + (player != null && player.armR != null) + ")");
    }

    // ------------------------------------------------------------------ run all swaps
    public static void MeshSwapAll()
    {
        HeroCar();
        TrafficAndParked();
        Palms();
        Player();
        AssetDatabase.SaveAssets();
        Debug.Log("[V034] MeshSwapAll done");
    }


    static GameObject Quad(string name, Transform parent, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, bool shadows = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = true;
        mr.lightProbeUsage = LightProbeUsage.BlendProbes;
        go.layer = 0;
        return go;
    }

    // ------------------------------------------------------------------ road wear materials on the existing road/paving
    public static void Wear()
    {
        EnsureDirs();
        // asphalt: 4 m tile (road UVs are in metres), oil/tar/track roughness in the G map
        var asphalt = Mat(Root + "/Materials/Environment/M_Asphalt.mat");
        if (asphalt != null)
        {
            asphalt.SetTexture("_BaseMap", Tex(TexDir + "/T_RoadWear_BC.png"));
            asphalt.SetTexture("_MainTex", Tex(TexDir + "/T_RoadWear_BC.png"));
            asphalt.SetTexture("_BumpMap", Tex(TexDir + "/T_RoadWear_N.png"));
            asphalt.SetTexture("_MetallicGlossMap", Tex(TexDir + "/T_RoadWear_G.png"));
            SetTiling(asphalt, 0.25f);
            asphalt.SetFloat("_BumpScale", 1.1f);
            asphalt.SetFloat("_Metallic", 1f);
            asphalt.SetFloat("_Smoothness", 1f);
            asphalt.SetFloat("_GlossMapScale", 1f);
            asphalt.EnableKeyword("_NORMALMAP");
            asphalt.EnableKeyword("_METALLICSPECGLOSSMAP");
            asphalt.enableInstancing = true;
            EditorUtility.SetDirty(asphalt);
        }
        // sidewalk pavers: 2 m tile
        var paving = Mat(Root + "/Materials/Environment/MI_Paving.mat");
        if (paving != null)
        {
            paving.SetTexture("_BaseMap", Tex(TexDir + "/T_PavingWear_BC.png"));
            paving.SetTexture("_MainTex", Tex(TexDir + "/T_PavingWear_BC.png"));
            paving.SetTexture("_BumpMap", Tex(TexDir + "/T_PavingWear_N.png"));
            paving.SetTexture("_MetallicGlossMap", Tex(TexDir + "/T_PavingWear_G.png"));
            SetTiling(paving, 0.5f);
            paving.SetFloat("_BumpScale", 1.0f);
            paving.SetFloat("_Metallic", 1f);
            paving.SetFloat("_Smoothness", 1f);
            paving.SetFloat("_GlossMapScale", 1f);
            paving.EnableKeyword("_NORMALMAP");
            paving.EnableKeyword("_METALLICSPECGLOSSMAP");
            paving.enableInstancing = true;
            EditorUtility.SetDirty(paving);
        }
        // lane paint: worn micro normal + less plastic gloss
        foreach (string n in new[] { "MI_RoadPaintWhite", "MI_RoadPaintYellow" })
        {
            var p = Mat(Root + "/Materials/Environment/" + n + ".mat");
            if (p == null) continue;
            p.SetTexture("_BumpMap", Tex(TexDir + "/T_RoadWear_N.png"));
            p.SetFloat("_BumpScale", 0.6f);
            p.SetFloat("_Smoothness", 0.38f);
            p.SetFloat("_Metallic", 0.0f);
            p.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(p);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[V034] wear materials wired");
    }

    static void SetTiling(Material m, float t)
    {
        var v = new Vector2(t, t);
        m.SetTextureScale("_BaseMap", v);
        m.SetTextureScale("_MainTex", v);
        m.SetTextureScale("_BumpMap", v);
        m.SetTextureScale("_MetallicGlossMap", v);
    }

    // ------------------------------------------------------------------ wear decals along the boulevard, side street and gutters
    [MenuItem("ViceCity/v0.3.4/Street Wear Decals")]
    public static void Decals()
    {
        var scene = OpenScene();
        GameObject old = GameObject.Find("Street Wear (v0.3.4)");
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
        Physics.SyncTransforms();

        Material puddle = Mat(MatDir + "/Decals/V034_Decal_Puddle.mat");
        Material oil = Mat(MatDir + "/Decals/V034_Decal_Oil.mat");
        Material wallAO = Mat(MatDir + "/Decals/V034_Decal_WallAO.mat");
        Material grime = Mat(MatDir + "/Decals/V034_Decal_Grime.mat");
        Material gutter = Mat(MatDir + "/Decals/V034_Decal_Gutter.mat");
        var root = new GameObject("Street Wear (v0.3.4)").transform;
        root.SetParent(GameObject.Find("Environment").transform, false);
        var rng = new System.Random(34034);

        float GroundY(float x, float z)
        {
            if (Physics.Raycast(new Vector3(x, 4f, z), Vector3.down, out RaycastHit h, 12f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.isTrigger)
                return h.point.y;
            return float.NaN;
        }

        int puddles = 0, oils = 0, gutters = 0, walls = 0, streaks = 0;
        // ---- gutters: wet dirt strips hugging the curbs on both sides of the boulevard
        foreach (float side in new[] { -1f, 1f })
        {
            for (float z = -128f; z <= 272f; z += 6.5f)
            {
                float x = side * 9.35f - side * 0.15f;
                float y = GroundY(x, z);
                if (float.IsNaN(y)) continue;
                float len = 6.8f;
                Quad("Gutter " + side + " " + Mathf.RoundToInt(z), root, gutter, new Vector3(x, y + 0.022f, z + 1.5f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1.25f, len, 1f));
                gutters++;
            }
        }
        // ---- puddles: random glossy patches along the gutters (most near the curb, a few mid-lane)
        for (int i = 0; i < 70; i++)
        {
            float side = rng.Next(2) == 0 ? -1f : 1f;
            float z = -128f + (float)rng.NextDouble() * 400f;
            float x = side * (8.1f + (float)rng.NextDouble() * 1.7f);
            if (rng.Next(5) == 0) x = side * ((float)rng.NextDouble() * 5.5f);
            float y = GroundY(x, z);
            if (float.IsNaN(y)) continue;
            float w = 0.8f + (float)rng.NextDouble() * 1.3f;
            float l = 1.4f + (float)rng.NextDouble() * 2.6f;
            Quad("Puddle " + i, root, puddle, new Vector3(x, y + 0.026f, z), Quaternion.Euler(90f, (float)rng.NextDouble() * 360f, 0f), new Vector3(w, l, 1f));
            puddles++;
        }
        // ---- oil stains: mid-lane drips
        for (int i = 0; i < 26; i++)
        {
            float side = rng.Next(2) == 0 ? -1f : 1f;
            float z = -130f + (float)rng.NextDouble() * 405f;
            float x = side * (0.6f + (float)rng.NextDouble() * 5.5f);
            float y = GroundY(x, z);
            if (float.IsNaN(y)) continue;
            float w = 0.7f + (float)rng.NextDouble() * 1.2f;
            Quad("Oil " + i, root, oil, new Vector3(x, y + 0.024f, z), Quaternion.Euler(90f, (float)rng.NextDouble() * 360f, 0f), new Vector3(w, w * (0.9f + (float)rng.NextDouble() * 0.9f), 1f));
            oils++;
        }
        // ---- wall base grime / AO strips: raycast from the sidewalk toward the buildings
        void WallStrip(Vector3 from, Vector3 dir, float maxDist, string tag)
        {
            if (!Physics.Raycast(from, dir, out RaycastHit h, maxDist, ~0, QueryTriggerInteraction.Ignore) || h.collider.isTrigger) return;
            if (h.normal.y > 0.6f || h.normal.y < -0.6f) { return; }
            Vector3 n = h.normal; n.y = 0f; if (n.sqrMagnitude < 0.01f) return; n.Normalize();
            Vector3 pos = h.point - n * 0.035f;
            // strip stands on the ground: find ground under the wall point
            float gy = GroundY(pos.x + n.x * 0.4f, pos.z + n.z * 0.4f);
            if (float.IsNaN(gy)) gy = 0.2f;
            Quaternion rot = Quaternion.LookRotation(n, Vector3.up); // quad faces -Z = toward the street
            Quad(tag, root, wallAO, new Vector3(pos.x, gy + 0.85f, pos.z), rot, new Vector3(3.6f, 2.3f, 1f));
            walls++;
            // grime streak under the first-floor ledge one storey higher on the same wall
            if (h.point.y > 1.0f)
            {
                Vector3 up = pos + Vector3.up * 0f;
                float top = h.point.y + 1.9f;
                Quad("Grime " + tag, root, grime, new Vector3(up.x, gy + 5.2f, up.z), rot, new Vector3(1.6f, 3.4f, 1f));
                streaks++;
            }
        }
        // west hotel row (Ocean Drive front): walk along z and cast west from the sidewalk
        for (float z = -132f; z <= 274f; z += 3.8f)
            WallStrip(new Vector3(-9.8f, 1.3f, z), Vector3.left, 16f, "HotelRow " + Mathf.RoundToInt(z));
        // side street: cast north and south from the middle of the side street
        for (float x = -18f; x >= -86f; x -= 3.8f)
        {
            WallStrip(new Vector3(x, 1.3f, 32.5f), Vector3.forward, 12f, "SideN " + Mathf.RoundToInt(x));
            WallStrip(new Vector3(x, 1.3f, 32.5f), Vector3.back, 12f, "SideS " + Mathf.RoundToInt(x));
        }
        SaveScene(scene);
        Debug.Log("[V034] decals: gutters=" + gutters + " puddles=" + puddles + " oil=" + oils + " wallAO=" + walls + " streaks=" + streaks);
    }

    // ------------------------------------------------------------------ street clutter with GPU instancing
    static Material EnsureInstancedMaterial(Material src, string dir)
    {
        if (src == null) return null;
        string name = "V034_P_" + src.name.Replace(" ", "_").Replace(".", "_");
        string path = dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            string[] texProps = src.HasProperty("_BaseMap") ? new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap" } : new[] { "_MainTex", "_BumpMap" };
            if (src.shader != null && src.shader.name.StartsWith("Universal Render Pipeline"))
            {
                m = new Material(src); m.name = name;
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                // built-in Standard -> URP Lit, carry the textures over
                var lit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                lit.name = name;
                var so = new SerializedObject(src);
                Texture baseT = null, bumpT = null, maskT = null; Color c = Color.white; float met = 0f, gloss = 0.4f;
                if (src.HasProperty("_MainTex")) baseT = src.GetTexture("_MainTex");
                if (src.HasProperty("_BumpMap")) bumpT = src.GetTexture("_BumpMap");
                if (src.HasProperty("_Color")) c = src.GetColor("_Color");
                if (src.HasProperty("_Metallic")) met = src.GetFloat("_Metallic");
                if (src.HasProperty("_Glossiness")) gloss = src.GetFloat("_Glossiness");
                if (baseT != null) lit.SetTexture("_BaseMap", baseT);
                lit.SetColor("_BaseColor", c);
                if (maskT != null) { lit.SetTexture("_MetallicGlossMap", maskT); lit.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                lit.SetFloat("_Metallic", met);
                lit.SetFloat("_Smoothness", gloss);
                if (bumpT != null) { lit.SetTexture("_BumpMap", bumpT); lit.EnableKeyword("_NORMALMAP"); }
                m = lit;
                AssetDatabase.CreateAsset(m, path);
            }
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject BuildPropPrefab(string name, string sourcePath, float targetHeight, bool addLod)
    {
        EnsureFolder(PrefabDir); EnsureFolder(MatDir + "/Props");
        string outPath = PrefabDir + "/" + name + ".prefab";
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (src == null) { Debug.LogWarning("[V034] prop source missing: " + sourcePath); return null; }
        var root = new GameObject(name);
        var model = UnityEngine.Object.Instantiate(src);
        model.name = "Model";
        model.transform.SetParent(root.transform, false);
        // materials -> instanced URP Lit copies
        var cache = new Dictionary<Material, Material>();
        foreach (var r in model.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                if (!cache.TryGetValue(mats[i], out Material m)) { m = EnsureInstancedMaterial(mats[i], MatDir + "/Props"); cache[mats[i]] = m; }
                mats[i] = m;
            }
            r.sharedMaterials = mats;
            r.gameObject.layer = 0;
        }
        // strip colliders / cameras / lights that came with the prefab
        foreach (var c in model.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
        foreach (var l in model.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l);
        // normalise scale to the target height and put the base on y = 0
        Bounds b = new Bounds();
        bool has = false;
        foreach (var r in model.GetComponentsInChildren<Renderer>(true)) { if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds); }
        if (has && b.size.y > 0.0001f)
        {
            float k = targetHeight / b.size.y;
            model.transform.localScale = Vector3.one * k;
            Vector3 c = b.center;
            model.transform.position = new Vector3(-c.x * k, -b.min.y * k, -c.z * k);
        }
        if (addLod && has)
        {
            // GPU instancing keeps draw calls low, but a single 1-2k mesh per prop is fine; LODGroup only when > 1.5k tris
            int tris = 0;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
            if (tris > 2500)
            {
                var acc = new MeshAcc();
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    acc.Add(mf.sharedMesh, root.transform.worldToLocalMatrix * r.transform.localToWorldMatrix, r.sharedMaterials);
                }
                Material[] mats = acc.mats.ToArray();
                Mesh full = acc.ToMesh(name + "_full");
                Mesh m1 = Simplify(full, 0.45f, name + "_LOD1");
                UnityEngine.Object.DestroyImmediate(full);
                var l1 = new GameObject("LOD1");
                l1.transform.SetParent(root.transform, false);
                l1.AddComponent<MeshFilter>().sharedMesh = m1;
                l1.AddComponent<MeshRenderer>().sharedMaterials = mats;
                var rends = model.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rends) { var mf = r.GetComponent<MeshFilter>(); }
                var g = root.AddComponent<LODGroup>();
                g.SetLODs(new[] { new LOD(0.08f, rends), new LOD(0.025f, new[] { l1.GetComponent<Renderer>() }) });
                g.fadeMode = LODFadeMode.None;
                g.RecalculateBounds();
            }
        }
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        UnityEngine.Object.DestroyImmediate(model);
        return prefab;
    }

    [MenuItem("ViceCity/v0.3.4/Build Street Clutter")]
    public static void Clutter()
    {
        var scene = OpenScene();
        Physics.SyncTransforms();
        var defs = new (string name, string src, float height, bool lod)[]
        {
            ("V034_Bench", "Assets/Assets/Village_Props_Pack/Models/BENCH.fbx", 0.86f, false),
            ("V034_TrashBin", "Assets/Hash Game studios/Trash Bag & Trash Box/Meshes/Trash bin 1/Trash bin 1.fbx", 1.02f, false),
            ("V034_NewsBox", "Assets/vrbn_studios/2023_A/USA/assets/newsPaperBox_002/Meshes/newsPaperBox_002_default_setNone_LOD_0_noMetadata.fbx", 1.15f, false),
            ("V034_ParkingMachine", "Assets/Parking details/prefabs/parking_machine_prefab.prefab", 1.5f, false),
            ("V034_Hydrant", "Assets/Prefabs/RoadProps/FireHydrant.prefab", 0.78f, false),
            ("V034_Lifeguard", "Assets/Beach - resort/Models/Prefabs/Lifeguard.prefab", 3.6f, true),
            ("V034_StreetLamp", "Assets/Urban_Props_Pack_Rozity/Prefabs/URP/SM_StreetLight_Modern_01.prefab", 3.6f, false)
        };
        var prefabs = new Dictionary<string, GameObject>();
        foreach (var d in defs)
        {
            var p = BuildPropPrefab(d.name, d.src, d.height, d.lod);
            if (p != null) prefabs[d.name] = p;
            Debug.Log("[V034] prop prefab " + d.name + " built=" + (p != null));
        }
        // make the lamp glass glow at dusk/night
        var lamp = prefabs.ContainsKey("V034_StreetLamp") ? prefabs["V034_StreetLamp"] : null;
        if (lamp != null)
        {
            foreach (var r in lamp.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].name.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        mats[i].SetColor("_EmissionColor", new Color(1.7f, 1.45f, 1.05f) * 2.0f);
                        mats[i].EnableKeyword("_EMISSION");
                        mats[i].SetColor("_BaseColor", new Color(1f, 0.94f, 0.82f, 1f));
                        EditorUtility.SetDirty(mats[i]);
                    }
                }
            }
        }

        GameObject old = GameObject.Find("Street Clutter (v0.3.4)");
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
        var root = new GameObject("Street Clutter (v0.3.4)").transform;
        root.SetParent(GameObject.Find("Environment").transform, false);
        var rng = new System.Random(34040);
        var placed = new List<Vector3>();

        bool Free(Vector3 p, float r)
        {
            for (int i = 0; i < placed.Count; i++) if ((placed[i] - p).sqrMagnitude < r * r) return false;
            // keep clear of scene colliders (palms, signs, walls, traffic lights) and the player / car spawn
            if (Physics.CheckSphere(p + Vector3.up * 0.7f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) return false;
            return true;
        }
        float GroundY(float x, float z, float fallback)
        {
            if (Physics.Raycast(new Vector3(x, 4f, z), Vector3.down, out RaycastHit h, 12f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.isTrigger)
                return h.point.y;
            return fallback;
        }
        GameObject Spawn(string key, Vector3 pos, float yaw, float scale)
        {
            if (!prefabs.TryGetValue(key, out GameObject prefab) || prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            go.isStatic = true;
            placed.Add(pos);
            return go;
        }

        // ---- boulevard sidewalks: bins, benches, parking meters, news boxes, hydrants, lamp posts
        string[] cycle = { "V034_TrashBin", "V034_Bench", "V034_ParkingMachine", "V034_NewsBox", "V034_TrashBin", "V034_ParkingMachine", "V034_Bench", "V034_StreetLamp", "V034_TrashBin", "V034_Hydrant", "V034_ParkingMachine", "V034_NewsBox" };
        int ci = 0, placedCount = 0;
        for (float z = -132f; z <= 276f; z += 8.5f)
        {
            foreach (float side in new[] { 1f, -1f })
            {
                if (ci % 2 == 1 && side < 0f) { }
                string key = cycle[ci % cycle.Length];
                ci++;
                // inner sidewalk strip, clear of the palm line at +-11.75; alternate near the curb and near the walls
                float x = side * (10.95f + (float)rng.NextDouble() * 0.35f);
                if (key == "V034_Bench" || key == "V034_NewsBox" || key == "V034_StreetLamp") x = side * (13.1f + (float)rng.NextDouble() * 0.4f);
                float zz = z + (float)(rng.NextDouble() * 3.0 - 1.5) + (side > 0 ? 4.0f : 0f);
                float y = GroundY(x, zz, 0.2f);
                // aerial: only 55 % of the candidates get a prop so the street is dressed, not crowded
                if (rng.Next(100) > 62) continue;
                Vector3 pos = new Vector3(x, y, zz);
                if (!Free(pos, 2.2f)) continue;
                // face the road
                float yaw = side > 0 ? 270f : 90f;
                if (key == "V034_ParkingMachine" || key == "V034_TrashBin") yaw += (float)(rng.NextDouble() * 30 - 15);
                float scale = 0.92f + (float)rng.NextDouble() * 0.16f;
                if (Spawn(key, pos, yaw, scale) != null) placedCount++;
            }
        }
        // ---- beach: lifeguard towers along the sand strip (real imported lifeguard hut)
        foreach (float z in new[] { -150f, -45f, 75f, 195f })
        {
            float x = 30.5f;
            float y = GroundY(x, z, 0.05f);
            if (Physics.Raycast(new Vector3(x, 4f, z), Vector3.down, out RaycastHit h, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.name.IndexOf("Ocean", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            }
            if (Spawn("V034_Lifeguard", new Vector3(x, y, z), 270f, 1f) != null) placedCount++;
        }
        // ---- a few bins / benches at the beach promenade edge and the side street
        foreach (float z in new[] { -110f, -30f, 40f, 120f, 210f })
        {
            float x = 20.6f;
            float y = GroundY(x, z, 0.1f);
            Vector3 pos = new Vector3(x, y, z);
            if (Free(pos, 1.5f) && Spawn("V034_Bench", pos, 270f, 1f) != null) placedCount++;
            Vector3 pos2 = new Vector3(x, y, z + 9f);
            float y2 = GroundY(x, z + 9f, 0.1f); pos2.y = y2;
            if (Free(pos2, 1.5f) && Spawn("V034_TrashBin", pos2, 0f, 1f) != null) placedCount++;
        }
        for (float x = -20f; x >= -80f; x -= 11f)
        {
            float y = GroundY(x, 24.7f, 0.2f);
            Vector3 pos = new Vector3(x, y, 24.7f);
            if (Free(pos, 2f) && Spawn("V034_ParkingMachine", pos, 0f, 1f) != null) placedCount++;
            float y2 = GroundY(x - 5f, 40.4f, 0.2f);
            Vector3 pos2 = new Vector3(x - 5f, y2, 40.4f);
            if (Free(pos2, 2f) && Spawn("V034_Hydrant", pos2, 0f, 1f) != null) placedCount++;
        }
        SaveScene(scene);
        Debug.Log("[V034] clutter placed=" + placedCount);
    }

    // ------------------------------------------------------------------ static flags, light probes, baked reflection probes, bake
    public static void Lighting()
    {
        var scene = OpenScene();
        // ---- static flags on the environment (batching + occlusion; no lightmap static so UV2 is not needed)
        var env = GameObject.Find("Environment");
        int flagged = 0;
        if (env != null)
        {
            foreach (var r in env.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Parked Cars (v0.3.4)")) continue;
                Transform t = r.transform;
                bool skip = false;
                for (Transform p = t; p != null && p != env.transform; p = p.parent)
                    if (p.name == "Parked Cars (v0.3.4)") { skip = true; break; }
                if (skip) continue;
                if (GameObjectUtility.GetStaticEditorFlags(t.gameObject) != 0) { flagged++; continue; }
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                flagged++;
            }
        }
        // ---- light probe grid along the boulevard, sidewalks, storefronts and beach edge
        GameObject oldLp = GameObject.Find("Light Probes (v0.3.4)");
        if (oldLp != null) UnityEngine.Object.DestroyImmediate(oldLp);
        var lpRoot = new GameObject("Light Probes (v0.3.4)");
        var group = lpRoot.AddComponent<LightProbeGroup>();
        var pts = new List<Vector3>();
        float[] xs = { -13f, -9.5f, -5f, 0f, 5f, 9.5f, 13f, 18f, 24f };
        float[] ys = { 0.6f, 2.6f, 5.5f };
        for (float z = -132f; z <= 276f; z += 12f)
            foreach (float x in xs)
                foreach (float y in ys)
                {
                    float gy = 0f;
                    if (Physics.Raycast(new Vector3(x, 4f, z), Vector3.down, out RaycastHit h, 10f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.isTrigger) gy = h.point.y;
                    pts.Add(new Vector3(x, gy + y, z));
                }
        for (float x = -18f; x >= -84f; x -= 12f)
            foreach (float z in new[] { 27.5f, 32.5f, 38.5f })
                foreach (float y in ys)
                    pts.Add(new Vector3(x, 0.2f + y, z));
        group.probePositions = pts.ToArray();
        lpRoot.transform.position = Vector3.zero;

        // ---- baked reflection probes along the beach strip and the side street (zero runtime cost)
        GameObject oldRp = GameObject.Find("Reflection Probes Beach (v0.3.4)");
        if (oldRp != null) UnityEngine.Object.DestroyImmediate(oldRp);
        var rpRoot = new GameObject("Reflection Probes Beach (v0.3.4)");
        var rps = new (Vector3 pos, Vector3 size)[]
        {
            (new Vector3(31f, 3.5f, -110f), new Vector3(44f, 24f, 70f)),
            (new Vector3(31f, 3.5f, -10f), new Vector3(44f, 24f, 70f)),
            (new Vector3(31f, 3.5f, 90f), new Vector3(44f, 24f, 70f)),
            (new Vector3(31f, 3.5f, 190f), new Vector3(44f, 24f, 70f)),
            (new Vector3(-48f, 3.5f, 32.5f), new Vector3(80f, 24f, 26f))
        };
        int rpi = 0;
        foreach (var d in rps)
        {
            var go = new GameObject("RP_Beach_" + rpi++);
            go.transform.SetParent(rpRoot.transform, false);
            go.transform.position = d.pos;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Baked;
            p.resolution = 128;
            p.hdr = true;
            p.boxProjection = true;
            p.size = d.size;
            p.intensity = 1f;
            p.blendDistance = 8f;
            p.importance = 1;
            p.nearClipPlane = 0.3f;
            p.farClipPlane = 400f;
            p.clearFlags = ReflectionProbeClearFlags.Skybox;
            p.cullingMask = ~0;
            p.shadowDistance = 60f;
        }
        SaveScene(scene);
        Debug.Log("[V034] lighting setup: staticRenderers=" + flagged + " lightProbes=" + pts.Count + " bakedReflectionProbes=" + rps.Length);
    }

    /// <summary>Bakes light probes + baked reflection probes (no lightmaps: no ContributeGI geometry).</summary>
    [MenuItem("ViceCity/v0.3.4/Bake Probes")]
    public static void Bake()
    {
        var scene = OpenScene();
        LightingSettings ls = Lightmapping.GetLightingSettingsForScene(scene);
        if (ls == null)
        {
            string lsp = V034 + "/V034LightingSettings.lightingSettings";
            ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsp);
            if (ls == null) { ls = new LightingSettings(); AssetDatabase.CreateAsset(ls, lsp); }
            Lightmapping.SetLightingSettingsForScene(scene, ls);
        }
        ls.bakedGI = true;

        ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
        ls.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
        ls.directSampleCount = 8; ls.indirectSampleCount = 16; ls.environmentSampleCount = 16;
        ls.lightProbeSampleCountMultiplier = 1f;
        EditorUtility.SetDirty(ls);
        double t0 = EditorApplication.timeSinceStartup;
        bool ok = Lightmapping.Bake();
        double dt = EditorApplication.timeSinceStartup - t0;
        var probes = UnityEngine.Object.FindAnyObjectByType<LightProbeGroup>();
        bool hasData = Lightmapping.lightingDataAsset != null;
        int probeCount = probes != null ? probes.probePositions.Length : 0;
        int bakedCount = 0;
        try
        {
            var lp = LightmapSettings.lightProbes;
            if (lp != null) bakedCount = lp.count;
        }
        catch (Exception) { }
        SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[V034] Bake ok=" + ok + " seconds=" + dt.ToString("0.0") + " probeGroupPositions=" + probeCount + " lightmapDataAsset=" + hasData + " bakedLightProbes=" + bakedCount);
    }

    public static void WorldAll()
    {
        Wear();
        Decals();
        Clutter();
        Lighting();
        AssetDatabase.SaveAssets();
        Debug.Log("[V034] WorldAll done");
    }

}
