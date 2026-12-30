using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// v0.4.0 Blender asset pipeline - Unity setup and verification for the FBX files exported to
/// Assets/ViceCity/V040/Models.
///
/// It touches ONLY the V040 models (their import settings, embedded materials and native LOD setup).
/// It does not edit the scene, prefabs, scripts or existing materials.
///
///  * ModelImporter: Read/Write off, normals imported from the FBX (weighted normals), MikkTSpace
///    tangents, no mesh compression, no animation / camera / light / visibility / constraint /
///    blend shape / collider import, Unity's own mesh LOD generator off, vertex colours on,
///    materials embedded in the FBX (no stray .mat files), vertex welding on.
///  * LODGroup: Unity's native LOD import reads the _LOD0/_LOD1/_LOD2 object names and builds the
///    LODGroup. This script sets the screen-relative transition heights (m_LODScreenPercentages)
///    to the values below: vehicles 0.55 / 0.20 / 0.05, palm 0.50 / 0.18 / 0.05,
///    buildings + causeway 0.40 / 0.06. Single-mesh modules get no LODGroup.
///  * GPU instancing is turned on for the embedded V040 materials (one material per slot, shared
///    by all LODs and by every instance of the prefab).
///  * Prints and saves the triangle table + import checks.
///
/// Menu: Tools > Vice City > V040 Blender Import > Configure + Report
/// CLI : unity command script run --file Assets/ViceCity/Editor/V040BlenderImport.cs --entry V040BlenderImport.ConfigureAll
/// </summary>
public static class V040BlenderImport
{
    public const string ModelsDir = "Assets/ViceCity/V040/Models";
    private const string BlenderJson = "Tools/Blender/reports/assets.json";
    private const string UnityReport = "Tools/Blender/reports/unity_import_report.txt";

    // Screen-relative transition heights, LOD0 first (stored by Unity in the .meta as
    // lODScreenPercentages and used by the native LODGroup builder).
    private static readonly float[] ThreeLodVehicle = { 0.55f, 0.20f, 0.05f };
    private static readonly float[] ThreeLodPalm = { 0.50f, 0.18f, 0.05f };
    private static readonly float[] TwoLod = { 0.40f, 0.06f };

    private static readonly Regex LodToken = new Regex("_LOD(\\d)", RegexOptions.Compiled);

    private static readonly string[] Header =
    {
        "Asset name", "Original tris", "LOD0 tris", "LOD1 tris", "LOD2 tris", "Material slots", "Exported FBX path"
    };

    [MenuItem("Tools/Vice City/V040 Blender Import/Configure + Report")]
    public static void ConfigureAll()
    {
        var originals = LoadOriginalTris();
        var paths = AssetDatabase.FindAssets("t:Model", new[] { ModelsDir })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => string.Equals(Path.GetDirectoryName(p).Replace('\\', '/'), ModelsDir, StringComparison.OrdinalIgnoreCase)
                        && p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        var rows = new List<string[]>();
        var checks = new StringBuilder();
        int reimported = 0, problems = 0;

        foreach (string path in paths)
        {
            string asset = Path.GetFileNameWithoutExtension(path);
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null)
            {
                problems++;
                checks.AppendLine("CHECK " + asset + ": PROBLEM no ModelImporter at " + path);
                rows.Add(new[] { asset, "-", "-", "-", "-", "-", path });
                continue;
            }

            int lodCount = CountLods(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            float[] screen = TargetScreen(lodCount, asset);
            if (ConfigureImporter(imp, screen))
            {
                imp.SaveAndReimport();
                reimported++;
            }

            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            string[] row;
            string check = VerifyAsset(asset, path, go, imp, lodCount, screen, originals, out row);
            rows.Add(row);
            checks.AppendLine(check);
            if (check.Contains("PROBLEM")) problems++;
        }

        var sb = new StringBuilder();
        sb.AppendLine("V040 Blender asset table (Unity editor, triangle counts from the imported meshes)");
        sb.AppendLine("Generated " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " UTC, FBX folder " + ModelsDir);
        sb.AppendLine();
        sb.Append(FormatTable(Header, rows));
        sb.AppendLine();
        sb.AppendLine("Import checks");
        sb.Append(checks);
        sb.AppendLine();
        sb.AppendLine("Reimported this run: " + reimported + " | Problems: " + problems + " | Models: " + paths.Count);
        sb.AppendLine("Note: the embedded V040 materials are plain URP/Lit materials without textures (one per slot,");
        sb.AppendLine("GPU instancing on). Assign existing V035 materials or textures to the slots to finish the look.");

        string text = sb.ToString();
        Debug.Log("[V040] " + text);

        try
        {
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", UnityReport));
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[V040] could not write " + UnityReport + ": " + e.Message);
        }

        Debug.Log("[V040] ConfigureAll done: models=" + paths.Count + " reimported=" + reimported + " problems=" + problems);
    }

