using System.Collections.Generic;
using UnityEngine;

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
