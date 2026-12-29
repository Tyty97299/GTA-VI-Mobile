using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// v0.3.0 collectibles and pickups: 24 spinning VICE TOKENS hidden along the sidewalks (each pays
/// $50, all 24 pay a $2500 bonus) plus health, armor and cash pickups that come back after a
/// short delay. Token progress is saved in save.json.
/// </summary>
[DisallowMultipleComponent]
public class PickupSystem : MonoBehaviour
{
    public static PickupSystem Instance { get; private set; }
    public const int TokenTotal = 24;
    public const int TokenCash = 50;
    public const int AllTokensBonus = 2500;

    private enum Kind { Token, Health, Armor, Cash }

    private class Item
    {
        public Kind kind;
        public Vector3 pos;
        public Transform visual;
        public float baseY;
        public float respawnAt;
        public bool available;
        public float phase;
        public Vector3 spinAxis = Vector3.up;
    }

    private static readonly Vector3[] TokenSpots =
    {
        new Vector3(13.6f, 0.18f, -330f), new Vector3(13.6f, 0.18f, -250f), new Vector3(13.6f, 0.18f, -180f), new Vector3(13.6f, 0.18f, -130f),
        new Vector3(12.9f, 0.18f, -55f), new Vector3(13.6f, 0.18f, 0f), new Vector3(13.6f, 0.18f, 60f), new Vector3(13.6f, 0.18f, 130f),
        new Vector3(13.6f, 0.18f, 200f), new Vector3(13.6f, 0.18f, 280f), new Vector3(13.6f, 0.18f, 360f), new Vector3(13.6f, 0.18f, 440f),
        new Vector3(-13.4f, 0.18f, -300f), new Vector3(-13.4f, 0.18f, -210f), new Vector3(-13.4f, 0.18f, -150f), new Vector3(-13.4f, 0.18f, -60f),
        new Vector3(-13.4f, 0.18f, 10f), new Vector3(-13.4f, 0.18f, 80f), new Vector3(-13.4f, 0.18f, 150f), new Vector3(-13.4f, 0.18f, 220f),
        new Vector3(-13.4f, 0.18f, 300f), new Vector3(-13.4f, 0.18f, 380f), new Vector3(-13.4f, 0.18f, 460f), new Vector3(-110f, 0.18f, 614.6f),
    };

    private static readonly Vector3[] HealthSpots =
    {
        new Vector3(12.8f, 0.18f, -52f), new Vector3(13.4f, 0.18f, 52f), new Vector3(-13.4f, 0.18f, -30f),
        new Vector3(-13.4f, 0.18f, 120f), new Vector3(-112f, 0.18f, 614.6f), new Vector3(-290.5f, 0.18f, 205f),
    };

    private static readonly Vector3[] ArmorSpots =
    {
        new Vector3(12.8f, 0.18f, -128f), new Vector3(-13.4f, 0.18f, 60f), new Vector3(-100f, 0.18f, 637.4f), new Vector3(-290f, 0.18f, 60f),
    };

    private static readonly Vector3[] CashSpots =
    {
        new Vector3(13.4f, 0.18f, -150f), new Vector3(-13.4f, 0.18f, -110f), new Vector3(13.4f, 0.18f, 250f),
        new Vector3(-13.4f, 0.18f, 320f), new Vector3(-96f, 0.18f, 614.6f),
    };

    private const float PickupRadius = 1.55f;
    private const float PickupRespawn = 50f;

    private readonly bool[] tokensTaken = new bool[TokenTotal];
    private readonly System.Collections.Generic.List<Item> items = new System.Collections.Generic.List<Item>(48);
    private PlayerController player;
    private int tokenCount;
    private bool built;
    private Material tokenMat, tokenRimMat, healthMat, healthCrossMat, armorMat, cashMat;