    // ---------------------------------------------------------------------------------------------

    private static int CountLods(GameObject go)
    {
        if (go == null) return 0;
        int max = -1;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var m = LodToken.Match(r.name);
            if (m.Success) max = Mathf.Max(max, int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
        }
        return max + 1;
    }

    private static float[] TargetScreen(int lodCount, string asset)
    {
        if (lodCount >= 3) return asset.IndexOf("Palm", StringComparison.OrdinalIgnoreCase) >= 0 ? ThreeLodPalm : ThreeLodVehicle;
        if (lodCount == 2) return TwoLod;
        return null;
    }

    private static bool ConfigureImporter(ModelImporter imp, float[] screen)
    {
        bool changed = false;
        if (imp.isReadable) { imp.isReadable = false; changed = true; }
        if (imp.importNormals != ModelImporterNormals.Import) { imp.importNormals = ModelImporterNormals.Import; changed = true; }
        if (imp.importTangents != ModelImporterTangents.CalculateMikk) { imp.importTangents = ModelImporterTangents.CalculateMikk; changed = true; }
        if (imp.animationType != ModelImporterAnimationType.None) { imp.animationType = ModelImporterAnimationType.None; changed = true; }
        if (imp.importCameras) { imp.importCameras = false; changed = true; }
        if (imp.importLights) { imp.importLights = false; changed = true; }
        if (imp.importVisibility) { imp.importVisibility = false; changed = true; }
        if (imp.importConstraints) { imp.importConstraints = false; changed = true; }
        if (imp.importBlendShapes) { imp.importBlendShapes = false; changed = true; }
        if (imp.addCollider) { imp.addCollider = false; changed = true; }
        if (!imp.importVertexColors) { imp.importVertexColors = true; changed = true; }   // palm wind gradient lives in vertex colour R
        if (!imp.weldVertices) { imp.weldVertices = true; changed = true; }
        if (imp.meshCompression != ModelImporterMeshCompression.Off) { imp.meshCompression = ModelImporterMeshCompression.Off; changed = true; }
        if (imp.generateMeshLods) { imp.generateMeshLods = false; changed = true; }
        if (imp.materialLocation != ModelImporterMaterialLocation.InPrefab) { imp.materialLocation = ModelImporterMaterialLocation.InPrefab; changed = true; }
        if (imp.materialName != ModelImporterMaterialName.BasedOnMaterialName) { imp.materialName = ModelImporterMaterialName.BasedOnMaterialName; changed = true; }
        if (imp.materialSearch != ModelImporterMaterialSearch.Local) { imp.materialSearch = ModelImporterMaterialSearch.Local; changed = true; }

        // Native LOD screen heights: ModelImporter has no public property for the array, so set the
        // serialized field m_LODScreenPercentages (the same field the Inspector edits).
        if (screen != null)
        {
            var so = new SerializedObject(imp);
            var p = so.FindProperty("m_LODScreenPercentages");
            if (p != null && p.isArray)
            {
                bool same = p.arraySize == screen.Length;
                for (int i = 0; same && i < screen.Length; i++)
                    same = Mathf.Abs(p.GetArrayElementAtIndex(i).floatValue - screen[i]) < 1e-4f;
                if (!same)
                {
                    p.arraySize = screen.Length;
                    for (int i = 0; i < screen.Length; i++)
                        p.GetArrayElementAtIndex(i).floatValue = screen[i];
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
            }
        }
        return changed;
    }

    private static string VerifyAsset(string asset, string path, GameObject go, ModelImporter imp, int lodCount,
        float[] screen, Dictionary<string, int> originals, out string[] row)
    {
        var issues = new List<string>();
        var notes = new List<string>();
        row = new[] { asset, "-", "-", "-", "-", "-", path };
        if (go == null)
        {
            issues.Add("prefab did not load");
            return "CHECK " + asset + ": PROBLEM " + string.Join("; ", issues);
        }

        // ---- importer flags (re-read after SaveAndReimport) ----
        if (imp.isReadable) issues.Add("isReadable=true");
        if (imp.importNormals != ModelImporterNormals.Import) issues.Add("importNormals=" + imp.importNormals);
        if (imp.importTangents != ModelImporterTangents.CalculateMikk) issues.Add("importTangents=" + imp.importTangents);
        if (imp.animationType != ModelImporterAnimationType.None) issues.Add("animationType=" + imp.animationType);
        if (imp.generateMeshLods) issues.Add("generateMeshLods=true");
        if (imp.meshCompression != ModelImporterMeshCompression.Off) issues.Add("meshCompression=" + imp.meshCompression);
        if (!imp.importVertexColors) issues.Add("importVertexColors=false");
        if (imp.materialLocation != ModelImporterMaterialLocation.InPrefab) issues.Add("materialLocation=" + imp.materialLocation);

        var renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) issues.Add("no renderers");

        // ---- triangle counts per LOD + material slots (LOD0) ----
        var tris = new int[Math.Max(1, lodCount)];
        int readableMeshes = 0, meshCount = 0;
        var slots = new List<string>();
        var seenSlots = new HashSet<string>();
        foreach (var r in renderers)
        {
            var mf = r.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null) continue;
            meshCount++;
            if (mesh.isReadable) readableMeshes++;
            int k = 0;
            var m = LodToken.Match(r.name);
            if (m.Success) k = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            if (k < tris.Length) tris[k] += mesh.triangles.Length / 3;
            if (k == 0)
            {
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null) { issues.Add("null material slot on " + r.name); continue; }
                    if (seenSlots.Add(mat.name)) slots.Add(mat.name);
                }
            }
        }
        if (readableMeshes > 0) issues.Add("Read/Write on for " + readableMeshes + " meshes");

        // ---- LODGroup (built by Unity's native LOD import from the _LOD names) ----
        var lg = go.GetComponent<LODGroup>();
        string lodText = "none";
        if (lodCount >= 2)
        {
            if (lg == null) issues.Add("no LODGroup");
            else
            {
                var lods = lg.GetLODs();
                if (lods.Length != lodCount) issues.Add("LODGroup levels=" + lods.Length + " expected " + lodCount);
                var parts = new List<string>();
                for (int i = 0; i < lods.Length; i++)
                {
                    int lt = 0;
                    foreach (var rr in lods[i].renderers)
                    {
                        var mf = rr != null ? rr.GetComponent<MeshFilter>() : null;
                        if (mf != null && mf.sharedMesh != null) lt += mf.sharedMesh.triangles.Length / 3;
                    }
                    parts.Add(lods[i].screenRelativeTransitionHeight.ToString("0.###", CultureInfo.InvariantCulture) + ":" + lods[i].renderers.Length + "r/" + lt + "t");
                    if (i < screen.Length && Mathf.Abs(lods[i].screenRelativeTransitionHeight - screen[i]) > 1e-3f)
                        issues.Add("LOD" + i + " height " + lods[i].screenRelativeTransitionHeight.ToString("0.###", CultureInfo.InvariantCulture) + " expected " + screen[i].ToString("0.###", CultureInfo.InvariantCulture));
                }
                lodText = lods.Length + " [" + string.Join(" ", parts) + "] fade=" + lg.fadeMode + " crossFade=" + lg.animateCrossFading;
            }
        }
        else if (lg != null) issues.Add("unexpected LODGroup on single-mesh module");

        // ---- embedded materials: GPU instancing ----
        int instOn = 0, instTotal = 0;
        string shader = "-";
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            var mat = o as Material;
            if (mat == null) continue;
            if (!string.Equals(AssetDatabase.GetAssetPath(mat), path, StringComparison.OrdinalIgnoreCase)) continue; // embedded only
            instTotal++;
            if (shader == "-" && mat.shader != null) shader = mat.shader.name;
            if (!mat.enableInstancing)
            {
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssetIfDirty(mat);
            }
            if (mat.enableInstancing) instOn++;
        }
        if (instTotal == 0) issues.Add("no embedded materials found");
        if (instOn < instTotal) issues.Add("instancing off on " + (instTotal - instOn) + "/" + instTotal + " embedded materials");
        if (slots.Count > instTotal) issues.Add("LOD0 has " + slots.Count + " slots but only " + instTotal + " embedded materials");

        // ---- vehicle checks against CarController.cs expectations ----
        if (asset.StartsWith("V040_SportCar", StringComparison.Ordinal) || string.Equals(asset, "V040_R1", StringComparison.Ordinal))
        {
            int wheels = 0;
            foreach (var r in renderers)
            {
                if (r.name.IndexOf("_LOD0_Wheel_", StringComparison.Ordinal) < 0) continue;
                wheels++;
                if ((r.transform.localRotation.eulerAngles - Vector3.zero).sqrMagnitude > 0.01f) issues.Add(r.name + " pivot rotated");
                if (r.transform.localPosition.y < 0.05f) issues.Add(r.name + " pivot not at wheel centre");
            }
            if (wheels != 4) issues.Add("LOD0 wheel meshes=" + wheels + " expected 4");
            bool paint = slots.Any(s => s.IndexOf("Car_Body", StringComparison.OrdinalIgnoreCase) >= 0);
            bool tail = slots.Any(s =>
            {
                string n = s.ToLowerInvariant();
                return n.Contains("tail") || n.Contains("rearlight") || n.Contains("rear_light") || n.Contains("brake");
            });
            if (!paint) notes.Add("paint slot is not 'Car_Body' (CarController.SetPaint looks for Car_Body; R1 uses R1_Body)");
            if (!tail) issues.Add("no tail-light slot name that CarController.FindTailLight detects");
            notes.Add("wheels=" + wheels + " tailSlot=" + (tail ? "ok" : "missing") + " paint=" + (paint ? "Car_Body" : "manual"));
        }

        // ---- row ----
        string Cell(int i) { return (lodCount >= 2 || i == 0) && i < tris.Length && tris[i] > 0 ? tris[i].ToString(CultureInfo.InvariantCulture) : "-"; }
        int orig;
        row = new[]
        {
            asset,
            originals.TryGetValue(asset, out orig) ? orig.ToString(CultureInfo.InvariantCulture) : "-",
            Cell(0), Cell(1), Cell(2),
            string.Join(", ", slots),
            path
        };

        string status = issues.Count == 0 ? "ok" : "PROBLEM " + string.Join("; ", issues);
        var sb = new StringBuilder();
        sb.Append("CHECK ").Append(asset).Append(": ").Append(status);
        sb.Append(" | readableMeshes=").Append(readableMeshes).Append("/").Append(meshCount);
        sb.Append(" | shader=").Append(shader);
        sb.Append(" | LODGroup=").Append(lodText);
        sb.Append(" | instancing=").Append(instOn).Append("/").Append(instTotal);
        if (notes.Count > 0) sb.Append(" | ").Append(string.Join("; ", notes));
        return sb.ToString();
    }

    private static Dictionary<string, int> LoadOriginalTris()
    {
        var d = new Dictionary<string, int>();
        try
        {
            string file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", BlenderJson));
            if (!File.Exists(file)) return d;
            string txt = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(txt, "\"asset\"\\s*:\\s*\"([^\"]+)\"[^}]*?\"original_tris\"\\s*:\\s*(\\d+)"))
                d[m.Groups[1].Value] = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[V040] could not read " + BlenderJson + ": " + e.Message);
        }
        return d;
    }

    private static string FormatTable(string[] header, List<string[]> rows)
    {
        int cols = header.Length;
        var w = new int[cols];
        for (int c = 0; c < cols; c++) w[c] = header[c].Length;
        foreach (var r in rows)
            for (int c = 0; c < cols; c++) w[c] = Mathf.Max(w[c], (r[c] ?? "").Length);
        var sb = new StringBuilder();
        sb.AppendLine(JoinRow(header, w));
        sb.AppendLine(string.Join("-+-", w.Select(x => new string('-', x))));
        foreach (var r in rows) sb.AppendLine(JoinRow(r, w));
        return sb.ToString();
    }

    private static string JoinRow(string[] cells, int[] w)
    {
        var parts = new string[cells.Length];
        for (int c = 0; c < cells.Length; c++)
        {
            string s = cells[c] ?? "";
            bool numeric = c >= 1 && c <= 4;
            parts[c] = numeric ? s.PadLeft(w[c]) : s.PadRight(w[c]);
        }
        return string.Join(" | ", parts);
    }
}
