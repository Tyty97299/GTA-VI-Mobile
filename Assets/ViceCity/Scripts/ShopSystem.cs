using UnityEngine;

/// <summary>
/// One place for everything enterable: door and shop-spot targeting, the action prompt, the shop
/// and wardrobe menus, buying guns / outfits / general store items, and using the house bed,
/// kitchen and wardrobe. Created after the scene loads by GameplayBootstrap. No per-frame garbage.
/// </summary>
[DisallowMultipleComponent]
public class ShopSystem : MonoBehaviour
{
    public static ShopSystem Instance { get; private set; }

    private enum MenuMode { None, Shop, Wardrobe }

    public struct StoreItem
    {
        public string name, desc;
        public int price, heal;
        public bool fullHeal, lottery;
    }

    // Shared catalog for both general stores.
    public static readonly StoreItem[] StoreItems = BuildStoreItems();
    public const int StoreItemCount = 5;

    private static StoreItem[] BuildStoreItems()
    {
        return new[]
        {
            new StoreItem { name = "SNACK", desc = "Quick bite. Restores 20 health", price = 10, heal = 20 },
            new StoreItem { name = "SODA", desc = "Cold drink. Restores 15 health", price = 8, heal = 15 },
            new StoreItem { name = "HOT DOG", desc = "Hot meal. Restores 35 health", price = 15, heal = 35 },
            new StoreItem { name = "MEDKIT", desc = "Restores all health", price = 45, fullHeal = true },
            new StoreItem { name = "LOTTERY TICKET", desc = "Win $25, $50 or $100", price = 10, lottery = true },
        };
    }

    private static readonly Color SoftWhite = new Color(0.86f, 0.90f, 0.96f, 1f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.24f, 1f);
    private static readonly Color Red = new Color(1f, 0.45f, 0.40f, 1f);
    private static readonly Color Cyan = new Color(0.50f, 0.90f, 1f, 1f);
    private static readonly Color Green = new Color(0.48f, 0.95f, 0.58f, 1f);

    private PlayerController player;
    private PlayerOutfit outfit;
    private ShopMenuUI menu;

    private MenuMode mode = MenuMode.None;
    private EnterableBuilding menuBuilding;
    private BuildingSpot menuSpot;
    private readonly int[] wardrobeIndices = new int[PlayerOutfit.Outfits.Length];

    private readonly ShopMenuUI.RowInfo[] rowBuffer = new ShopMenuUI.RowInfo[ShopMenuUI.MaxRows];
    private int rowCount;

    private BuildingSpot currentSpot;
    private EnterableBuilding currentDoor;
    private string prompt = "";
    private string toast = "";
    private float toastUntil = -1f;

    // ---- read-only state (HUD, touch button, tests)
    public int PurchasesMade { get; private set; }
    public int DoorsOpened { get; private set; }
    public int SpotsUsed { get; private set; }
    public BuildingSpot CurrentSpot => currentSpot;
    public EnterableBuilding CurrentDoor => currentDoor;
    public bool IsMenuOpen => ShopMenuUI.IsOpen;
    public PlayerOutfit Outfit => outfit;
    public Transform PlayerTransform => player != null ? player.transform : null;

    /// <summary>Text for the on-screen prompt: a short toast, or the current door / spot action.</summary>
    public string CurrentPrompt
    {
        get
        {
            if (ShopMenuUI.IsOpen) return "";
            if (Time.time < toastUntil) return toast;
            return prompt;
        }
    }

    /// <summary>Short label for the on-foot touch action button (SHOP, SLEEP, EAT, WEAR, OPEN), or "".</summary>
    public string ActionLabel
    {
        get
        {
            if (ShopMenuUI.IsOpen || player == null || player.InCar) return "";
            if (currentSpot != null) return string.IsNullOrEmpty(currentSpot.shortLabel) ? "USE" : currentSpot.shortLabel;
            if (currentDoor != null) return "OPEN";
            return "";
        }
    }

