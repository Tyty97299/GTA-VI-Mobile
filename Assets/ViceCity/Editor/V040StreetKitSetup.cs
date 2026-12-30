using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// v0.4.0 Track 2: Vice City street kit.
///  * Remaps the embedded V040 FBX material slots to the project's textured URP materials.
///  * Saves a prefab for each of the 12 V040 models (LOD groups kept) in Assets/ViceCity/V040/Prefabs.
///  * Places the Art Deco hotel row on the north strip (fronts at x = -15.6, facing the boulevard).
///  * Fixes PBR AO: ground materials get _OcclusionMap = their packed _G mask (G = AO).
///  * Turns on GPU instancing for the kit materials.
///  * Hides the legacy low-poly leftover palms ("Palm Trees" / M_PalmLeaf).
/// Run: unity command script run --file Assets/ViceCity/Editor/V040StreetKitSetup.cs --entry V040StreetKitSetup.Run
/// </summary>
public static class V040StreetKitSetup
{
    private const string ScenePath = "Assets/Scenes/ViceCity.unity";
    private const string ModelDir = "Assets/ViceCity/V040/Models";
    private const string PrefabDir = "Assets/ViceCity/V040/Prefabs";
    private const string ReportPath = "Tools/Blender/reports/v040_street_kit.txt";

    private static Dictionary<string, Material> matsByName;

    private static readonly Dictionary<string, string[]> Remaps = new Dictionary<string, string[]>
    {
        { "V040_Hotel_Deco_A", new[] { "Stucco=V035_Stucco_Cream", "Trim=MI_Trim_White", "DarkGlass=V035_GlassDarkReflective", "Metal=MI_MetalDark", "Concrete=V035_CurbConcrete" } },
        { "V040_Hotel_Deco_B", new[] { "Stucco=V035_Stucco_Coral", "Trim=MI_Trim_White", "DarkGlass=V035_GlassDarkReflective", "Metal=MI_MetalDark", "Concrete=V035_CurbConcrete" } },
        { "V040_Hotel_Deco_C", new[] { "Stucco=V035_Stucco_Pink", "Trim=MI_Trim_White", "DarkGlass=V035_GlassDarkReflective", "Metal=MI_MetalDark" } },
        { "V040_Palm_1_1", new[] { "Palm_Center=V040_Palm_Center", "Palm_Trunk=V040_Palm_Trunk", "Palm_Leaf=V040_Palm_Leaf" } },
        { "V040_Road_Straight", new[] { "Asphalt=V035_Asphalt", "Trim=MI_RoadPaintWhite" } },
        { "V040_Road_Crosswalk", new[] { "Asphalt=V035_Asphalt", "Trim=MI_RoadPaintWhite" } },
        { "V040_Boardwalk_Plank", new[] { "WoodDeck=MI_DeckWood" } },
        { "V040_Curb_Sidewalk", new[] { "Concrete=V035_CurbConcrete" } },
        { "V040_Causeway_Span", new[] { "Asphalt=V035_Asphalt", "Concrete=V035_CurbConcrete", "Metal=MI_MetalDark", "Trim=MI_RoadPaintWhite" } },
        { "V040_Causeway_Ramp", new[] { "Asphalt=V035_Asphalt", "Concrete=V035_CurbConcrete", "Metal=MI_MetalDark", "Trim=MI_RoadPaintWhite" } },
        { "V040_SportCar_3", new[] { "Wheel=V034_Car3_Wheel", "Car_Body=V034_Car3_Body", "Plastic=V034_Car3_Plastic", "Front_Window=V034_Car3_FrontWindow", "Under_Car=V034_Car3_UnderCar", "Projector=V034_Car3_Projector", "Windows=V034_Car3_Windows", "Mud=V034_Car3_Mud", "Rear_Light=V034_Car3_Rear_Light", "Front_Light=V034_Car3_HeadLight", "Steel=V034_Car3_Steel" } },
        { "V040_R1", new[] { "R1_Wheel=V034_R1_Wheel_red", "R1_Body=V034_R1_Body_red", "R1_Glass=V034_R1_Glass", "R1_Steering=V034_R1_Steering", "R1_HeadLight=V034_R1_HeadLight", "R1_RearLight=V034_R1_RearLight" } },
    };

    private static readonly string[] HotelOrder = { "A", "B", "C", "B", "A", "C", "C", "A", "B", "A" };
    private const int HotelCount = 21;
    // Fronts sit at x = -13.05 (awnings reach -12.12): ~0.55 m in front of the old strip facade visuals (about x = -13.6).
    private const float HotelFrontX = -13.05f;
    private const float HotelFirstZ = 300f;
    private const float HotelPitch = 8.0f;
    private const float HotelGroundY = 0.17f;

