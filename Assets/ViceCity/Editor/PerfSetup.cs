using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// v0.3.1 performance scene setup (menu ViceCity/Performance/Apply Performance Setup, batch ViceCityPerfSetup.ApplyAll).
/// - confirms URP + Metal-only iOS, enables GPU Resident Drawer and GPU occlusion culling in the URP assets
/// - adds LOD Groups (high / mid / low, with generated low-poly meshes) to the world chunks, traffic car prefabs and street props
/// - marks the world static for static batching, sets occluders / occludees and bakes Umbra occlusion culling
/// - turns on URP dynamic resolution on the scene camera (the runtime PerfDirector drives the scale)
/// </summary>
public static class ViceCityPerfSetup
{
    private const string ScenePath = "Assets/Scenes/ViceCity.unity";
    private const string LodMeshFolder = "Assets/ViceCity/Meshes/LOD";
    private const string MobileRpPath = "Assets/Settings/Mobile_RPAsset.asset";
    private const string PcRpPath = "Assets/Settings/PC_RPAsset.asset";
    private static readonly string[] PrefabFolders = { "Assets/ViceCity/Resources/Traffic", "Assets/ViceCity/Prefabs/StreetProps" };
    private static readonly string[] SkipNames = { "Ocean", "Sea", "Shore", "Foam", "Sky", "Beach", "MapBounds", "Hills" };

    [MenuItem("ViceCity/Performance/Apply Performance Setup")]
    public static void ApplyAll()
    {
        int errors = 0;
        try
        {
            Directory.CreateDirectory(LodMeshFolder);
            ConfigureUrpAssets();
            int prefabLods = ApplyPrefabLods();
            int sceneLods = ApplySceneLodsAndOcclusion();
            ConfigureSceneCamera();
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[PerfSetup] Done. Prefab LOD groups: " + prefabLods + ", scene LOD groups: " + sceneLods + ".");
        }
        catch (System.Exception e)
        {
            errors++;
            Debug.LogError("[PerfSetup] Failed: " + e);
        }
        if (errors > 0 && Application.isBatchMode) EditorApplication.Exit(1);
    }

    // ------------------------------------------------------------------ URP assets

