using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// v0.4.0 palm wind fix-up (step 0).
///
/// Root cause of the "palms do not move" bug: the 184 V034_Palm instances in ViceCity.unity were marked
/// BatchingStatic (static flags 86). Static batching bakes the vertices into world space (object matrix =
/// identity), so the old shader measured v.positionOS.y = world Y (3..8 m) against _WindHeightBase = 16 m
/// and saturate() returned 0 -> zero displacement. The material was also authored with _WindStrength = 22
/// (metres in object space) and _Flutter = 0.35, which would have thrown the tips 3.5 m if it ever fired.
///
/// This script:
///  1. Writes the corrected wind values on V034_Palm_Leaf (mesh-height mode, strength 0.20 m at the tips,
///     flutter 0.04 m, sway curve 2.0, instancing on) and matches the shader GUID.
///  2. Creates the V040 palm materials in Assets/ViceCity/V040/Materials:
///       V040_Palm_Leaf   - vertex colour R mode (the gradient baked by optimize_palms.py)
///       V040_Palm_Trunk  - URP/Lit trunk
///       V040_Palm_Center - URP/Lit crown boss
///  3. Strips BatchingStatic from every V034_Palm prefab instance (root + LOD children) so the leaves go
///     through GPU instancing with a per-instance object matrix (per-palm wind phase), and keeps the
///     prefab asset itself free of BatchingStatic.
///  4. Prints a short report (before / after flags, material values, palm mesh height).
///
/// Menu: Tools > Vice City > V040 Palm Wind Fix
/// CLI : unity command script run --file Assets/ViceCity/Editor/V040PalmWind.cs --entry V040PalmWind.Apply
/// </summary>
public static class V040PalmWind
{
    public const string ShaderPath = "Assets/ViceCity/Shaders/VCPalmWind.shader";
    public const string LeafMatPath = "Assets/ViceCity/V034/Materials/Palm/V034_Palm_Leaf.mat";
    public const string TrunkMatPath = "Assets/ViceCity/V034/Materials/Palm/V034_Palm_Trunk.mat";
    public const string PalmPrefabPath = "Assets/ViceCity/V034/Prefabs/V034_Palm.prefab";
    public const string V040MatDir = "Assets/ViceCity/V040/Materials";
    public const string ScenePath = "Assets/Scenes/ViceCity.unity";

    // Old PalmTreePack palm mesh is 43.7 units tall in object space, and the prefab instances scale it ~0.16.
    // _WindMode = 0 divides object-space Y by this height, so the gradient is independent of the scale.
    public const float V034PalmHeight = 43.7f;
    public const float V040PalmHeight = 14.567f;

    [MenuItem("Tools/Vice City/V040 Palm Wind Fix")]
    public static void Apply()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== V040 palm wind fix ===");

        Shader wind = Shader.Find("ViceCity/PalmWind");
        if (wind == null)
        {
            Debug.LogError("[V040PalmWind] shader ViceCity/PalmWind not found");
            return;
        }

