using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// v0.4.1 world pass:
//  - Coastal Ridge: replaces the flat teal pyramid "Hills and Islands (map edge)" chunk with a shaped,
//    smooth-shaded coastal range (rock / scrub / sand vertex blends + distance haze shader VCRidge.shader).
//  - Docks Quay Detail: populates the empty foreground of the docks quay (gantry, containers, crates,
//    pallets, drums, forklift, flatbed truck, cones, floodlight tower, bollards, ropes, oil/rust stains).
public static partial class ViceCityBuilder
{
    // ================================================================ shared helpers
    static float V041Sm(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    static float V041Noise(float x, float z, int seed)
    {
        int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
        float fx = x - xi, fz = z - zi;
        fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
        float a = Hash(xi, zi, seed), b = Hash(xi + 1, zi, seed), c = Hash(xi, zi + 1, seed), d = Hash(xi + 1, zi + 1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
    }

    static float V041Fbm(float x, float z, int seed, int oct)
    {
        float sum = 0f, amp = 1f, tot = 0f;
        for (int i = 0; i < oct; i++)
        {
            sum += amp * V041Noise(x, z, seed + i * 31);
            tot += amp; amp *= 0.5f; x *= 2.03f; z *= 2.03f;
        }
        return sum / tot;
    }

    static float V041Peak(float x, float z, float cx, float cz, float h, float sx, float sz)
    {
        float dx = (x - cx) / sx, dz = (z - cz) / sz;
        return h * Mathf.Exp(-0.5f * (dx * dx + dz * dz));
    }

    // Loads every material asset under Assets/ViceCity/Materials into the Mats table (so chunks saved from a
    // script-eval session, where BuildMaterials has not run, still resolve their material names).
    static void V041RegisterExistingMats()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { MatRoot }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m != null) Mats[m.name] = m;
        }
    }

    // Rebuilds a material in place when the asset already exists, so saved chunk meshes that point at it
    // keep a valid reference (MakeLit deletes and recreates the asset, which changes its GUID).
    static void V041Lit(string name, string folder, Color baseCol, float metallic, float smoothness,
        string baseTex = null, string normalTex = null, float bumpScale = 1f,
        string emissionTex = null, Color? emissionColor = null, bool twoSided = false)
    {
        string path = MatRoot + "/" + folder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing == null)
        {
            MakeLit(name, folder, baseCol, metallic, smoothness, baseTex, normalTex, bumpScale, emissionTex, emissionColor, twoSided);
            return;
        }
        string tmpName = "__v041_tmp_" + name;
        Material built = MakeLit(tmpName, folder, baseCol, metallic, smoothness, baseTex, normalTex, bumpScale, emissionTex, emissionColor, twoSided);
        EditorUtility.CopySerialized(built, existing);
        existing.name = name;
        EditorUtility.SetDirty(existing);
        Mats.Remove(tmpName);
        Mats[name] = existing;
        AssetDatabase.DeleteAsset(MatRoot + "/" + folder + "/" + tmpName + ".mat");
    }

    // ================================================================ materials
    public static void V041Materials()
    {
        EnsureFolder(MatRoot + "/V041");
        V041RegisterExistingMats();
        AssetDatabase.ImportAsset("Assets/ViceCity/Shaders/VCRidge.shader");
        Shader ridgeShader = Shader.Find("ViceCity/RidgeHaze");
        if (ridgeShader == null)
        {
            // The shader was just imported in this call: force a refresh and try again.
            AssetDatabase.Refresh();
            ridgeShader = Shader.Find("ViceCity/RidgeHaze");
        }
        if (ridgeShader == null) Debug.LogError("[V041] VCRidge.shader not found");
        else
        {
            var m = new Material(ridgeShader);
            m.name = "MI_V041_Ridge";
            Texture2D rock = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/V041/T_RidgeRock.png");
            Texture2D scrub = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/V041/T_RidgeScrub.png");
            Texture2D sand = AssetDatabase.LoadAssetAtPath<Texture2D>(TexRoot + "/V041/T_RidgeSand.png");
            if (rock != null) m.SetTexture("_TexRock", rock);
            if (scrub != null) m.SetTexture("_TexScrub", scrub);
            if (sand != null) m.SetTexture("_TexSand", sand);
            m.SetColor("_HazeColor", new Color(0.70f, 0.79f, 0.90f, 1f));
            m.SetFloat("_HazeStart", 120f);
            m.SetFloat("_HazeEnd", 760f);
            m.SetFloat("_HazeMax", 0.60f);
            m.SetColor("_Ambient", new Color(0.52f, 0.60f, 0.72f, 1f));
            m.SetFloat("_AmbientStrength", 0.95f);
            m.SetFloat("_SunStrength", 1.0f);
            m.SetColor("_RockTint", new Color(0.92f, 0.88f, 0.84f, 1f));
            m.SetColor("_ScrubTint", new Color(0.96f, 1.0f, 0.88f, 1f));
            m.SetColor("_SandTint", new Color(0.96f, 0.92f, 0.84f, 1f));
            string ridgePath = MatRoot + "/V041/MI_V041_Ridge.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(ridgePath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(m, existing);
                existing.name = "MI_V041_Ridge";
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(m);
                Mats["MI_V041_Ridge"] = existing;
            }
            else SaveMat(m, "V041", "MI_V041_Ridge");
        }

        // docks clutter materials (in place: the docks chunk mesh references these assets)
        V041Lit("MI_V041_CrateWood", "V041", Lin(176, 132, 82), 0f, 0.20f, baseTex: "Procedural/P_DeckWood");
        V041Lit("MI_V041_Pallet", "V041", Lin(132, 98, 60), 0f, 0.16f, baseTex: "Procedural/P_DeckWood");
        V041Lit("MI_V041_CrateBlue", "V041", Lin(44, 96, 152), 0f, 0.30f);
        V041Lit("MI_V041_CrateRed", "V041", Lin(158, 50, 40), 0f, 0.30f);
        V041Lit("MI_V041_DrumBlue", "V041", Lin(30, 86, 148), 0.45f, 0.55f);
        V041Lit("MI_V041_DrumRed", "V041", Lin(168, 46, 34), 0.40f, 0.55f);
        V041Lit("MI_V041_DrumAmber", "V041", Lin(208, 152, 36), 0.35f, 0.5f);
        V041Lit("MI_V041_StainOil", "V041", new Color(0.055f, 0.052f, 0.050f, 1f), 0f, 0.80f);
        V041Lit("MI_V041_StainRust", "V041", new Color(0.36f, 0.20f, 0.11f, 1f), 0f, 0.10f);
        V041Lit("MI_V041_StainWet", "V041", new Color(0.12f, 0.12f, 0.125f, 1f), 0f, 0.88f);
        V041Lit("MI_V041_Rope", "V041", Lin(182, 160, 116), 0f, 0.06f);
        V041Lit("MI_V041_Cone", "V041", Lin(240, 98, 34), 0f, 0.35f);
        V041Lit("MI_V041_FloodLamp", "V041", new Color(1f, 0.95f, 0.84f, 1f), 0f, 0.6f, emissionColor: new Color(2.4f, 2.2f, 1.8f, 1f));
        V041Lit("MI_V041_TarpBlue", "V041", Lin(36, 78, 132), 0f, 0.25f, baseTex: "Procedural/P_Yard");
        V041Lit("MI_V041_Forklift", "V041", Lin(220, 150, 30), 0.25f, 0.45f);
        V041Lit("MI_V041_TruckCab", "V041", Lin(214, 210, 198), 0.20f, 0.5f);
        AssetDatabase.SaveAssets();
        Debug.Log("[V041] map materials ready");
    }

    // ================================================================ coastal ridge
    static float V041MainRange(float x, float z)
    {
        float h = 0f;
        h += V041Peak(x, z, -500f, 905f, 64f, 130f, 112f);
        h += V041Peak(x, z, -372f, 928f, 104f, 96f, 104f);
        h += V041Peak(x, z, -244f, 908f, 132f, 104f, 98f);
        h += V041Peak(x, z, -112f, 936f, 108f, 92f, 104f);
        h += V041Peak(x, z, 12f, 916f, 84f, 82f, 96f);
        h += V041Peak(x, z, 92f, 902f, 54f, 56f, 82f);
        h += V041Peak(x, z, 150f, 888f, 26f, 42f, 62f);
        float env = Mathf.Clamp01(h / 55f);
        float ridged = 1f - Mathf.Abs(2f * V041Fbm(x * 0.011f, z * 0.011f, 501, 4) - 1f);
        h += (ridged - 0.46f) * 34f * env;
        h += (V041Fbm(x * 0.034f, z * 0.034f, 502, 3) - 0.5f) * 12f * Mathf.Clamp01(h / 40f);
        float front = V041Sm(798f, 842f, z);
        float east = 1f - V041Sm(172f, 212f, x);
        float west = V041Sm(-660f, -580f, x);
        h = Mathf.Max(h, 0f) * front * east * west;
        return h <= 0.02f ? -0.25f : h;
    }

    static float V041BackRange(float x, float z)
    {
        float h = 0f;
        h += V041Peak(x, z, -640f, 1085f, 108f, 140f, 120f);
        h += V041Peak(x, z, -455f, 1110f, 150f, 128f, 122f);
        h += V041Peak(x, z, -268f, 1088f, 176f, 118f, 112f);
        h += V041Peak(x, z, -84f, 1112f, 158f, 122f, 114f);
        h += V041Peak(x, z, 108f, 1086f, 130f, 120f, 122f);
        h += V041Peak(x, z, 268f, 1068f, 88f, 96f, 112f);
        float env = Mathf.Clamp01(h / 70f);
        float ridged = 1f - Mathf.Abs(2f * V041Fbm(x * 0.009f, z * 0.009f, 511, 4) - 1f);
        h += (ridged - 0.45f) * 44f * env;
        h += (V041Fbm(x * 0.028f, z * 0.028f, 512, 3) - 0.5f) * 16f * Mathf.Clamp01(h / 50f);
        float front = V041Sm(996f, 1042f, z);
        float east = 1f - V041Sm(320f, 372f, x);
        float west = V041Sm(-800f, -730f, x);
        h = Mathf.Max(h, 0f) * front * east * west;
        return h <= 0.02f ? -0.25f : h;
    }

    static float V041Island(float x, float z, float cx, float cz, float rx, float rz, float peak, int seed)
    {
        float dx = (x - cx) / rx, dz = (z - cz) / rz;
        float r = Mathf.Sqrt(dx * dx + dz * dz);
        if (r >= 1f) return -0.25f;
        float dome = Mathf.Pow(1f - r * r, 1.25f);
        float n = 0.72f + 0.56f * V041Fbm(x * 0.016f, z * 0.016f, seed, 4);
        float ridge = 1f - Mathf.Abs(2f * V041Fbm(x * 0.012f + 3f, z * 0.012f, seed + 7, 3) - 1f);
        return Mathf.Max(0f, peak * dome * n + peak * 0.22f * ridge * dome) - 0.25f;
    }

    static void AddRidgeGrid(List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<int> tris,
        float x0, float x1, float z0, float z1, int nx, int nz, System.Func<float, float, float> hf, int colorSeed)
    {
        int baseIdx = verts.Count;
        var grid = new float[nx + 1, nz + 1];
        for (int i = 0; i <= nx; i++)
        {
            float x = Mathf.Lerp(x0, x1, i / (float)nx);
            for (int j = 0; j <= nz; j++)
            {
                float z = Mathf.Lerp(z0, z1, j / (float)nz);
                grid[i, j] = hf(x, z);
            }
        }
        for (int i = 0; i <= nx; i++)
        {
            float x = Mathf.Lerp(x0, x1, i / (float)nx);
            for (int j = 0; j <= nz; j++)
            {
                float z = Mathf.Lerp(z0, z1, j / (float)nz);
                float h = grid[i, j];
                int im = Mathf.Max(i - 1, 0), ip = Mathf.Min(i + 1, nx), jm = Mathf.Max(j - 1, 0), jp = Mathf.Min(j + 1, nz);
                float dx = Mathf.Max(x1 - x0, 1f) / nx, dz = Mathf.Max(z1 - z0, 1f) / nz;
                float ddx = (grid[ip, j] - grid[im, j]) / (dx * Mathf.Max(ip - im, 1));
                float ddz = (grid[i, jp] - grid[i, jm]) / (dz * Mathf.Max(jp - jm, 1));
                Vector3 n = new Vector3(-ddx, 1f, -ddz).normalized;
                verts.Add(new Vector3(x, h, z));
                norms.Add(n);

                // material blend weights: rock on steep / high ground, scrub on gentle slopes, sand at the waterline
                // v0.4.1: scrub (chaparral) is the default cover; rock shows on steep faces, ridges and high summits;
                // sand only at the waterline. Noise breaks the faces into natural patches.
                float slope = 1f - n.y;
                float nz1 = V041Fbm(x * 0.045f, z * 0.045f, colorSeed, 3) - 0.5f;
                float nz2 = V041Fbm(x * 0.012f, z * 0.012f, colorSeed + 13, 3) - 0.5f;
                float rock = V041Sm(0.36f, 0.68f, slope) + nz1 * 0.45f + V041Sm(74f, 150f, h) * (0.50f + nz2 * 0.8f) + Mathf.Clamp01(nz2 * 1.2f) * 0.25f;
                rock = Mathf.Clamp01(rock);
                float sand = (1f - V041Sm(1.2f, 5.5f, h + nz2 * 3f)) * (0.62f + 0.45f * V041Fbm(x * 0.06f, z * 0.06f, colorSeed + 29, 2));
                sand = Mathf.Clamp01(sand);
                float scrub = Mathf.Clamp01(1f - rock - sand);
                cols.Add(new Color(rock, scrub, sand, 1f));
            }
        }
        int row = nz + 1;
        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                int a = baseIdx + i * row + j, b = baseIdx + (i + 1) * row + j, cIdx = baseIdx + (i + 1) * row + j + 1, d = baseIdx + i * row + j + 1;
                tris.Add(a); tris.Add(d); tris.Add(cIdx);
                tris.Add(a); tris.Add(cIdx); tris.Add(b);
            }
        }
    }

    public static void V041Hills()
    {
        var mapRoot = GameObject.Find("Map v003 (Bigger City)");
        if (mapRoot == null) { Debug.LogError("[V041] map root 'Map v003 (Bigger City)' not found"); return; }
        GameObject old = GameObject.Find("Hills and Islands (map edge)");
        if (old != null) Object.DestroyImmediate(old);
        old = GameObject.Find("Coastal Ridge (v0.4.1)");
        if (old != null) Object.DestroyImmediate(old);

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var cols = new List<Color>();
        var tris = new List<int>();
        AddRidgeGrid(verts, norms, cols, tris, -660f, 220f, 796f, 1120f, 150, 30, V041MainRange, 601);
        AddRidgeGrid(verts, norms, cols, tris, -800f, 372f, 996f, 1300f, 100, 20, V041BackRange, 617);
        AddRidgeGrid(verts, norms, cols, tris, -830f, -550f, 0f, 225f, 30, 24, (x, z) => V041Island(x, z, -690f, 112f, 128f, 108f, 44f, 631), 641);
        AddRidgeGrid(verts, norms, cols, tris, -860f, -590f, 265f, 505f, 30, 26, (x, z) => V041Island(x, z, -725f, 386f, 122f, 112f, 60f, 647), 653);
        AddRidgeGrid(verts, norms, cols, tris, -450f, -260f, -810f, -620f, 22, 22, (x, z) => V041Island(x, z, -356f, -716f, 82f, 86f, 26f, 661), 673);

        var mesh = new Mesh();
        mesh.name = "CoastalRidgeV041";
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetColors(cols);
        mesh.SetUVs(0, new List<Vector2>(new Vector2[verts.Count]));
        mesh.SetTriangles(tris, 0, true);
        mesh.RecalculateBounds();
        EnsureFolder(MapMeshRoot);
        string path = MapMeshRoot + "/CoastalRidgeV041.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        Material ridgeMat = null;
        Mats.TryGetValue("MI_V041_Ridge", out ridgeMat);
        if (ridgeMat == null) ridgeMat = AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/V041/MI_V041_Ridge.mat");
        if (ridgeMat == null) Debug.LogError("[V041] MI_V041_Ridge missing; run V041Materials first");

        var go = new GameObject("Coastal Ridge (v0.4.1)");
        go.transform.SetParent(mapRoot.transform, false);
        go.transform.localPosition = Vector3.zero;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        if (ridgeMat != null) mr.sharedMaterial = ridgeMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[V041] coastal ridge built: verts=" + verts.Count + " tris=" + (tris.Count / 3) + " mat=" + (ridgeMat != null ? ridgeMat.name : "null"));
    }

    // ================================================================ docks quay foreground detail
    static void V041Crate(Chunk c, float cx, float cz, float size, float yaw, float yBase, string mat = "MI_V041_CrateWood")
    {
        Box(c, mat, cx, yBase + size * 0.5f, cz, size, size, size, 1.4f, 1.4f, yaw, null, 63);
        // slat trim: thin darker band around the middle of the crate
        Box(c, "MI_V041_Pallet", cx, yBase + size * 0.5f, cz, size + 0.04f, size * 0.12f, size + 0.04f, 2f, 2f, yaw, null, 63);
    }

    static void V041PalletStack(Chunk c, float cx, float cz, float yaw, int count, float yBase)
    {
        for (int i = 0; i < count; i++)
            Box(c, "MI_V041_Pallet", cx, yBase + 0.075f + i * 0.155f, cz, 1.25f, 0.14f, 1.05f, 1.4f, 1.4f, yaw, null, 63);
    }

    static void V041Drum(Chunk c, string mat, float cx, float cz, float yBase, bool tipped = false)
    {
        if (!tipped)
        {
            Cyl(c, mat, cx, cz, yBase, yBase + 0.9f, 0.29f, 0.29f, 12, 2f, 2f);
            Cyl(c, "MI_MetalDark", cx, cz, yBase + 0.88f, yBase + 0.93f, 0.30f, 0.30f, 12, 1f, 1f, false);
            Cyl(c, "MI_MetalDark", cx, cz, yBase + 0.42f, yBase + 0.47f, 0.305f, 0.305f, 12, 1f, 1f, false);
        }
        else
        {
            Box(c, mat, cx, yBase + 0.28f, cz, 0.92f, 0.56f, 0.56f, 2f, 2f, 14f, null, 63);
        }
    }

    static void V041Cone(Chunk c, float cx, float cz, float yBase, bool tipped = false)
    {
        if (!tipped)
        {
            Box(c, "MI_V041_Cone", cx, yBase + 0.025f, cz, 0.38f, 0.05f, 0.38f, 1f, 1f, 0f, null, 63);
            Cyl(c, "MI_V041_Cone", cx, cz, yBase + 0.05f, yBase + 0.36f, 0.15f, 0.06f, 8, 1f, 1f, false);
            Cyl(c, "MI_WhitePaint", cx, cz, yBase + 0.22f, yBase + 0.30f, 0.115f, 0.095f, 8, 1f, 1f, false);
        }
        else
        {
            Box(c, "MI_V041_Cone", cx, yBase + 0.08f, cz, 0.5f, 0.16f, 0.3f, 1f, 1f, 25f, null, 63);
        }
    }

    static void V041Stain(Chunk c, string mat, float x0, float x1, float z0, float z1, float y)
    {
        TopQuad(c, mat, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), 6f, 6f);
    }

    public static void V041Docks()
    {
        V041RegisterExistingMats();
        var mapRoot = GameObject.Find("Map v003 (Bigger City)");
        if (mapRoot == null) { Debug.LogError("[V041] map root 'Map v003 (Bigger City)' not found"); return; }
        GameObject old = GameObject.Find("Docks Quay Detail (v0.4.1)");
        if (old != null) Object.DestroyImmediate(old);

        var c = NewChunk("Docks Quay Detail v041");
        var rng = new System.Random(4177);
        float g = 0.015f;   // concrete top of the quay apron

        // ---- ground stains / wet patches / oil (under everything else)
        V041Stain(c, "MI_V041_StainWet", -334f, -292f, -6f, 8f, g + 0.004f);
        V041Stain(c, "MI_V041_StainWet", -320f, -286f, 34f, 46f, g + 0.004f);
        V041Stain(c, "MI_V041_StainOil", -306f, -294f, -10f, -3f, g + 0.006f);
        V041Stain(c, "MI_V041_StainOil", -300f, -290f, 12f, 21f, g + 0.006f);
        V041Stain(c, "MI_V041_StainOil", -304f, -297f, 30f, 43f, g + 0.006f);
        V041Stain(c, "MI_V041_StainOil", -326f, -318f, -34f, -27f, g + 0.006f);
        V041Stain(c, "MI_V041_StainRust", -311f, -303f, 6f, 12f, g + 0.005f);
        V041Stain(c, "MI_V041_StainRust", -296f, -292f, 24f, 31f, g + 0.005f);
        V041Stain(c, "MI_V041_StainRust", -334f, -327f, 42f, 49f, g + 0.005f);

        // ---- gantry crane framing the foreground walk (legs at x -341.5 / -303, z -24 / -12)
        string crane = "MI_Crane_Orange";
        foreach (float gx in new[] { -341.5f, -303f })
        {
            foreach (float gz in new[] { -24f, -12f })
            {
                BoxE(c, crane, gx - 0.32f, gx + 0.32f, g, 11.2f, gz - 0.32f, gz + 0.32f, 4f, 4f, null, 61);
                BoxE(c, "MI_MetalDark", gx - 0.5f, gx + 0.5f, g, 0.5f, gz - 0.62f, gz + 0.62f, 2f, 2f, null, 63);
                BoxE(c, "MI_MetalDark", gx - 0.36f, gx + 0.36f, 0.5f, 0.78f, gz - 0.42f, gz + 0.42f, 2f, 2f, null, 63);
            }
            BoxE(c, crane, gx - 0.36f, gx + 0.36f, 10.9f, 11.75f, -25.3f, -10.7f, 4f, 4f, "MI_MetalRoof", 63);
            Beam(c, crane, new Vector3(gx, 1.9f, -23.6f), new Vector3(gx, 10.9f, -13.2f), 0.2f, 0.2f, 2f, 2f);
            Beam(c, crane, new Vector3(gx, 1.9f, -12.4f), new Vector3(gx, 10.9f, -22.8f), 0.2f, 0.2f, 2f, 2f);
        }
        foreach (float gz in new[] { -24f, -12f })
        {
            BoxE(c, crane, -341.9f, -302.6f, 10.9f, 11.8f, gz - 0.38f, gz + 0.38f, 6f, 2f, "MI_MetalRoof", 63);
        }
        // walkway + handrails on top of the bridge girders
        BoxE(c, "MI_MetalDark", -341.5f, -303f, 11.8f, 11.9f, -22.9f, -13.1f, 4f, 4f, null, 63);
        foreach (float gz in new[] { -22.9f, -13.1f })
            BoxE(c, crane, -341.5f, -303f, 12.75f, 12.85f, gz - 0.05f, gz + 0.05f, 4f, 1f, null, 63);
        // trolley, cables, spreader and hanging container over the apron
        BoxE(c, "MI_Shed_Steel", -327f, -321f, 11.9f, 12.75f, -18.65f, -17.35f, 3f, 2f, "MI_MetalRoof", 63);
        foreach (float cx in new[] { -326.2f, -321.8f })
            Beam(c, "MI_MetalDark", new Vector3(cx, 12.0f, -18f), new Vector3(cx, 8.35f, -18f), 0.06f, 0.06f, 1f, 1f);
        BoxE(c, "MI_Shed_Steel", -327.3f, -320.7f, 7.9f, 8.35f, -19.5f, -16.5f, 3f, 2f, null, 63);
        BoxE(c, "MI_Container_Teal", -326.8f, -321.2f, 5.45f, 7.85f, -19.15f, -16.85f, 3.4f, 2.6f, "MI_MetalDark", 63);

        // ---- containers on the bay side of the walk (foreground left in the dock clip)
        ContainerStack(c, rng, -337f, -36f, true, 2, g);
        ContainerStack(c, rng, -330.4f, -36f, true, 1, g);
        ContainerStack(c, rng, -337.5f, 26f, true, 2, g);
        ContainerStack(c, rng, -330.6f, 27f, true, 1, g);
        ContainerStack(c, rng, -337.5f, 58f, true, 2, g);
        ContainerStack(c, rng, -331f, 59f, true, 1, g);
        ContainerStack(c, rng, -336.5f, -64f, true, 2, g);

        // ---- floodlight tower at the north-west corner of the gantry
        Cyl(c, "MI_LampPost", -339.5f, 40f, g, 13.4f, 0.17f, 0.11f, 8, 2f, 2f);
        BoxE(c, "MI_LampPost", -341.4f, -337.6f, 13.2f, 13.45f, 39.9f, 40.1f, 2f, 1f, null, 63);
        foreach (float lx in new[] { -340.9f, -339.5f, -338.1f })
        {
            Box(c, "MI_V041_FloodLamp", lx, 13.0f, 40.25f, 0.62f, 0.42f, 0.22f, 1f, 1f, 14f, null, 63);
            Box(c, "MI_LampPost", lx, 13.28f, 40.05f, 0.7f, 0.08f, 0.5f, 1f, 1f, 14f, null, 63);
        }
        // low bollard lights along the quay parapet
        foreach (float bz in new[] { -32f, -16f, 2f, 20f, 36f, 52f })
        {
            Cyl(c, "MI_MetalDark", -344.0f, bz, g, g + 0.95f, 0.075f, 0.06f, 8, 1f, 1f);
            Box(c, "MI_V041_FloodLamp", -344.0f, g + 1.02f, bz, 0.2f, 0.16f, 0.2f, 1f, 1f, 0f, null, 63);
        }

        // ---- quay-edge mooring bollards (extra, between the 40 m ones) + mooring rope to the fishing boat
        foreach (float bz in new[] { -36f, -28f, -20f, -4f, 4f, 12f, 28f, 44f, 60f })
        {
            Cyl(c, "MI_MetalDark", -343.6f, bz, g, g + 0.62f, 0.25f, 0.21f, 10, 1f, 1f);
            Cyl(c, "MI_MetalDark", -343.6f, bz, g + 0.62f, g + 0.72f, 0.33f, 0.33f, 10, 1f, 1f);
            Cyl(c, "MI_MetalDark", -343.6f, bz, g + 0.30f, g + 0.38f, 0.265f, 0.265f, 10, 1f, 1f, false);
        }
        // ropes: bollard -> boat cleats (boat moored at x ~ -347.5, z 2..14)
        Beam(c, "MI_V041_Rope", new Vector3(-343.6f, g + 0.68f, 4f), new Vector3(-348.4f, 1.62f, 4.4f), 0.05f, 0.05f, 1f, 1f);
        Beam(c, "MI_V041_Rope", new Vector3(-343.6f, g + 0.68f, 12f), new Vector3(-348.4f, 1.62f, 11.4f), 0.05f, 0.05f, 1f, 1f);
        Beam(c, "MI_V041_Rope", new Vector3(-343.6f, g + 0.68f, 28f), new Vector3(-343.0f, g + 0.04f, 29.6f), 0.07f, 0.07f, 1f, 1f);
        // gangplank from the parapet down to the raised boat deck
        Beam(c, "MI_V041_Pallet", new Vector3(-344.7f, 1.04f, 8f), new Vector3(-347.0f, 1.46f, 8f), 0.95f, 0.09f, 1.4f, 1.4f);

        // ---- cargo cluster 1 (right of the walk, z -34..-22): crates, pallets, drums
        V041PalletStack(c, -299.4f, -31.2f, 6f, 5, g);
        V041Crate(c, -299.4f, -31.2f, 1.15f, 6f, g + 0.78f);
        V041Crate(c, -301.6f, -33.4f, 1.3f, -14f, g);
        V041Crate(c, -301.2f, -33.1f, 0.95f, 11f, g + 1.30f);
        V041Crate(c, -300.6f, -29.4f, 1.05f, 22f, g);
        V041Crate(c, -297.4f, -34.4f, 0.8f, -6f, g);
        V041Crate(c, -298.9f, -34.5f, 0.7f, 15f, g + 0.80f, "MI_V041_CrateBlue");
        V041Crate(c, -297.6f, -26.2f, 0.9f, 8f, g, "MI_V041_CrateRed");
        foreach (var d in new[] { new Vector3(-296.4f, 0f, -29.2f), new Vector3(-295.7f, 0f, -30.0f), new Vector3(-296.5f, 0f, -30.9f), new Vector3(-298.2f, 0f, -24.4f) })
            V041Drum(c, (d.z < -29.5f && d.x > -296.5f) ? "MI_V041_DrumBlue" : "MI_V041_DrumRed", d.x, d.z, g);
        V041Drum(c, "MI_V041_DrumAmber", -295.2f, -24.2f, g, true);

        // ---- cargo cluster 2 (right of the walk, z 14..28): flatbed truck loaded with pallets + crates, drums
        {
            float tx = -306.5f, tz = 17f;
            // chassis + deck (truck faces south)
            BoxE(c, "MI_MetalDark", tx - 1.05f, tx + 1.05f, g + 0.55f, g + 0.95f, tz - 3.6f, tz + 3.4f, 4f, 4f, null, 63);
            BoxE(c, "MI_V041_Pallet", tx - 1.25f, tx + 1.25f, g + 0.95f, g + 1.10f, tz - 3.6f, tz + 1.2f, 2f, 2f, null, 63);
            foreach (float wz in new[] { tz - 2.8f, tz - 0.6f, tz + 2.7f })
                foreach (float sx in new[] { -1.18f, 1.18f })
                    Cyl(c, "MI_Rubber", tx + sx, wz, g + 0.14f, g + 0.48f, 0.48f, 0.48f, 14, 2f, 2f);
            // cab
            BoxE(c, "MI_V041_TruckCab", tx - 1.15f, tx + 1.15f, g + 0.55f, g + 2.45f, tz + 1.4f, tz + 3.5f, 3f, 3f, "MI_V041_TruckCab", 63);
            BoxE(c, "MI_Glass", tx - 1.16f, tx + 1.16f, g + 1.72f, g + 2.28f, tz + 2.35f, tz + 3.46f, 2f, 2f, null, 63);
            BoxE(c, "MI_Glass", tx - 1.17f, tx + 1.17f, g + 1.72f, g + 2.28f, tz + 1.46f, tz + 2.3f, 2f, 2f, null, 63);
            BoxE(c, "MI_MetalDark", tx - 1.22f, tx + 1.22f, g + 0.55f, g + 0.85f, tz + 3.45f, tz + 3.72f, 2f, 2f, null, 63);
            BoxE(c, "MI_V041_FloodLamp", tx - 1.0f, tx - 0.6f, g + 0.95f, g + 1.12f, tz + 3.5f, tz + 3.66f, 1f, 1f, null, 63);
            BoxE(c, "MI_V041_FloodLamp", tx + 0.6f, tx + 1.0f, g + 0.95f, g + 1.12f, tz + 3.5f, tz + 3.66f, 1f, 1f, null, 63);
            // cargo on the deck
            V041PalletStack(c, tx, tz - 1.9f, 0f, 2, g + 1.10f);
            V041Crate(c, tx, tz - 1.9f, 1.0f, 4f, g + 1.42f);
            V041Crate(c, tx + 0.1f, tz - 1.8f, 0.75f, -8f, g + 2.42f, "MI_V041_CrateBlue");
            V041Crate(c, tx - 0.15f, tz - 0.65f, 0.95f, 10f, g + 1.10f, "MI_V041_CrateRed");
            for (int i = 0; i < 3; i++)
                Box(c, "MI_V041_TarpBlue", tx, g + 1.55f + i * 0.02f, tz - 0.65f, 1.1f, 0.9f, 1.1f, 2f, 2f, 10f + i, null, 63);
            // ramps / chocks
            Beam(c, "MI_MetalDark", new Vector3(tx - 0.8f, g + 0.02f, tz - 4.6f), new Vector3(tx - 0.8f, g + 0.95f, tz - 3.55f), 0.28f, 0.07f, 2f, 2f);
            Beam(c, "MI_MetalDark", new Vector3(tx + 0.8f, g + 0.02f, tz - 4.6f), new Vector3(tx + 0.8f, g + 0.95f, tz - 3.55f), 0.28f, 0.07f, 2f, 2f);
        }
        foreach (var d in new[] { new Vector3(-300.2f, 0f, 14.6f), new Vector3(-300.9f, 0f, 15.4f), new Vector3(-300.1f, 0f, 16.1f), new Vector3(-300.8f, 0f, 16.9f) })
            V041Drum(c, (d.z < 15.6f) ? "MI_V041_DrumBlue" : "MI_V041_DrumBlue", d.x, d.z, g);
        V041Drum(c, "MI_V041_DrumRed", -299.4f, 15.8f, g);

        // ---- forklift (right of the walk, z 46)
        {
            float fx = -300.6f, fz = 47f; float yaw = 200f;
            var q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = q * Vector3.forward, right = q * Vector3.right;
            Vector3 P(float r, float y, float f) => new Vector3(fx, g, fz) + right * r + Vector3.up * y + fwd * f;
            BoxFrame(c, "MI_V041_Forklift", P(0f, 0.75f, -0.1f), right, Vector3.up, fwd, 0.56f, 0.42f, 0.95f, 2f, 2f, "MI_MetalDark", null, 63);
            BoxFrame(c, "MI_MetalDark", P(0f, 1.32f, -0.55f), right, Vector3.up, fwd, 0.38f, 0.18f, 0.25f, 1.5f, 1.5f, null, null, 63);
            BoxFrame(c, "MI_Rubber", P(0f, 1.28f, 0.05f), right, Vector3.up, fwd, 0.42f, 0.06f, 0.55f, 2f, 2f, null, null, 63);
            foreach (float r in new[] { -0.5f, 0.5f })
                foreach (float f in new[] { -0.62f, 0.62f })
                    Cyl(c, "MI_Rubber", P(r, 0f, f).x, P(r, 0f, f).z, g, g + 0.58f, 0.29f, 0.29f, 12, 2f, 2f);
            foreach (float r in new[] { -0.34f, 0.34f })
            {
                Beam(c, "MI_MetalDark", P(r, 0.55f, 0.86f), P(r, 2.55f, 0.96f), 0.09f, 0.12f, 2f, 2f);
                Beam(c, "MI_MetalDark", P(r, 0.06f, 0.86f), P(r, 0.08f, 1.75f), 0.11f, 0.05f, 2f, 2f);
                Beam(c, "MI_MetalDark", P(r, 1.30f, 0.86f), P(r, 1.30f, 0.92f), 0.07f, 0.32f, 2f, 2f);
            }
            BoxFrame(c, "MI_V041_Forklift", P(0f, 2.45f, 0.86f), right, Vector3.up, fwd, 0.5f, 0.07f, 0.5f, 2f, 2f, null, null, 63);
            // pallet on the forks + crate
            V041PalletStack(c, P(0f, 0f, 1.35f).x, P(0f, 0f, 1.35f).z, yaw, 1, g + 0.13f);
            V041Crate(c, P(0f, 0f, 1.35f).x, P(0f, 0f, 1.35f).z, 0.8f, yaw + 8f, g + 0.27f);
        }

        // ---- cargo cluster 3 (right of the walk, z 54..66): crate stack and pallets
        V041Crate(c, -302.5f, 58f, 1.35f, 6f, g);
        V041Crate(c, -302.4f, 58f, 1.05f, -9f, g + 1.35f);
        V041Crate(c, -302.2f, 57.9f, 0.8f, 14f, g + 2.40f, "MI_V041_CrateBlue");
        V041Crate(c, -300.4f, 60.2f, 1.15f, 20f, g, "MI_V041_CrateRed");
        V041Crate(c, -304.4f, 55.6f, 0.95f, -4f, g);
        V041PalletStack(c, -298.6f, 56.6f, 12f, 4, g);
        V041PalletStack(c, -304.8f, 61.6f, -6f, 3, g);
        V041Drum(c, "MI_V041_DrumBlue", -298.9f, 62.6f, g);
        V041Drum(c, "MI_V041_DrumRed", -299.6f, 63.3f, g);

        // ---- cable reels + cones (right edge of the walk, never inside the walking lane x -291..-276)
        foreach (float rz in new[] { 34f, -6f })
        {
            float rx = -298.2f;
            Cyl(c, "MI_V041_Pallet", rx, rz, g + 0.03f, g + 0.15f, 0.72f, 0.72f, 14, 2f, 2f);
            Cyl(c, "MI_MetalDark", rx, rz, g + 0.15f, g + 0.75f, 0.42f, 0.42f, 12, 2f, 2f, false);
            Cyl(c, "MI_V041_Pallet", rx, rz, g + 0.75f, g + 0.87f, 0.72f, 0.72f, 14, 2f, 2f);
        }
        foreach (float cz in new[] { -40f, -36.5f, -33.2f, 70f, 73.4f })
            V041Cone(c, -292.4f, cz, g);
        V041Cone(c, -291.8f, -30.2f, g, true);

        // ---- stacked shipping containers behind the gantry on the bay side (depth for the foreground)
        ContainerStack(c, rng, -337.4f, -2f, true, 1, g);
        ContainerStack(c, rng, -337.2f, -50f, true, 2, g);

        // ---- cargo cluster 0 (right edge of the walk at the very start, z -42..-33)
        V041PalletStack(c, -298.6f, -40.2f, -8f, 6, g);
        V041Crate(c, -298.6f, -40.2f, 1.05f, -8f, g + 0.93f, "MI_V041_CrateBlue");
        V041Crate(c, -300.6f, -41.4f, 1.25f, 12f, g);
        V041Crate(c, -300.4f, -41.2f, 0.9f, -15f, g + 1.25f, "MI_V041_CrateRed");
        V041Crate(c, -297.2f, -37.6f, 0.85f, 18f, g);
        foreach (var d0 in new[] { new Vector3(-302.9f, 0f, -38.2f), new Vector3(-303.6f, 0f, -39.0f), new Vector3(-302.8f, 0f, -39.8f) })
            V041Drum(c, "MI_V041_DrumBlue", d0.x, d0.z, g);
        V041Drum(c, "MI_V041_DrumAmber", -304.2f, -38.0f, g);
        V041Cone(c, -293.0f, -41.5f, g);

        var go = SaveChunk(c, mapRoot.transform, true, true, true);
        go.name = "Docks Quay Detail (v0.4.1)";
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[V041] docks detail built");
    }
}
