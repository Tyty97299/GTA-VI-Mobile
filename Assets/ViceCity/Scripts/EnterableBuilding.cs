using System.Collections.Generic;
using UnityEngine;

public enum BuildingKind
{
    GunStore,
    ClothingStore,
    GeneralStore,
    House
}

public enum SpotAction
{
    Shop,
    Bed,
    Kitchen,
    Wardrobe
}

/// <summary>
/// A real building on the map with a swing door and a walk-in interior. The door is a hinge child
/// with a collider; OpenDoor() swings it inward. Walking through the doorway needs no scene load:
/// the interior is built inside the same footprint. The door closes again when the player walks
/// away. The interior point light is switched off when the player is far, to keep the frame rate up.
/// </summary>
[DisallowMultipleComponent]
public class EnterableBuilding : MonoBehaviour
{
    public static readonly List<EnterableBuilding> All = new List<EnterableBuilding>(8);

    public string buildingId = "building";
    public string displayName = "SHOP";
    public BuildingKind kind = BuildingKind.GeneralStore;
    public string doorPrompt = "enter the shop";

    [Header("Door")]
    public Transform doorHinge;
    public Transform doorCenter;
    public float doorOpenAngle = 100f;
    public float doorRange = 2.9f;
    public float openSpeed = 420f;

    [Header("Interior bounds (local)")]
    public float halfWidth = 6.7f;
    public float halfDepth = 5.7f;
    public float ceilHeight = 3.2f;

    [Header("Interior light")]
    public Light interiorLight;
    public float lightRange = 30f;

    public bool IsOpen { get; private set; }
    public Vector3 DoorPoint => doorCenter != null ? doorCenter.position : transform.position;

    private float openAngleNow;
    private float openedAt = -100f;
    private Transform playerTransform;

    private void Awake()
    {
        if (doorHinge != null)
        {
            openAngleNow = 0f;
            doorHinge.localRotation = Quaternion.identity;
        }
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    /// <summary>True when worldPos is inside the walkable interior (with a little doorway slack).</summary>
    public bool Contains(Vector3 worldPos)
    {
        Vector3 p = transform.InverseTransformPoint(worldPos);
        return Mathf.Abs(p.x) <= halfWidth
            && p.z >= -halfDepth
            && p.z <= halfDepth + 0.45f
            && p.y > -0.6f
            && p.y < ceilHeight + 0.8f;
    }

    public float DistanceToDoor(Vector3 worldPos)
    {
        Vector3 d = DoorPoint - worldPos;
        d.y = 0f;
        return d.magnitude;
    }

    public void OpenDoor()
    {
        if (IsOpen && Time.time - openedAt < 0.15f) return;
        IsOpen = true;
        openedAt = Time.time;
    }

    public void CloseDoor()
    {
        IsOpen = false;
    }

    private void Update()
    {
        if (doorHinge == null) return;

        if (playerTransform == null && ShopSystem.Instance != null)
            playerTransform = ShopSystem.Instance.PlayerTransform;

        Vector3 pp = playerTransform != null ? playerTransform.position : transform.position + transform.forward * 100f;
        float dist = DistanceToDoor(pp);
        bool inside = Contains(pp);

        if (IsOpen && !inside && dist > doorRange + 0.5f && Time.time - openedAt > 1.0f)
            IsOpen = false;

        float target = IsOpen ? doorOpenAngle : 0f;
        if (!Mathf.Approximately(openAngleNow, target))
        {
            openAngleNow = Mathf.MoveTowards(openAngleNow, target, openSpeed * Time.deltaTime);
            doorHinge.localRotation = Quaternion.Euler(0f, openAngleNow, 0f);
        }

        if (interiorLight != null)
        {
            bool near = inside || dist < lightRange;
            if (interiorLight.enabled != near) interiorLight.enabled = near;
        }
    }
}

/// <summary>An interaction point inside a building (shop counter, bed, kitchen, wardrobe).</summary>
[DisallowMultipleComponent]
public class BuildingSpot : MonoBehaviour
{
    public static readonly List<BuildingSpot> All = new List<BuildingSpot>(12);

    public EnterableBuilding building;
    public SpotAction action = SpotAction.Shop;
    public string shortLabel = "SHOP";
    public string prompt = "";
    public float radius = 2.4f;

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }
}