    [MenuItem("ViceCity/V040/Build Street Kit + Hotels")]
    public static void Run()
    {
        var sb = new StringBuilder();
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // ---- Material index
        matsByName = new Dictionary<string, Material>();
        foreach (string g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/ViceCity" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            string n = Path.GetFileNameWithoutExtension(p);
            if (!matsByName.ContainsKey(n)) matsByName[n] = AssetDatabase.LoadAssetAtPath<Material>(p);
        }

        // ---- 1. PBR AO fix: packed V035 mask (_G: R metallic, G AO, A smoothness) -> _OcclusionMap
        int aoFixed = 0;
        var aoNames = new List<string>();
        foreach (var kv in matsByName)
        {
            Material m = kv.Value;
            if (m == null || !m.HasProperty("_OcclusionMap")) continue;
            Texture occ = m.GetTexture("_OcclusionMap");
            Texture mg = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null;
            if (occ != null || mg == null) continue;
            string tn = mg.name;
            if (!tn.EndsWith("_G")) continue;
            m.SetTexture("_OcclusionMap", mg);
            m.SetFloat("_OcclusionStrength", 1f);
            EditorUtility.SetDirty(m);
            aoFixed++;
            if (aoNames.Count < 30) aoNames.Add(kv.Key);
        }
        sb.AppendLine("AO _OcclusionMap assigned on " + aoFixed + " packed-mask materials: " + string.Join(", ", aoNames));

        // ---- 2. Remap + prefab for each V040 model
        Directory.CreateDirectory(PrefabDir);
        var prefabPaths = new Dictionary<string, string>();
        foreach (var kv in Remaps)
        {
            string modelName = kv.Key;
            string modelPath = ModelDir + "/" + modelName + ".fbx";
            if (!File.Exists(modelPath)) { sb.AppendLine("MISSING model " + modelPath); continue; }
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null) { sb.AppendLine("no ModelImporter for " + modelPath); continue; }
            var lines = new List<string>();
            foreach (string pair in kv.Value)
            {
                int eq = pair.IndexOf('=');
                string slot = pair.Substring(0, eq), matName = pair.Substring(eq + 1);
                Material m;
                if (!matsByName.TryGetValue(matName, out m) || m == null)
                {
                    // case-insensitive retry
                    foreach (var mk in matsByName) if (string.Equals(mk.Key, matName, System.StringComparison.OrdinalIgnoreCase)) { m = mk.Value; break; }
                }
                if (m == null) { lines.Add(slot + "->MISSING(" + matName + ")"); continue; }
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), m);
                if (!m.enableInstancing) { m.enableInstancing = true; EditorUtility.SetDirty(m); }
                lines.Add(slot + "->" + m.name);
            }
            importer.SaveAndReimport();

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) { sb.AppendLine(modelName + ": remap ok but model load failed"); continue; }
            string prefabPath = PrefabDir + "/" + modelName + ".prefab";
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.name = modelName;
            PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            Object.DestroyImmediate(inst);
            prefabPaths[modelName] = prefabPath;
            bool lod = model.GetComponentsInChildren<LODGroup>(true).Length > 0;
            sb.AppendLine(modelName + " prefab OK lodGroup=" + lod + " | " + string.Join(", ", lines));
        }

        // ---- 3. Place the Art Deco hotel row (north strip, facing +X toward the boulevard)
        GameObject oldRoot = GameObject.Find("V040 World");
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);
        GameObject root = new GameObject("V040 World");
        int placed = 0;
        for (int i = 0; i < HotelCount; i++)
        {
            string v = HotelOrder[i % HotelOrder.Length];
            string prefabPath;
            if (!prefabPaths.TryGetValue("V040_Hotel_Deco_" + v, out prefabPath)) continue;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(root.transform, false);
            go.name = "Hotel Deco " + v + " " + (i + 1).ToString("00");
            go.transform.position = new Vector3(HotelFrontX, HotelGroundY, HotelFirstZ + i * HotelPitch);
            go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            // Taller storeys (x1.3) so the new art-deco row clears the old 25 m backdrop block behind it;
            // 0.9 in plan so the module is 7.8 m wide (8.0 m pitch) and its awnings stay clear of the palm row.
            go.transform.localScale = new Vector3(0.9f, 1.3f, 0.9f);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            placed++;
        }
        sb.AppendLine("hotels placed=" + placed + " frontX=" + HotelFrontX + " z " + HotelFirstZ + ".." + (HotelFirstZ + (HotelCount - 1) * HotelPitch).ToString("0.0"));

        // ---- 4. Hygiene: hide legacy low-poly leftovers (Palm Trees / M_PalmLeaf)
        GameObject legacy = GameObject.Find("Palm Trees");
        int legacyRends = 0;
        if (legacy != null)
        {
            legacyRends = legacy.GetComponentsInChildren<Renderer>(true).Length;
            if (legacy.activeSelf) { legacy.SetActive(false); }
            sb.AppendLine("legacy 'Palm Trees' hidden (renderers=" + legacyRends + ")");
        }
        else sb.AppendLine("legacy 'Palm Trees' not found (nothing to hide)");
        int otherPalmLeaf = 0;
        var otherNames = new HashSet<string>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r == null) continue;
            foreach (Material m in r.sharedMaterials)
            {
                if (m != null && m.name == "M_PalmLeaf")
                {
                    otherPalmLeaf++;
                    otherNames.Add(r.transform.root.name);
                }
            }
        }
        sb.AppendLine("active renderers still using M_PalmLeaf: " + otherPalmLeaf + " roots: " + string.Join(",", otherNames));

        // ---- 5. Summary of V040 World prefab instances
        int v040 = 0;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r != null) v040++;
        sb.AppendLine("V040 World renderers=" + v040);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[V040StreetKitSetup] done\n" + sb);
    }
}
