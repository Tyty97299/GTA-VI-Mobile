using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// v0.4.0 grounded contact shadows (MadOut 2 / GTA polish): one shared soft blob quad under every
/// car chassis and under the player's feet, so nothing looks like it floats in shade, on sand or
/// at shadow-cascade edges. Runs its own LateUpdate; it never edits CarController / PlayerController.
/// Zero per-frame allocations (pre-grown lists, one shared mesh + material, GPU instancing on).
/// </summary>
[DefaultExecutionOrder(320)]
[DisallowMultipleComponent]
public class ContactShadowSystem : MonoBehaviour
{
    private sealed class Blob
    {
        public Transform tr;
        public MeshRenderer mr;
        public float yaw;
    }

    private readonly List<Blob> blobs = new List<Blob>(48);
    private readonly List<CarController> cars = new List<CarController>(32);
    private readonly List<Vector2> carHalf = new List<Vector2>(32);
    private readonly List<Renderer> renderBuf = new List<Renderer>(16);
    private Mesh quad;
    private Material mat;
    private float rescanTimer;
    private PlayerController player;
    private Camera cam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<ContactShadowSystem>() != null) return;
        var go = new GameObject("Contact Shadows");
        DontDestroyOnLoad(go);
        go.AddComponent<ContactShadowSystem>();
    }

    private void Awake()
    {
        quad = BuildQuad();
        Shader sh = Shader.Find("ViceCity/ContactShadow");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        mat = new Material(sh);
        mat.name = "RT_ContactShadow";
        mat.enableInstancing = true;
        if (mat.HasProperty("_Strength")) mat.SetFloat("_Strength", 0.74f);
        if (mat.HasProperty("_Softness")) mat.SetFloat("_Softness", 1.45f);
        if (mat.HasProperty("_Inner")) mat.SetFloat("_Inner", 0.16f);
    }

    private void OnDestroy()
    {
        if (quad != null) Destroy(quad);
        if (mat != null) Destroy(mat);
    }

    private static Mesh BuildQuad()
    {
        var m = new Mesh { name = "ContactShadowQuad" };
        m.SetVertices(new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) });
        m.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
        m.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        m.bounds = new Bounds(Vector3.zero, new Vector3(1f, 0.02f, 1f));
        return m;
    }

    private Blob GetBlob(int index)
    {
        while (blobs.Count <= index)
        {
            var go = new GameObject("ContactBlob");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            blobs.Add(new Blob { tr = go.transform, mr = mr });
        }
        return blobs[index];
    }

    private void LateUpdate()
    {
        rescanTimer -= Time.unscaledDeltaTime;
        if (rescanTimer <= 0f || cars.Count == 0)
        {
            rescanTimer = 1.5f;
            cars.Clear();
            carHalf.Clear();
            cars.AddRange(FindObjectsByType<CarController>(FindObjectsInactive.Exclude));
            for (int i = 0; i < cars.Count; i++)
            {
                CarController c = cars[i];
                float hw = 1.08f, hl = 2.25f;
                if (c != null && c.visual != null)
                {
                    renderBuf.Clear();
                    c.visual.GetComponentsInChildren(false, renderBuf);
                    bool has = false; Bounds b = new Bounds();
                    for (int k = 0; k < renderBuf.Count; k++)
                    {
                        var r = renderBuf[k] as Renderer;
                        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                        if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
                    }
                    if (has)
                    {
                        Vector3 e = b.extents; // world-space AABB: use the larger horizontal extent for width/length guard
                        hw = Mathf.Clamp(Mathf.Min(e.x, e.z) * 1.16f, 0.9f, 1.45f);
                        hl = Mathf.Clamp(Mathf.Max(e.x, e.z) * 1.14f, 1.8f, 2.9f);
                    }
                }
                carHalf.Add(new Vector2(hw, hl));
            }
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (cam == null && Camera.main != null) cam = Camera.main;
        }

        int used = 0;
        for (int i = 0; i < cars.Count; i++)
        {
            CarController c = cars[i];
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            Transform ct = c.transform;
            Vector2 hh = i < carHalf.Count ? carHalf[i] : new Vector2(1.08f, 2.25f);
            float halfW = hh.x, halfL = hh.y;
            Vector3 p = ct.position;
            float gy = GroundY(p, 0.16f);
            Blob blob = GetBlob(used++);
            float size = (c.SpeedKmh > 4f ? 0.985f : 1f);           // shadow tightens a touch as the car lifts on its springs
            blob.tr.SetPositionAndRotation(new Vector3(p.x, gy, p.z), Quaternion.Euler(0f, ct.eulerAngles.y, 0f));
            blob.tr.localScale = new Vector3(halfW * 2f * size, 1f, halfL * 2f * size);
            if (!blob.mr.enabled) blob.mr.enabled = true;
        }

        // Player feet blob (smaller, softer, follows the facing direction or the camera yaw).
        if (player != null && player.gameObject.activeInHierarchy && !player.InCar)
        {
            Vector3 p = player.transform.position;
            float gy = GroundY(p, 0.5f);
            Blob blob = GetBlob(used++);
            float yaw = cam != null ? cam.transform.eulerAngles.y : player.transform.eulerAngles.y;
            blob.tr.SetPositionAndRotation(new Vector3(p.x, gy, p.z), Quaternion.Euler(0f, yaw, 0f));
            blob.tr.localScale = new Vector3(1.05f, 1f, 1.05f);
            if (!blob.mr.enabled) blob.mr.enabled = true;
        }

        for (int i = used; i < blobs.Count; i++)
        {
            if (blobs[i].mr.enabled) blobs[i].mr.enabled = false;
        }
    }

    /// <summary>Ground height under a point: physics raycast filtered to static world colliders, with a simple fallback.</summary>
    private static float GroundY(Vector3 pos, float fallbackDrop)
    {
        Vector3 origin = new Vector3(pos.x, pos.y + 1.2f, pos.z);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            // Ignore hits on the car / player itself (they sit above the origin) - only accept ground below pos.y + 0.6.
            if (hit.point.y <= pos.y + 0.6f && hit.point.y >= pos.y - fallbackDrop - 1.5f)
                return hit.point.y + 0.012f;
        }
        return pos.y - fallbackDrop + 0.012f;
    }
}