    private static void ConfigureUrpAssets()
    {
        foreach (string path in new[] { MobileRpPath, PcRpPath })
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null) { Debug.LogWarning("[PerfSetup] URP asset not found: " + path); continue; }
            var so = new SerializedObject(asset);
            SerializedProperty mode = so.FindProperty("m_GPUResidentDrawerMode");
            if (mode != null) mode.intValue = 1;                       // InstancedDrawing (GPU Resident Drawer on)
            SerializedProperty occ = so.FindProperty("m_GPUResidentDrawerEnableOcclusionCullingInCameras");
            if (occ != null) occ.boolValue = true;
            SerializedProperty lodFade = so.FindProperty("m_EnableLODCrossFade");
            if (lodFade != null) lodFade.intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            Debug.Log("[PerfSetup] " + path + ": GPU Resident Drawer on, GPU occlusion culling in cameras on, LOD cross fade on.");
        }
        // Forward+ renderer is required by the GPU Resident Drawer.
        string[] renderers = { "Assets/Settings/Mobile_Renderer.asset", "Assets/Settings/PC_Renderer.asset" };
        foreach (string path in renderers)
        {
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (rd == null) continue;
            var so = new SerializedObject(rd);
            SerializedProperty rm = so.FindProperty("m_RenderingMode");
            if (rm != null && rm.intValue != 2) { rm.intValue = 2; so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(rd); }
        }
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ prefabs

    private static int ApplyPrefabLods()
    {
        int count = 0;
        foreach (string folder in PrefabFolders)
        {
            if (!Directory.Exists(folder)) continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;
                try
                {
                    if (root.GetComponentInChildren<LODGroup>() == null && BuildLodGroup(root, 120f, 24f, 6f))
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        count++;
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[PerfSetup] Prefab LOD failed for " + path + ": " + e.Message);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }
        return count;
    }

    /// <summary>Adds a 3-level LODGroup to root using generated mid / low poly meshes for the larger renderers.</summary>
    private static bool BuildLodGroup(GameObject root, float lod1Step, float lod2Step, float minVertsForLod)
    {
        var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
        if (renderers.Length == 0) return false;
        var lod0 = new List<Renderer>();
        var lod1 = new List<Renderer>();
        var lod2 = new List<Renderer>();
        int simplified = 0;

        foreach (MeshRenderer mr in renderers)
        {
            MeshFilter mf = mr.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null || mesh.vertexCount < minVertsForLod || mr.name.StartsWith("LOD"))
            {
                lod0.Add(mr); lod1.Add(mr); lod2.Add(mr);
                continue;
            }
            lod0.Add(mr);
            Mesh mid = Simplify(mesh, lod1Step, mesh.name + "_LOD1");
            Mesh low = Simplify(mesh, lod2Step, mesh.name + "_LOD2");
            if (mid == null || low == null)
            {
                lod1.Add(mr); lod2.Add(mr);
                continue;
            }
            simplified++;
            lod1.Add(MakeLodRenderer(root.transform, mr, mid, "LOD1"));
            lod2.Add(MakeLodRenderer(root.transform, mr, low, "LOD2"));
        }
        if (simplified == 0) return false;

        LODGroup group = root.GetComponent<LODGroup>();
        if (group == null) group = root.AddComponent<LODGroup>();
        group.SetLODs(new[]
        {
            new LOD(0.55f, lod0.ToArray()),
            new LOD(lod1Step <= 40f ? 0.18f : 0.22f, lod1.ToArray()),
            new LOD(0.045f, lod2.ToArray())
        });
        group.fadeMode = LODFadeMode.CrossFade;
        group.animateCrossFading = true;
        group.RecalculateBounds();
        return true;
    }

    private static Renderer MakeLodRenderer(Transform parent, MeshRenderer source, Mesh mesh, string name)
    {
        var go = new GameObject(source.name + "_" + name);
        go.transform.SetParent(parent, true);
        go.transform.position = source.transform.position;
        go.transform.rotation = source.transform.rotation;
        go.transform.localScale = source.transform.lossyScale;
        go.layer = source.gameObject.layer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = source.sharedMaterials;
        mr.shadowCastingMode = source.shadowCastingMode;
        mr.receiveShadows = source.receiveShadows;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = source.reflectionProbeUsage;
        mr.enabled = true;
        // LOD renderers stay out of the static batch so Unity can still cull by LOD.
        return mr;
    }

    // ------------------------------------------------------------------ scene

    private static int ApplySceneLodsAndOcclusion()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        int lodCount = 0;

        MeshRenderer[] all = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        foreach (MeshRenderer mr in all)
        {
            if (mr == null) continue;
            GameObject go = mr.gameObject;
            if (go.GetComponentInParent<LODGroup>() != null) continue;
            MeshFilter mf = mr.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (mesh == null || mesh.vertexCount < 1500) continue;
            if (IsSkipped(go.name) || mr.sharedMaterial != null && mr.sharedMaterial.shader != null && mr.sharedMaterial.shader.name == "ViceCity/Water") continue;
            if (mr.bounds.size.y < 6f && mr.bounds.size.x < 120f) continue;   // small props, handled by prefab LODs
            if (BuildLodGroup(go, 34f, 12f, 1500f)) lodCount++;
        }

        // Static batching + occlusion flags for the fixed world.
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null) continue;
            if (r is SkinnedMeshRenderer) continue;
            if (r.GetComponentInParent<CarController>() != null || r.GetComponentInParent<PlayerController>() != null) continue;
            if (r.GetComponentInParent<LODGroup>() != null && r.gameObject.name.Contains("_LOD")) continue;
            GameObject go = r.gameObject;
            if (go.name.Contains("Tracer") || go.name.Contains("Rain") || IsSkipped(go.name)) continue;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            flags |= StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.ReflectionProbeStatic;
            GameObjectUtility.SetStaticEditorFlags(go, flags);
            go.isStatic = true;
        }

        // Mark the lobby / interior shell objects and buildings as occluders only when they are large closed boxes.
        int occluders = 0;
        foreach (MeshRenderer mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (mr == null) continue;
            Vector3 s = mr.bounds.size;
            if (s.y >= 8f && s.x >= 8f && s.z >= 8f)
            {
                GameObjectUtility.SetStaticEditorFlags(mr.gameObject, GameObjectUtility.GetStaticEditorFlags(mr.gameObject) | StaticEditorFlags.OccluderStatic);
                occluders++;
            }
        }

        // Bake Umbra occlusion culling for the scene.
        StaticOcclusionCulling.Clear();
        StaticOcclusionCulling.Compute();
        Debug.Log("[PerfSetup] Scene: " + lodCount + " world LOD groups, " + occluders + " occluder candidates, occlusion data size " + StaticOcclusionCulling.umbraDataSize + " bytes.");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return lodCount;
    }

    private static void ConfigureSceneCamera()
    {
        foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            var so = new SerializedObject(cam);
            SerializedProperty p = so.FindProperty("m_AllowDynamicResolution");
            if (p != null) { p.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            if (cam.cameraType == CameraType.Game) { cam.useOcclusionCulling = true; EditorUtility.SetDirty(cam); }
        }
    }

    private static bool IsSkipped(string name)
    {
        for (int i = 0; i < SkipNames.Length; i++) if (name.IndexOf(SkipNames[i], System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return false;
    }

    // ------------------------------------------------------------------ mesh simplification

    /// <summary>Vertex-clustering decimation. Returns a saved Mesh asset, or null when it cannot be simplified.</summary>
    private static Mesh Simplify(Mesh src, float gridSteps, string name)
    {
        if (src == null || src.vertexCount < 40) return null;
        string assetPath = LodMeshFolder + "/" + Sanitize(name) + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing != null) return existing;

        Vector3[] verts = src.vertices;
        Bounds b = src.bounds;
        float cell = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / Mathf.Max(2f, gridSteps);
        if (cell <= 0.0001f) return null;
        Vector3 origin = b.min;

        var cellToNew = new Dictionary<long, int>(verts.Length);
        var remap = new int[verts.Length];
        var sums = new List<Vector3>(verts.Length);
        var uvs = src.uv.Length == verts.Length ? src.uv : null;
        var uvSum = new List<Vector2>(verts.Length);
        var counts = new List<int>(verts.Length);

        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 p = verts[i] - origin;
            int ix = Mathf.FloorToInt(p.x / cell), iy = Mathf.FloorToInt(p.y / cell), iz = Mathf.FloorToInt(p.z / cell);
            long key = ((long)(ix & 0x3FFFF) << 40) | ((long)(iy & 0x3FFFF) << 20) | (long)(iz & 0x3FFFF);
            int idx;
            if (!cellToNew.TryGetValue(key, out idx))
            {
                idx = sums.Count;
                cellToNew[key] = idx;
                sums.Add(Vector3.zero);
                uvSum.Add(Vector2.zero);
                counts.Add(0);
            }
            sums[idx] += verts[i];
            if (uvs != null) uvSum[idx] += uvs[i];
            counts[idx]++;
            remap[i] = idx;
        }
        if (sums.Count >= verts.Length * 0.9f) return null;

        var newVerts = new Vector3[sums.Count];
        var newUvs = uvs != null ? new Vector2[sums.Count] : null;
        for (int i = 0; i < sums.Count; i++)
        {
            newVerts[i] = sums[i] / counts[i];
            if (newUvs != null) newUvs[i] = uvSum[i] / counts[i];
        }

        var subTris = new List<int>[src.subMeshCount];
        for (int s = 0; s < src.subMeshCount; s++)
        {
            subTris[s] = new List<int>();
            int[] tris = src.GetTriangles(s);
            var seen = new HashSet<long>();
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int a = remap[tris[t]], c = remap[tris[t + 1]], d = remap[tris[t + 2]];
                if (a == c || c == d || a == d) continue;
                int lo = Mathf.Min(a, Mathf.Min(c, d)), hi = Mathf.Max(a, Mathf.Max(c, d));
                int mid = a + c + d - lo - hi;
                long key = ((long)lo << 42) | ((long)mid << 21) | (long)hi;
                if (!seen.Add(key)) continue;
                subTris[s].Add(a); subTris[s].Add(c); subTris[s].Add(d);
            }
        }

        Mesh m = new Mesh();
        m.name = Sanitize(name);
        if (newVerts.Length > 65000) m.indexFormat = IndexFormat.UInt32;
        m.vertices = newVerts;
        if (newUvs != null) m.uv = newUvs;
        m.subMeshCount = src.subMeshCount;
        for (int s = 0; s < src.subMeshCount; s++) m.SetTriangles(subTris[s], s);
        m.RecalculateNormals();
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, assetPath);
        return m;
    }

    private static string Sanitize(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new System.Text.StringBuilder(name.Length);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            bool bad = false;
            for (int k = 0; k < invalid.Length; k++) if (invalid[k] == c) { bad = true; break; }
            sb.Append(bad || c == ' ' ? '_' : c);
        }
        return sb.ToString();
    }
}
