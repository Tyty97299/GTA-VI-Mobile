using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's clothing. Each outfit recolours the jacket, shirt, pants and shoes on the player
/// model (runtime copies of the player materials, so the shared assets never change). Owned
/// outfits and the current outfit are saved in PlayerPrefs.
/// </summary>
[DisallowMultipleComponent]
public class PlayerOutfit : MonoBehaviour
{
    public const string CurrentKey = "gtavi.outfit.current";
    public const string OwnedKey = "gtavi.outfit.owned";

    public class OutfitDef
    {
        public string name;
        public string desc;
        public int price;
        public Color jacket, shirt, pants, shoes;   // sRGB colours (UI swatches)
    }

    private static Color C(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }

    public static readonly OutfitDef[] Outfits =
    {
        new OutfitDef { name = "TEAL JACKET", desc = "Classic Vice look", price = 0,
            jacket = C(32, 184, 178), shirt = C(250, 246, 236), pants = C(28, 42, 66), shoes = C(245, 245, 240) },
        new OutfitDef { name = "CORAL BLAZER", desc = "Sunset party style", price = 120,
            jacket = C(232, 96, 72), shirt = C(250, 238, 214), pants = C(34, 36, 46), shoes = C(245, 245, 240) },
        new OutfitDef { name = "MIDNIGHT SUIT", desc = "Sharp and dark", price = 160,
            jacket = C(30, 38, 76), shirt = C(236, 240, 248), pants = C(16, 18, 26), shoes = C(18, 18, 22) },
        new OutfitDef { name = "NEON TRACKSUIT", desc = "Loud, fast and bright", price = 200,
            jacket = C(238, 72, 156), shirt = C(250, 224, 96), pants = C(88, 62, 168), shoes = C(245, 245, 240) },
        new OutfitDef { name = "GOLD VIP", desc = "For the big spenders", price = 350,
            jacket = C(238, 190, 64), shirt = C(250, 248, 240), pants = C(64, 42, 26), shoes = C(240, 228, 196) },
        new OutfitDef { name = "WHITE LINEN", desc = "Clean beach style", price = 140,
            jacket = C(242, 236, 222), shirt = C(236, 132, 92), pants = C(196, 178, 152), shoes = C(120, 76, 44) },
    };

    public int Current { get; private set; }
    public int OwnedCount { get; private set; }
    public int ChangesApplied { get; private set; }

    private readonly bool[] owned = new bool[Outfits.Length];
    private readonly List<Material> runtimeMats = new List<Material>();
    private readonly List<string> runtimeNames = new List<string>();
    private PlayerController player;

    public bool IsOwned(int index)
    {
        return index >= 0 && index < owned.Length && owned[index];
    }

    /// <summary>Creates the per-player material copies, loads saved outfits and applies the current one.</summary>
    public void Init(PlayerController p)
    {
        player = p;
        if (player == null || player.model == null) return;
        BuildRuntimeMaterials();
        Load();
        Apply(Current);
    }

    private void BuildRuntimeMaterials()
    {
        runtimeMats.Clear();
        runtimeNames.Clear();
        Renderer[] renderers = player.model.GetComponentsInChildren<Renderer>(true);
        for (int r = 0; r < renderers.Length; r++)
        {
            Material[] mats = renderers[r].sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || !m.name.StartsWith("MI_Player_")) continue;
                Material copy = FindRuntimeMaterial(m.name);
                if (copy == null)
                {
                    copy = new Material(m);
                    copy.name = "RT_" + m.name;
                    runtimeNames.Add(m.name);
                    runtimeMats.Add(copy);
                }
                mats[i] = copy;
                changed = true;
            }
            if (changed) renderers[r].sharedMaterials = mats;
        }
    }

    private Material FindRuntimeMaterial(string originalName)
    {
        for (int i = 0; i < runtimeNames.Count; i++)
            if (runtimeNames[i] == originalName) return runtimeMats[i];
        return null;
    }

    private void Load()
    {
        int mask = PlayerPrefs.GetInt(OwnedKey, 1);
        OwnedCount = 0;
        for (int i = 0; i < owned.Length; i++)
        {
            owned[i] = ((mask >> i) & 1) == 1 || i == 0;
            if (owned[i]) OwnedCount++;
        }
        Current = Mathf.Clamp(PlayerPrefs.GetInt(CurrentKey, 0), 0, Outfits.Length - 1);
        if (!owned[Current]) Current = 0;
    }

    private void SaveOwned()
    {
        int mask = 0;
        for (int i = 0; i < owned.Length; i++)
            if (owned[i]) mask |= 1 << i;
        PlayerPrefs.SetInt(OwnedKey, mask);
    }

    /// <summary>Recolours the player model for the outfit at index.</summary>
    public void Apply(int index)
    {
        index = Mathf.Clamp(index, 0, Outfits.Length - 1);
        Current = index;
        OutfitDef d = Outfits[index];
        SetMat("MI_Player_Jacket", d.jacket);
        SetMat("MI_Player_Shirt", d.shirt);
        SetMat("MI_Player_Pants", d.pants);
        SetMat("MI_Player_Shoes", d.shoes);
        PlayerPrefs.SetInt(CurrentKey, index);
        ChangesApplied++;
    }

    private void SetMat(string originalName, Color srgb)
    {
        Material m = FindRuntimeMaterial(originalName);
        if (m == null) return;
        Color linear = srgb.linear;
        linear.a = 1f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", linear);
        if (m.HasProperty("_Color")) m.SetColor("_Color", linear);
    }

    /// <summary>Buys an outfit with the money system, then wears it. Returns false when not enough cash.</summary>
    public bool Buy(int index)
    {
        if (index < 0 || index >= Outfits.Length) return false;
        if (owned[index]) return true;
        int price = Outfits[index].price;
        if (price > 0 && (MoneySystem.Instance == null || !MoneySystem.Instance.Spend(price, "Outfit"))) return false;
        owned[index] = true;
        OwnedCount++;
        SaveOwned();
        Apply(index);
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>Wears an outfit the player already owns.</summary>
    public bool Wear(int index)
    {
        if (index < 0 || index >= Outfits.Length || !owned[index]) return false;
        Apply(index);
        PlayerPrefs.Save();
        return true;
    }

    /// <summary>Test helper: forget every bought outfit and wear the default one.</summary>
    public void ResetOutfits()
    {
        for (int i = 0; i < owned.Length; i++) owned[i] = i == 0;
        OwnedCount = 1;
        SaveOwned();
        Apply(0);
        PlayerPrefs.Save();
    }

    // ---------------------------------------------------------------- v0.3.0 save support

    /// <summary>Bit mask of the owned outfits (bit 0 = default outfit).</summary>
    public int OwnedMask
    {
        get
        {
            int mask = 0;
            for (int i = 0; i < owned.Length; i++) if (owned[i]) mask |= 1 << i;
            return mask;
        }
    }

    /// <summary>Applies a saved outfit mask and current outfit, then saves them to PlayerPrefs.</summary>
    public void ApplyMask(int mask, int currentIndex)
    {
        OwnedCount = 0;
        for (int i = 0; i < owned.Length; i++)
        {
            owned[i] = i == 0 || ((mask >> i) & 1) == 1;
            if (owned[i]) OwnedCount++;
        }
        int cur = Mathf.Clamp(currentIndex, 0, Outfits.Length - 1);
        if (!owned[cur]) cur = 0;
        SaveOwned();
        Apply(cur);
        PlayerPrefs.Save();
    }
}