    private void Awake()
    {
        Instance = this;
        menu = gameObject.AddComponent<ShopMenuUI>();
        ResolvePlayer();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void ResolvePlayer()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player != null && outfit == null)
        {
            outfit = player.GetComponent<PlayerOutfit>();
            if (outfit == null) outfit = player.gameObject.AddComponent<PlayerOutfit>();
            outfit.Init(player);
        }
    }

    private void Update()
    {
        if (player == null) ResolvePlayer();
        if (player == null) { prompt = ""; currentSpot = null; currentDoor = null; return; }

        if (ShopMenuUI.IsOpen)
        {
            if (!GameFlow.Playing) CloseMenu();
            prompt = "";
            currentSpot = null;
            currentDoor = null;
            return;
        }
        if (!GameFlow.Playing)
        {
            prompt = "";
            currentSpot = null;
            currentDoor = null;
            return;
        }

        string newPrompt = "";
        if (!player.InCar)
            newPrompt = FindTarget(player.transform.position, out currentSpot, out currentDoor, out _);
        else
        {
            currentSpot = null;
            currentDoor = null;
        }
        prompt = newPrompt;
    }

    /// <summary>
    /// Picks what the interact button would use right now: the nearest building spot in reach,
    /// or the door of a building the player is standing in front of (outside). Returns the
    /// display prompt, or "" when there is nothing.
    /// </summary>
    private string FindTarget(Vector3 pos, out BuildingSpot spot, out EnterableBuilding door, out string actionLabel)
    {
        spot = null;
        door = null;
        actionLabel = "";

        float bestSpot = float.MaxValue;
        var spots = BuildingSpot.All;
        for (int i = 0; i < spots.Count; i++)
        {
            BuildingSpot s = spots[i];
            if (s == null || s.building == null) continue;
            float d = GameUtil.FlatDist(pos, s.transform.position);
            if (d > s.radius) continue;
            if (Mathf.Abs(pos.y - s.transform.position.y) > 2.2f) continue;
            if (d < bestSpot) { bestSpot = d; spot = s; }
        }
        if (spot != null)
        {
            actionLabel = string.IsNullOrEmpty(spot.shortLabel) ? "USE" : spot.shortLabel;
            return "Press E to " + spot.prompt;
        }

        float bestDoor = float.MaxValue;
        var all = EnterableBuilding.All;
        for (int i = 0; i < all.Count; i++)
        {
            EnterableBuilding b = all[i];
            if (b == null) continue;
            float d = b.DistanceToDoor(pos);
            if (d > b.doorRange) continue;
            if (Mathf.Abs(pos.y - b.DoorPoint.y) > 2.2f) continue;
            if (b.Contains(pos)) continue;          // already inside: walk out through the open door
            if (d < bestDoor) { bestDoor = d; door = b; }
        }
        if (door != null)
        {
            actionLabel = "OPEN";
            return "Press E to " + door.doorPrompt;
        }
        return "";
    }

    /// <summary>E / ENTER / touch action button on foot. Returns true when it used a door or a spot.</summary>
    public bool TryInteract(PlayerController p)
    {
        if (p == null || p.InCar || ShopMenuUI.IsOpen) return false;
        FindTarget(p.transform.position, out BuildingSpot spot, out EnterableBuilding door, out _);
        if (spot != null) return UseSpot(spot);
        if (door != null)
        {
            door.OpenDoor();
            DoorsOpened++;
            ShowToast("The door opens. Walk in.");
            return true;
        }
        return false;
    }

    private void ShowToast(string text)
    {
        toast = text;
        toastUntil = Time.time + 2.2f;
    }

    // ---------------------------------------------------------------- using spots

    /// <summary>Uses a shop counter, bed, kitchen or wardrobe.</summary>
    public bool UseSpot(BuildingSpot spot)
    {
        if (spot == null || spot.building == null || player == null) return false;
        SpotsUsed++;
        if (spot.action == SpotAction.Shop)
        {
            OpenShop(spot.building, spot);
            return true;
        }
        if (spot.action == SpotAction.Wardrobe)
        {
            OpenWardrobe(spot.building);
            return true;
        }
        if (spot.action == SpotAction.Bed)
        {
            if (player.Health >= player.MaxHealth - 0.01f) ShowToast("You are not tired. Health is full.");
            else { player.HealFull(); ShowToast("You slept in bed. Health restored."); }
            return true;
        }
        if (spot.action == SpotAction.Kitchen)
        {
            if (player.Health >= player.MaxHealth - 0.01f) ShowToast("You are not hungry. Health is full.");
            else { player.Heal(40f); ShowToast("You ate a snack. +40 health."); }
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- menu open / close

    private void OpenShop(EnterableBuilding building, BuildingSpot spot)
    {
        ResolvePlayer();
        mode = MenuMode.Shop;
        menuBuilding = building;
        menuSpot = spot;
        string title;
        Color accent;
        string status;
        switch (building.kind)
        {
            case BuildingKind.GunStore:
                title = building.displayName + "  -  GUN STORE";
                accent = new Color(1f, 0.44f, 0.30f);
                status = "The PISTOL is yours. Buy better guns with cash.";
                break;
            case BuildingKind.ClothingStore:
                title = building.displayName + "  -  CLOTHING STORE";
                accent = new Color(1f, 0.45f, 0.72f);
                status = "Tap an outfit to buy it and wear it now.";
                break;
            case BuildingKind.GeneralStore:
                title = building.displayName + "  -  GENERAL STORE";
                accent = new Color(0.36f, 0.95f, 0.62f);
                status = "Tap an item to buy it.";
                break;
            default:
                title = building.displayName;
                accent = Cyan;
                status = "";
                break;
        }
        menu.Open(title, accent);
        menu.SetStatus(status, SoftWhite);
        RefreshMenu();
    }

    private void OpenWardrobe(EnterableBuilding building)
    {
        ResolvePlayer();
        mode = MenuMode.Wardrobe;
        menuBuilding = building;
        menuSpot = null;
        menu.Open(building.displayName + "  -  WARDROBE", Cyan);
        menu.SetStatus("Tap an outfit you own to wear it. New outfits are sold at the clothing store.", SoftWhite);
        RefreshMenu();
    }

    public void CloseMenu()
    {
        menu.Close();
    }

    /// <summary>Called by the menu after it closes.</summary>
    public void OnMenuClosed()
    {
        mode = MenuMode.None;
        menuBuilding = null;
        menuSpot = null;
    }

    // ---------------------------------------------------------------- menu rows

    private void RefreshMenu()
    {
        if (menu == null) return;
        rowCount = 0;
        if (mode == MenuMode.Shop && menuBuilding != null)
        {
            switch (menuBuilding.kind)
            {
                case BuildingKind.GunStore: BuildGunRows(); break;
                case BuildingKind.ClothingStore: BuildClothingRows(); break;
                case BuildingKind.GeneralStore: BuildStoreRows(); break;
                default: CloseMenu(); return;
            }
        }
        else if (mode == MenuMode.Wardrobe)
        {
            BuildWardrobeRows();
        }
        menu.SetRows(rowBuffer, rowCount);
        menu.SetCash(MoneySystem.Instance != null ? MoneySystem.Instance.Cash : 0);
    }

    private void BuildGunRows()
    {
        WeaponSystem ws = WeaponSystem.Instance;
        int n = Mathf.Min(WeaponSystem.WeaponCount, ShopMenuUI.MaxRows);
        for (int i = 0; i < n; i++)
        {
            bool owned = ws != null && ws.IsOwned(i);
            int price = WeaponSystem.WeaponPrice(i);
            var r = new ShopMenuUI.RowInfo
            {
                name = WeaponSystem.WeaponName(i),
                desc = WeaponSystem.WeaponDesc(i),
                clickable = true
            };
            if (owned && ws.CurrentWeaponIndex == i) { r.state = 2; r.right = "EQUIPPED"; r.clickable = false; }
            else if (owned) { r.state = 2; r.right = "TAP TO EQUIP"; }
            else if (MoneySystem.Instance != null && MoneySystem.Instance.CanAfford(price)) { r.state = 0; r.right = "$" + price; }
            else { r.state = 1; r.right = "$" + price; }
            rowBuffer[rowCount++] = r;
        }
    }

    private void BuildClothingRows()
    {
        var defs = PlayerOutfit.Outfits;
        int n = Mathf.Min(defs.Length, ShopMenuUI.MaxRows);
        for (int i = 0; i < n; i++)
        {
            PlayerOutfit.OutfitDef d = defs[i];
            bool owned = outfit != null && outfit.IsOwned(i);
            bool wearing = owned && outfit != null && outfit.Current == i;
            var r = new ShopMenuUI.RowInfo
            {
                name = d.name,
                desc = d.desc,
                clickable = true
            };
            if (wearing) { r.state = 2; r.right = "WEARING"; r.clickable = false; }
            else if (owned) { r.state = 2; r.right = "TAP TO WEAR"; }
            else if (MoneySystem.Instance != null && MoneySystem.Instance.CanAfford(d.price)) { r.state = 0; r.right = "$" + d.price; }
            else { r.state = 1; r.right = "$" + d.price; }
            rowBuffer[rowCount++] = r;
        }
    }

    private void BuildWardrobeRows()
    {
        var defs = PlayerOutfit.Outfits;
        int n = Mathf.Min(defs.Length, ShopMenuUI.MaxRows);
        for (int i = 0; i < n; i++)
        {
            if (outfit == null || !outfit.IsOwned(i)) continue;
            PlayerOutfit.OutfitDef d = defs[i];
            bool wearing = outfit.Current == i;
            wardrobeIndices[rowCount] = i;
            rowBuffer[rowCount] = new ShopMenuUI.RowInfo
            {
                name = d.name,
                desc = d.desc,
                right = wearing ? "WEARING" : "TAP TO WEAR",
                state = 2,
                clickable = !wearing
            };
            rowCount++;
        }
    }

    private void BuildStoreRows()
    {
        int n = Mathf.Min(StoreItemCount, ShopMenuUI.MaxRows);
        bool fullHealth = player != null && player.Health >= player.MaxHealth - 0.01f;
        for (int i = 0; i < n; i++)
        {
            StoreItem it = StoreItems[i];
            var r = new ShopMenuUI.RowInfo
            {
                name = it.name,
                desc = it.desc,
                right = "$" + it.price,
                clickable = true
            };
            if (!it.lottery && fullHealth) { r.state = 3; r.right = "HEALTH FULL"; r.clickable = false; }
            else if (MoneySystem.Instance != null && MoneySystem.Instance.CanAfford(it.price)) r.state = 0;
            else r.state = 1;
            rowBuffer[rowCount++] = r;
        }
    }

    // ---------------------------------------------------------------- row clicks

    /// <summary>Called by the menu when a row is tapped or picked with keys 1-6.</summary>
    public void OnRowClicked(int index)
    {
        if (index < 0 || index >= rowCount || !menuBuildingSafe()) return;
        ShopMenuUI.RowInfo row = rowBuffer[index];
        if (!row.clickable) return;

        if (mode == MenuMode.Wardrobe)
        {
            if (outfit != null && outfit.Wear(wardrobeIndices[index]))
            {
                menu.SetStatus("Now wearing " + PlayerOutfit.Outfits[wardrobeIndices[index]].name + ".", Cyan);
                SpotsUsed++;
                RefreshMenu();
            }
            return;
        }

        switch (menuBuilding.kind)
        {
            case BuildingKind.GunStore: ClickGun(index); break;
            case BuildingKind.ClothingStore: ClickClothing(index); break;
            case BuildingKind.GeneralStore: ClickStore(index); break;
        }
    }

    private bool menuBuildingSafe()
    {
        return menu != null && mode != MenuMode.None && menuBuilding != null;
    }

    private void ClickGun(int index)
    {
        WeaponSystem ws = WeaponSystem.Instance;
        if (ws == null) return;
        string wname = WeaponSystem.WeaponName(index);
        if (ws.IsOwned(index))
        {
            if (ws.SwitchTo(index))
            {
                menu.SetStatus("Equipped " + wname + ".", Cyan);
                SpotsUsed++;
                RefreshMenu();
            }
            return;
        }
        int price = WeaponSystem.WeaponPrice(index);
        if (MoneySystem.Instance == null || !MoneySystem.Instance.Spend(price, wname))
        {
            menu.SetStatus("Not enough cash for the " + wname + " ($" + price + ").", Red);
            RefreshMenu();
            return;
        }
        ws.OwnWeapon(index);
        PurchasesMade++;
        menu.SetStatus("Bought the " + wname + " for $" + price + ". It is equipped - press FIRE to shoot.", Gold);
        RefreshMenu();
    }

    private void ClickClothing(int index)
    {
        if (outfit == null) { ResolvePlayer(); if (outfit == null) return; }
        PlayerOutfit.OutfitDef d = PlayerOutfit.Outfits[index];
        if (outfit.IsOwned(index))
        {
            if (outfit.Wear(index))
            {
                menu.SetStatus("Now wearing " + d.name + ".", Cyan);
                SpotsUsed++;
                RefreshMenu();
            }
            return;
        }
        if (MoneySystem.Instance == null || !MoneySystem.Instance.CanAfford(d.price))
        {
            menu.SetStatus("Not enough cash for the " + d.name + " ($" + d.price + ").", Red);
            RefreshMenu();
            return;
        }
        if (outfit.Buy(index))
        {
            PurchasesMade++;
            menu.SetStatus("Bought " + d.name + " for $" + d.price + " - now wearing it.", Gold);
        }
        RefreshMenu();
    }

    private void ClickStore(int index)
    {
        StoreItem it = StoreItems[index];
        if (MoneySystem.Instance == null) return;
        if (!it.lottery && player != null && player.Health >= player.MaxHealth - 0.01f)
        {
            menu.SetStatus("Health is already full.", SoftWhite);
            RefreshMenu();
            return;
        }
        if (!MoneySystem.Instance.Spend(it.price, it.name))
        {
            menu.SetStatus("Not enough cash for a " + it.name + " ($" + it.price + ").", Red);
            RefreshMenu();
            return;
        }
        PurchasesMade++;
        if (it.lottery)
        {
            float roll = Random.value;
            int prize = roll < 0.55f ? 0 : (roll < 0.80f ? 25 : (roll < 0.95f ? 50 : 100));
            if (prize > 0)
            {
                MoneySystem.Instance.Add(prize, "Lottery win");
                menu.SetStatus("LOTTERY TICKET: WIN $" + prize + "!", Gold);
            }
            else
            {
                menu.SetStatus("LOTTERY TICKET: no win this time.", SoftWhite);
            }
        }
        else if (it.fullHeal)
        {
            if (player != null) player.HealFull();
            menu.SetStatus("Used the MEDKIT. Health restored to full.", Green);
        }
        else
        {
            float before = player != null ? player.Health : 0f;
            if (player != null) player.Heal(it.heal);
            float gained = player != null ? player.Health - before : 0f;
            menu.SetStatus("Bought " + it.name + " for $" + it.price + ". Health +" + Mathf.RoundToInt(gained) + ".", Green);
        }
        RefreshMenu();
    }

    /// <summary>Test helper: forget purchases? Only clears the live counters; saves are untouched.</summary>
    public void ResetCounters()
    {
        PurchasesMade = 0;
        DoorsOpened = 0;
        SpotsUsed = 0;
        toastUntil = -1f;
    }
}