    public int TokenCount => tokenCount;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerController>();
        EnsureBuilt();
    }

    private static Material Glow(Color c, float emission)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        var m = new Material(sh);
        Color dark = c * 0.35f; dark.a = 1f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", dark);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.4f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.65f);
        if (m.HasProperty("_EmissionColor")) { m.SetColor("_EmissionColor", c * emission); m.EnableKeyword("_EMISSION"); }
        return m;
    }

    private void EnsureBuilt()
    {
        if (built) return;
        built = true;
        Color gold = new Color(1f, 0.80f, 0.25f);
        Color pink = new Color(1f, 0.36f, 0.70f);
        tokenMat = Glow(gold, 1.5f);
        tokenRimMat = Glow(pink, 1.7f);
        healthMat = Glow(new Color(0.28f, 0.95f, 0.5f), 1.2f);
        healthCrossMat = Glow(new Color(0.95f, 1f, 0.96f), 1.1f);
        armorMat = Glow(new Color(0.32f, 0.72f, 1f), 1.3f);
        cashMat = Glow(new Color(0.42f, 0.96f, 0.55f), 1.1f);

        for (int i = 0; i < TokenTotal; i++) AddItem(Kind.Token, TokenSpots[i], i);
        for (int i = 0; i < HealthSpots.Length; i++) AddItem(Kind.Health, HealthSpots[i], i);
        for (int i = 0; i < ArmorSpots.Length; i++) AddItem(Kind.Armor, ArmorSpots[i], i);
        for (int i = 0; i < CashSpots.Length; i++) AddItem(Kind.Cash, CashSpots[i], i);
        ApplyTokenVisibility();
    }

    private void AddItem(Kind kind, Vector3 spot, int index)
    {
        float y = GameUtil.GroundY(spot.x, spot.z, spot.y, 2.5f, 7f);
        var it = new Item { kind = kind, pos = new Vector3(spot.x, y, spot.z), available = true, phase = index * 1.7f };
        Transform root = new GameObject(kind + "_" + index).transform;
        root.SetParent(transform, false);
        it.visual = root;

        if (kind == Kind.Token)
        {
            it.baseY = 1.05f;
            root.position = new Vector3(spot.x, y + it.baseY, spot.z);
            // A chunky coin standing on edge, with a bright rim and a small gem on top.
            AddPrim(root, PrimitiveType.Cylinder, "Coin", Vector3.zero, new Vector3(0.62f, 0.055f, 0.62f), Quaternion.Euler(90f, 0f, 0f), tokenMat);
            AddPrim(root, PrimitiveType.Cylinder, "Rim", Vector3.zero, new Vector3(0.74f, 0.025f, 0.74f), Quaternion.Euler(90f, 0f, 0f), tokenRimMat);
            AddPrim(root, PrimitiveType.Cylinder, "Core", Vector3.zero, new Vector3(0.30f, 0.075f, 0.30f), Quaternion.Euler(90f, 0f, 0f), tokenRimMat);
            it.spinAxis = Vector3.up;
        }
        else if (kind == Kind.Health)
        {
            it.baseY = 0.55f;
            root.position = new Vector3(spot.x, y + it.baseY, spot.z);
            AddPrim(root, PrimitiveType.Cube, "Medkit", Vector3.zero, new Vector3(0.56f, 0.34f, 0.40f), Quaternion.identity, healthMat);
            AddPrim(root, PrimitiveType.Cube, "CrossV", new Vector3(0f, 0.18f, 0f), new Vector3(0.12f, 0.03f, 0.30f), Quaternion.identity, healthCrossMat);
            AddPrim(root, PrimitiveType.Cube, "CrossH", new Vector3(0f, 0.18f, 0f), new Vector3(0.30f, 0.03f, 0.12f), Quaternion.identity, healthCrossMat);
            it.spinAxis = Vector3.up;
        }
        else if (kind == Kind.Armor)
        {
            it.baseY = 0.62f;
            root.position = new Vector3(spot.x, y + it.baseY, spot.z);
            AddPrim(root, PrimitiveType.Cube, "Vest", Vector3.zero, new Vector3(0.46f, 0.52f, 0.16f), Quaternion.identity, armorMat);
            AddPrim(root, PrimitiveType.Cube, "Stripe", new Vector3(0f, 0.06f, 0.085f), new Vector3(0.34f, 0.09f, 0.02f), Quaternion.identity, healthCrossMat);
            it.spinAxis = Vector3.up;
        }
        else
        {
            it.baseY = 0.45f;
            root.position = new Vector3(spot.x, y + it.baseY, spot.z);
            AddPrim(root, PrimitiveType.Cube, "Bill1", new Vector3(0f, 0f, 0f), new Vector3(0.52f, 0.10f, 0.28f), Quaternion.Euler(0f, 12f, 0f), cashMat);
            AddPrim(root, PrimitiveType.Cube, "Bill2", new Vector3(0.02f, 0.11f, 0f), new Vector3(0.50f, 0.09f, 0.26f), Quaternion.Euler(0f, -10f, 0f), cashMat);
            AddPrim(root, PrimitiveType.Cube, "Band", new Vector3(0f, 0.05f, 0f), new Vector3(0.14f, 0.24f, 0.30f), Quaternion.identity, healthCrossMat);
            it.spinAxis = Vector3.up;
        }
        items.Add(it);
    }

    private static void AddPrim(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Quaternion rot, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.layer = 2;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    // ---------------------------------------------------------------- save / reset

    private void ApplyTokenVisibility()
    {
        int t = 0;
        tokenCount = 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].kind != Kind.Token) continue;
            bool taken = tokensTaken[t];
            if (taken) tokenCount++;
            if (items[i].visual != null && items[i].visual.gameObject.activeSelf == taken)
                items[i].visual.gameObject.SetActive(!taken);
            items[i].available = !taken;
            t++;
        }
    }

    public bool[] ExportTokens()
    {
        bool[] copy = new bool[TokenTotal];
        for (int i = 0; i < TokenTotal; i++) copy[i] = tokensTaken[i];
        return copy;
    }

    public void ImportTokens(bool[] source)
    {
        EnsureBuilt();
        for (int i = 0; i < TokenTotal; i++) tokensTaken[i] = source != null && i < source.Length && source[i];
        ApplyTokenVisibility();
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].kind == Kind.Token) continue;
            items[i].available = true;
            items[i].respawnAt = 0f;
            if (items[i].visual != null) items[i].visual.gameObject.SetActive(true);
        }
    }

    public void ResetProgress()
    {
        EnsureBuilt();
        for (int i = 0; i < TokenTotal; i++) tokensTaken[i] = false;
        ApplyTokenVisibility();
        for (int i = 0; i < items.Count; i++)
        {
            items[i].available = true;
            items[i].respawnAt = 0f;
            if (items[i].visual != null) items[i].visual.gameObject.SetActive(true);
        }
    }

    // ---------------------------------------------------------------- update

    private void Update()
    {
        if (!built) { EnsureBuilt(); if (!built) return; }
        if (player == null) { player = FindAnyObjectByType<PlayerController>(); if (player == null) return; }

        float t = Time.time;
        float now = Time.unscaledTime;
        bool canCollect = GameFlow.Playing;
        Vector3 ppos = player.transform.position;

        for (int i = 0; i < items.Count; i++)
        {
            Item it = items[i];
            if (it.visual == null) continue;

            if (it.available)
            {
                // Bob and spin.
                float bob = Mathf.Sin(now * 2.2f + it.phase) * 0.12f;
                Vector3 basePos = it.pos;
                basePos.y += it.baseY + bob;
                it.visual.position = basePos;
                it.visual.Rotate(it.spinAxis, (it.kind == Kind.Token ? 120f : 60f) * Time.deltaTime, Space.World);

                if (canCollect && GameUtil.FlatDistSq(ppos, it.pos) < PickupRadius * PickupRadius && Mathf.Abs(ppos.y - it.pos.y) < 3.2f)
                    Collect(it);
            }
            else if (it.kind != Kind.Token && Time.time >= it.respawnAt)
            {
                it.available = true;
                if (it.visual != null) it.visual.gameObject.SetActive(true);
            }
        }
    }

    private void Collect(Item it)
    {
        if (player == null) return;
        switch (it.kind)
        {
            case Kind.Token:
            {
                int idx = items.IndexOf(it); // stable token index = ordinal among tokens
                int tokenIndex = 0;
                for (int i = 0; i < idx; i++) if (items[i].kind == Kind.Token) tokenIndex++;
                if (tokenIndex < 0 || tokenIndex >= TokenTotal) return;
                tokensTaken[tokenIndex] = true;
                it.available = false;
                if (it.visual != null) it.visual.gameObject.SetActive(false);
                tokenCount++;
                int bonus = 0;
                if (MoneySystem.Instance != null) MoneySystem.Instance.Add(TokenCash, "Vice Token");
                if (tokenCount >= TokenTotal)
                {
                    bonus = AllTokensBonus;
                    if (MoneySystem.Instance != null) MoneySystem.Instance.Add(AllTokensBonus, "All 24 Vice Tokens");
                    HudNotify.Show("ALL 24 VICE TOKENS!  BONUS +$" + AllTokensBonus, new Color(1f, 0.85f, 0.3f), 5f);
                }
                else
                {
                    HudNotify.Show("VICE TOKEN " + tokenCount + " / " + TokenTotal + "   +$" + TokenCash, new Color(1f, 0.85f, 0.3f), 2.4f);
                }
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayPickup();
                if (MissionSystem.Instance == null || !MissionSystem.Instance.HasActive) SaveSystem.Save();
                if (bonus > 0) { /* save again below so the bonus is stored */ SaveSystem.Save(); }
                break;
            }
            case Kind.Health:
                if (player.Health >= player.MaxHealth - 0.5f) return;   // keep it on the ground when not needed
                player.Heal(45f);
                HudNotify.Show("MEDKIT  +45 HEALTH", new Color(0.4f, 0.96f, 0.55f), 2f);
                Respawn(it, 40f);
                break;
            case Kind.Armor:
                if (player.Armor >= player.MaxArmor - 0.5f) return;
                player.AddArmor(50f);
                HudNotify.Show("BODY ARMOR  +50", new Color(0.45f, 0.8f, 1f), 2f);
                Respawn(it, 55f);
                break;
            case Kind.Cash:
                if (MoneySystem.Instance != null) MoneySystem.Instance.Add(75, "Cash pickup");
                HudNotify.Show("CASH  +$75", new Color(0.45f, 0.95f, 0.55f), 2f);
                Respawn(it, PickupRespawn);
                break;
        }
    }

    private void Respawn(Item it, float delay)
    {
        it.available = false;
        it.respawnAt = Time.time + delay;
        if (it.visual != null) it.visual.gameObject.SetActive(false);
        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayPickup();
    }
}