        // ---- 1. V034 leaf material (old PalmTreePack palms, height mode) -----------------------
        float palmHeight = V034PalmHeight;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PalmPrefabPath);
        if (prefab != null)
        {
            var l0 = prefab.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(mf => mf.sharedMesh != null && mf.name.Contains("LOD0"));
            if (l0 != null) palmHeight = l0.sharedMesh.bounds.size.y;
        }
        Material leaf = AssetDatabase.LoadAssetAtPath<Material>(LeafMatPath);
        if (leaf == null)
        {
            Debug.LogError("[V040PalmWind] missing " + LeafMatPath);
            return;
        }
        leaf.shader = wind;
        leaf.SetFloat("_WindMode", 0f);
        leaf.SetFloat("_PalmHeight", palmHeight);
        leaf.SetFloat("_WindStrength", 0.20f);
        leaf.SetFloat("_WindSpeed", 1.0f);
        leaf.SetFloat("_SwayPower", 2.0f);
        leaf.SetFloat("_Flutter", 0.04f);
        leaf.SetFloat("_Translucency", 0.55f);
        leaf.SetFloat("_Cutoff", 0.35f);
        leaf.enableInstancing = true;
        EditorUtility.SetDirty(leaf);
        AssetDatabase.SaveAssetIfDirty(leaf);

        Material trunk = AssetDatabase.LoadAssetAtPath<Material>(TrunkMatPath);

        sb.AppendLine("V034_Palm_Leaf: shader=" + leaf.shader.name
            + " instancing=" + leaf.enableInstancing
            + " mode=" + leaf.GetFloat("_WindMode")
            + " palmHeight=" + palmHeight.ToString("0.00") + "m"
            + " strength=" + leaf.GetFloat("_WindStrength")
            + " speed=" + leaf.GetFloat("_WindSpeed")
            + " swayPower=" + leaf.GetFloat("_SwayPower")
            + " flutter=" + leaf.GetFloat("_Flutter"));

        // ---- 2. V040 palm materials (vertex colour R mode) ------------------------------------
        EnsureFolder(V040MatDir);
        Material v040Leaf = SaveCopy(leaf, V040MatDir + "/V040_Palm_Leaf.mat", m =>
        {
            m.name = "V040_Palm_Leaf";
            m.SetFloat("_WindMode", 1f);
            m.SetFloat("_PalmHeight", V040PalmHeight);
            m.enableInstancing = true;
        });
        Material v040Trunk = trunk != null ? SaveCopy(trunk, V040MatDir + "/V040_Palm_Trunk.mat", m =>
        {
            m.name = "V040_Palm_Trunk";
            m.enableInstancing = true;
        }) : null;
        Material v040Center = trunk != null ? SaveCopy(trunk, V040MatDir + "/V040_Palm_Center.mat", m =>
        {
            m.name = "V040_Palm_Center";
            m.enableInstancing = true;
        }) : null;
        sb.AppendLine("V040 materials: leaf=" + (v040Leaf != null) + " trunk=" + (v040Trunk != null) + " center=" + (v040Center != null)
            + " | V040_Palm_Leaf mode=" + (v040Leaf != null ? v040Leaf.GetFloat("_WindMode") : -1f));

        // ---- 3. strip BatchingStatic from palm instances + prefab -----------------------------
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        string prefabGuid = AssetDatabase.AssetPathToGUID(PalmPrefabPath);
        var roots = new HashSet<GameObject>();
        int scanned = 0;
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null || t.parent == null) continue;
            GameObject root = PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject);
            if (root == null) continue;
            if (!root.name.ToLowerInvariant().Contains("palm")) continue;
            if (!string.IsNullOrEmpty(prefabGuid) && PrefabUtility.GetCorrespondingObjectFromOriginalSource(root) != null)
            {
                string src = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromOriginalSource(root));
                if (!src.EndsWith("V034_Palm.prefab", StringComparison.OrdinalIgnoreCase)) continue;
            }
            roots.Add(root);
            scanned++;
        }

        int cleared = 0, batchingBefore = 0;
        foreach (GameObject root in roots)
        {
            foreach (Transform tr in root.GetComponentsInChildren<Transform>(true))
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(tr.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0)
                {
                    batchingBefore++;
                    GameObjectUtility.SetStaticEditorFlags(tr.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                    cleared++;
                }
            }
        }
        if (prefab != null)
        {
            using (var so = new SerializedObject(prefab))
            {
                var p = so.FindProperty("m_StaticEditorFlags");
                if (p != null && p.intValue != 0)
                {
                    p.intValue &= ~(int)StaticEditorFlags.BatchingStatic;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(prefab);
                    AssetDatabase.SaveAssetIfDirty(prefab);
                }
            }
        }
        if (cleared > 0)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        sb.AppendLine("V034_Palm instances=" + roots.Count + " transformsScanned=" + scanned
            + " batchingStaticBefore=" + batchingBefore + " cleared=" + cleared + " sceneSaved=" + (cleared > 0));

        // ---- 4. leftover legacy palm renderers using M_PalmLeaf (not the wind shader) ----------
        var legacy = new List<string>();
        foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            foreach (var m in r.sharedMaterials)
            {
                if (m != null && m.name == "M_PalmLeaf") { legacy.Add(r.name + " (" + m.shader.name + ")"); break; }
            }
        }
        sb.AppendLine("legacy M_PalmLeaf renderers (no wind): " + legacy.Count + (legacy.Count > 0 ? " -> " + string.Join(", ", legacy) : ""));

        string text = sb.ToString();
        Debug.Log("[V040PalmWind] " + text);
        try
        {
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools/Blender/reports/palm_wind_fix.txt"));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[V040PalmWind] report write failed: " + e.Message);
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string leaf = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    private static Material SaveCopy(Material src, string path, Action<Material> edit)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(src);
            AssetDatabase.CreateAsset(m, path);
        }
        else
        {
            m.CopyPropertiesFromMaterial(src);
            m.shader = src.shader;
        }
        edit(m);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssetIfDirty(m);
        return m;
    }
}
