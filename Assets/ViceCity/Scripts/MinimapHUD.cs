using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// v0.3.0 round minimap (top-left, inside the safe area): a live crop of a city map texture made
/// at runtime, a rotating player arrow, the tracked objective, shops, money markers, police units
/// and the player's own car as blips clamped to the rim, and a glass info pill with the district,
/// clock and weather.
/// </summary>
[DisallowMultipleComponent]
public class MinimapHUD : MonoBehaviour
{
    private const int TexW = 672, TexH = 1536;   // v0.3.2: 2x map detail so streets and blocks stay crisp in the disc
    public const float WorldMinX = -350f, WorldMinZ = -580f, WorldW = 560f, WorldH = 1280f;
    private const float MapSize = 292f;          // diameter in canvas reference pixels
    private const float MapRadius = MapSize * 0.5f;
    private const int MaxBlips = 44;

    private Canvas canvas;
    private RectTransform mapRoot;
    private RawImage mapImage;
    private RectTransform arrow;
    private Image arrowImage;
    private Text infoText;
    private Text northText;
    private readonly Image[] blips = new Image[MaxBlips];
    private readonly RectTransform[] blipRects = new RectTransform[MaxBlips];
    private readonly float[] blipSize = new float[MaxBlips];
    private int blipCount;
    // v0.3.2: tighter zoom so streets, blocks and the beach are readable in the disc (was 250 / 340 m).
    private float span = 150f;
    private float spanTarget = 150f;
    private float infoTimer;
    private PlayerController player;
    private Camera cam;
    private Texture2D mapTex;
    private float refreshTimer;

    /// <summary>Shared city map texture (built once) for the full-screen map view.</summary>
    public Texture2D MapTexture { get { if (mapTex == null) BuildMapTexture(); return mapTex; } }
    public static MinimapHUD Instance { get; private set; }
    private readonly PoliceSpawner.UnitInfo[] unitBuffer = new PoliceSpawner.UnitInfo[12];
    private static readonly Color[] ShopColors =
    {
        new Color(1f, 0.45f, 0.32f),   // gun store
        new Color(1f, 0.48f, 0.76f),   // clothing
        new Color(0.45f, 0.95f, 0.6f), // general store
        new Color(0.95f, 0.95f, 1f),   // house
    };

    private void Awake()
    {
        Instance = this;
        BuildMapTexture();
        BuildUI();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (mapTex != null) Destroy(mapTex);
    }

    // ---------------------------------------------------------------- map texture

    private static Color32 C(int r, int g, int b) { return new Color32((byte)r, (byte)g, (byte)b, 255); }

    private static bool OnRoad(float x, float z, out bool main)
    {
        main = false;
        // Beach boulevard
        if (x >= -13.3f && x <= 13.5f && z >= -426f && z <= 560f) { main = true; return true; }
        // Ring road straight legs (lanes: x 1.85 east, z 629.375 north, x -265.375 west, z -489.375 south)
        const float half = 5.2f;
        if (Mathf.Abs(z - 626f) <= half && x >= -262f && x <= -1.525f) return true;
        if (Mathf.Abs(z + 486f) <= half && x >= -262f && x <= -1.525f) return true;
        if (Mathf.Abs(x + 262f) <= half && z >= -486f && z <= 626f) return true;
        if (Mathf.Abs(x + 1.525f) <= half && z >= -486f && z <= 626f) return true;
        // Ring road rounded corners (centre radius 22, band 17..27)
        float[] cx = { -23.5f, -240f, -240f, -23.5f };
        float[] cz = { 604f, 604f, -464f, -464f };
        for (int i = 0; i < 4; i++)
        {
            float dx = x - cx[i], dz = z - cz[i];
            float d2 = dx * dx + dz * dz;
            if (d2 >= 17f * 17f && d2 <= 27f * 27f) return true;
        }
        // Docks road
        if (Mathf.Abs(x + 292f) <= 5f && z >= -40f && z <= 330f) return true;
        // Beach pier walk
        if (Mathf.Abs(z - 150f) <= 3f && x > 41f && x < 105f) return true;
        return false;
    }

    private void BuildMapTexture()
    {
        mapTex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false);
        mapTex.name = "MinimapTex";
        mapTex.wrapMode = TextureWrapMode.Clamp;
        mapTex.filterMode = FilterMode.Bilinear;
        mapTex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[TexW * TexH];
        Color32 ocean = C(20, 92, 128), shallow = C(52, 170, 178), sand = C(230, 206, 164), land = C(40, 46, 72);
        Color32 block = C(80, 90, 136), blockEdge = C(28, 32, 54);
        Color32 road = C(150, 158, 192), roadMain = C(212, 216, 238), dash = C(250, 228, 130), park = C(38, 100, 78);
        for (int y = 0; y < TexH; y++)
        {
            float wz = WorldMinZ + (y + 0.5f) / TexH * WorldH;
            for (int x = 0; x < TexW; x++)
            {
                float wx = WorldMinX + (x + 0.5f) / TexW * WorldW;
                Color32 c;
                if (wx > 41f)
                {
                    c = wx < 50f ? shallow : ocean;
                    if (x % 2 == 0 && y % 3 == 0 && wx > 50f) c = C(24, 80, 112);  // subtle wave texture
                }
                else if (wx > 15.5f && wz > -432f && wz < 566f)
                {
                    c = sand;
                }
                else
                {
                    c = land;
                    // City blocks: a street grid with slightly lighter building blocks, so the map reads as a city.
                    int bx = Mathf.FloorToInt((wx + 300f) / 30f);
                    int bz = Mathf.FloorToInt((wz + 600f) / 38f);
                    float fx = Mathf.Repeat(wx + 300f, 30f), fz = Mathf.Repeat(wz + 600f, 38f);
                    if (fx > 5f && fx < 25f && fz > 6f && fz < 32f) c = ((bx * 7 + bz * 3) & 3) == 0 ? blockEdge : block;
                    else if (fx < 4f || fz < 5f) c = blockEdge;
                    // A few green parks for a readable city.
                    if (wx > -240f && wx < -150f && wz > 90f && wz < 250f) c = park;
                    if (wx > -130f && wx < -40f && wz > -470f && wz < -370f) c = park;
                    if (wx > -240f && wx < -88f && wz > 640f && wz < 690f) c = park;
                }
                bool main;
                if (OnRoad(wx, wz, out main))
                {
                    c = main ? roadMain : road;
                    // Lane dashes down the middle of the boulevard.
                    if (main && Mathf.Abs(wx + 0.1f) < 0.6f && Mathf.Repeat(wz, 16f) < 6.5f) c = dash;
                }
                px[y * TexW + x] = c;
            }
        }
        mapTex.SetPixels32(px);
        mapTex.Apply(false, false);
    }

    // ---------------------------------------------------------------- UI build

    private void BuildUI()
    {
        canvas = GlassUI.MakeCanvas(transform, "MinimapCanvas", 185);
        RectTransform safe = GlassUI.FullRect("SafeArea", canvas.transform);

        // Round frame: shadow, glass backing, masked map, ring, north marker.
        mapRoot = GlassUI.Rect("Minimap", safe, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -18f), new Vector2(MapSize, MapSize));
        GlassUI.Image(mapRoot, "Shadow", GlassUI.Disc, new Color(0f, 0f, 0.03f, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(MapSize + 26f, MapSize + 26f));
        GlassUI.Image(mapRoot, "Back", GlassUI.Disc, new Color(0.03f, 0.05f, 0.11f, 0.88f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MapSize, MapSize));

        RectTransform maskRt = GlassUI.Rect("MapMask", mapRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MapSize - 14f, MapSize - 14f));
        var maskImg = maskRt.gameObject.AddComponent<Image>();
        maskImg.sprite = GlassUI.Disc;
        maskImg.type = Image.Type.Simple;
        maskImg.color = Color.white;
        maskImg.raycastTarget = false;
        var mask = maskRt.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        var mapGo = new GameObject("MapImage", typeof(RectTransform));
        mapGo.transform.SetParent(maskRt, false);
        var mrt = (RectTransform)mapGo.transform;
        mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one; mrt.offsetMin = Vector2.zero; mrt.offsetMax = Vector2.zero;
        mapImage = mapGo.AddComponent<RawImage>();
        mapImage.texture = mapTex;
        mapImage.raycastTarget = false;
        mapImage.color = new Color(1f, 1f, 1f, 0.96f);

        RectTransform inner = GlassUI.Rect("BlipLayer", mapRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MapSize, MapSize));

        // Blips (pooled).
        for (int i = 0; i < MaxBlips; i++)
        {
            var img = GlassUI.Image(inner, "Blip" + i, GlassUI.Disc, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, 10f));
            img.type = Image.Type.Simple;
            img.gameObject.SetActive(false);
            blips[i] = img;
            blipRects[i] = img.rectTransform;
        }

        // Player arrow on top.
        arrow = GlassUI.Rect("PlayerArrow", inner, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
        arrowImage = GlassUI.Image(arrow, "Arrow", GlassUI.Arrow, new Color(1f, 1f, 1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
        arrowImage.type = Image.Type.Simple;
        GlassUI.Image(arrow, "ArrowGlow", GlassUI.SoftCircle, new Color(0.45f, 0.9f, 1f, 0.35f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(48f, 48f)).type = Image.Type.Simple;
        arrowImage.transform.SetAsLastSibling();

        GlassUI.Image(mapRoot, "Ring", GlassUI.CircleRing, new Color(1f, 1f, 1f, 0.84f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MapSize, MapSize)).type = Image.Type.Simple;
        GlassUI.Image(mapRoot, "RingGlow", GlassUI.CircleRing, new Color(0.48f, 0.86f, 1f, 0.32f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MapSize + 5f, MapSize + 5f)).type = Image.Type.Simple;
        // Pink / cyan arc accents on the rim, like the reference minimap.
        GlassUI.Image(mapRoot, "ArcPink", GlassUI.SoftCircle, new Color(1f, 0.38f, 0.72f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-MapSize * 0.44f, MapSize * 0.30f), new Vector2(96f, 96f)).type = Image.Type.Simple;
        GlassUI.Image(mapRoot, "ArcCyan", GlassUI.SoftCircle, new Color(0.35f, 0.88f, 1f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(MapSize * 0.46f, -MapSize * 0.26f), new Vector2(96f, 96f)).type = Image.Type.Simple;

        // North badge on the rim.
        RectTransform nb = GlassUI.Rect("North", mapRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(44f, 36f));
        var nbg = nb.gameObject.AddComponent<Image>();
        nbg.sprite = GlassUI.Disc; nbg.type = Image.Type.Simple; nbg.color = new Color(0.05f, 0.08f, 0.17f, 0.95f); nbg.raycastTarget = false;
        northText = GlassUI.Text(nb, "N", "N", 26, new Color(1f, 0.48f, 0.70f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(44f, 32f), TextAnchor.MiddleCenter);

        // District name right under the round map (as in the reference HUD), with a smaller clock / weather line.
        infoText = GlassUI.Text(safe, "District", "VICE BEACH", 25, Color.white, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(22f + MapSize * 0.5f, -(MapSize + 24f)), new Vector2(MapSize + 60f, 32f), TextAnchor.MiddleCenter);
        GlassUI.Text(safe, "Clock", "", 20, new Color(1f, 0.86f, 0.48f, 0.95f), new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(22f + MapSize * 0.5f, -(MapSize + 58f)), new Vector2(MapSize + 60f, 26f), TextAnchor.MiddleCenter).name = "ClockText";

        // v0.4.1: compact speed readout for driving, tucked at the bottom centre between the steer stick and the pedals.
        speedCard = GlassUI.Rect("SpeedCard", safe, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(236f, 78f));
        GlassUI.Image(speedCard, "Ring", GlassUI.Disc, new Color(1f, 1f, 1f, 0.22f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(250f, 90f)).type = Image.Type.Simple;
        GlassUI.Image(speedCard, "Back", GlassUI.Disc, new Color(0.03f, 0.05f, 0.11f, 0.60f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(236f, 78f)).type = Image.Type.Simple;
        speedValueText = GlassUI.Text(speedCard, "SpeedValue", "0", 40, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-24f, 1f), new Vector2(130f, 56f), TextAnchor.MiddleRight);
        GlassUI.Text(speedCard, "SpeedUnit", "KM/H", 17, new Color(0.62f, 0.92f, 1f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(50f, -4f), new Vector2(90f, 26f), TextAnchor.MiddleLeft);
        speedCard.gameObject.SetActive(false);

        canvas.enabled = false;
    }

    // ---------------------------------------------------------------- update

    private void LateUpdate()
    {
        bool show = GameFlow.Playing;
        if (canvas.enabled != show) canvas.enabled = show;
        if (!show) return;

        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player == null) return;
        if (cam == null) cam = Camera.main;

        ApplySafe();

        Vector3 ppos = player.transform.position;
        bool driving = player.InCar && player.car != null;

        // v0.4.1 driving HUD: shrink the round map a little and show the speed pill; both stay visible while driving.
        driveLerp = Mathf.MoveTowards(driveLerp, driving ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        float mapScale = Mathf.Lerp(1f, 0.78f, driveLerp);
        if (mapRoot != null && Mathf.Abs(mapRoot.localScale.x - mapScale) > 0.001f) mapRoot.localScale = new Vector3(mapScale, mapScale, 1f);
        if (speedCard != null)
        {
            bool showSpeed = driveLerp > 0.01f;
            if (speedCard.gameObject.activeSelf != showSpeed) speedCard.gameObject.SetActive(showSpeed);
            if (showSpeed)
            {
                float sc = Mathf.Lerp(0.86f, 1f, driveLerp);
                speedCard.localScale = new Vector3(sc, sc, 1f);
                float kmh = player.car != null ? Mathf.Abs(player.car.SpeedKmh) : 0f;
                string stxt = Mathf.RoundToInt(kmh).ToString();
                if (speedValueText != null && speedValueText.text != stxt) speedValueText.text = stxt;
            }
        }

        spanTarget = driving ? 210f : 150f;
        span = Mathf.Lerp(span, spanTarget, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));

        // Round the crop onto map texel centers so the map edges stay smooth while moving.
        float half = span * 0.5f;
        float cx = Mathf.Clamp(ppos.x, WorldMinX + half, WorldMinX + WorldW - half);
        float cz = Mathf.Clamp(ppos.z, WorldMinZ + half, WorldMinZ + WorldH - half);
        mapImage.uvRect = new Rect((cx - half - WorldMinX) / WorldW, (cz - half - WorldMinZ) / WorldH, span / WorldW, span / WorldH);

        float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        arrow.localRotation = Quaternion.Euler(0f, 0f, -yaw);
        float pdx = (ppos.x - cx) / half * (MapRadius - 12f);
        float pdz = (ppos.z - cz) / half * (MapRadius - 12f);
        arrow.anchoredPosition = new Vector2(pdx, pdz);
        arrowImage.color = driving ? new Color(0.55f, 0.92f, 1f, 1f) : Color.white;

        UpdateBlips(ppos, cx, cz, half);

        infoTimer -= Time.unscaledDeltaTime;
        if (infoTimer <= 0f)
        {
            infoTimer = 0.25f;
            WorldAtmosphere atmo = WorldAtmosphere.Instance;
            string district = atmo != null ? atmo.DistrictName(ppos) : "VICE CITY";
            if (infoText.text != district) infoText.text = district;
            if (clockText == null) clockText = canvas.transform.Find("SafeArea/ClockText") != null ? canvas.transform.Find("SafeArea/ClockText").GetComponent<Text>() : null;
            if (clockText != null && atmo != null)
            {
                string line = atmo.ClockText + "  ·  " + atmo.WeatherText;
                if (clockText.text != line) clockText.text = line;
            }
        }
    }

    private Text clockText;
    private RectTransform speedCard;
    private Text speedValueText;
    private float driveLerp;

    private void ApplySafe()
    {
        Transform safe = canvas.transform.Find("SafeArea");
        if (safe == null) return;
        var rt = (RectTransform)safe;
        Rect sa = Screen.safeArea;
        float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        Vector2 min = new Vector2(sa.xMin / w, sa.yMin / h), max = new Vector2(sa.xMax / w, sa.yMax / h);
        if (rt.anchorMin != min) rt.anchorMin = min;
        if (rt.anchorMax != max) rt.anchorMax = max;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // ---------------------------------------------------------------- blips

    private float blipCentreX, blipCentreZ, blipHalf;

    private void AddBlip(Vector3 world, float size, Color color)
    {
        if (blipCount >= MaxBlips) return;
        // Position on the round map; clamp to the rim when the target is outside the window.
        float mapInner = MapRadius - 12f;
        float dx = (world.x - blipCentreX) / blipHalf * mapInner;
        float dz = (world.z - blipCentreZ) / blipHalf * mapInner;
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        if (d > mapInner) { dx = dx / d * mapInner; dz = dz / d * mapInner; }
        int i = blipCount++;
        Image img = blips[i];
        if (!img.gameObject.activeSelf) img.gameObject.SetActive(true);
        blipRects[i].anchoredPosition = new Vector2(dx, dz);
        blipRects[i].sizeDelta = new Vector2(size, size);
        img.color = color;
    }

    private void UpdateBlips(Vector3 ppos, float cx, float cz, float half)
    {
        blipCount = 0;
        blipCentreX = cx; blipCentreZ = cz; blipHalf = half;

        // Objective or mission board.
        if (MissionSystem.Instance != null)
        {
            Vector3 op; float orad; Color ocol;
            if (MissionSystem.Instance.TryGetObjective(out op, out orad, out ocol))
            {
                float pulse = 1f + 0.14f * Mathf.Sin(Time.unscaledTime * 4f);
                AddBlip(op, 20f * pulse, new Color(ocol.r, ocol.g, ocol.b, 1f));
            }
        }
        // Police units.
        if (PoliceSpawner.Instance != null && WantedSystem.Instance != null && WantedSystem.Instance.Stars > 0)
        {
            int n = PoliceSpawner.Instance.GetActiveUnits(unitBuffer);
            float flash = Mathf.PingPong(Time.unscaledTime * 3.5f, 1f);
            Color pc = Color.Lerp(new Color(1f, 0.25f, 0.22f), new Color(0.3f, 0.55f, 1f), flash);
            for (int i = 0; i < n; i++) AddBlip(unitBuffer[i].pos, 11f, pc);
        }
        // Shops (enterable buildings).
        var buildings = EnterableBuilding.All;
        for (int i = 0; i < buildings.Count; i++)
        {
            EnterableBuilding b = buildings[i];
            if (b == null) continue;
            Color c = ShopColors[Mathf.Clamp((int)b.kind, 0, ShopColors.Length - 1)];
            AddBlip(b.DoorPoint, 11f, new Color(c.r, c.g, c.b, 0.95f));
        }
        // Money / service markers.
        if (WorldMarkers.Instance != null)
        {
            int n = WorldMarkers.Instance.MarkerCount;
            for (int i = 0; i < n; i++)
            {
                Vector3 mp; Color mc;
                if (!WorldMarkers.Instance.GetMarker(i, out mp, out mc)) continue;
                AddBlip(mp, 9f, new Color(mc.r, mc.g, mc.b, 0.92f));
            }
        }
        // Owned car when on foot.
        if (player != null && !player.InCar && player.OwnedCar != null)
            AddBlip(player.OwnedCar.transform.position, 12f, new Color(0.35f, 0.9f, 1f, 0.95f));

        for (int i = blipCount; i < MaxBlips; i++)
            if (blips[i].gameObject.activeSelf) blips[i].gameObject.SetActive(false);
    }
}
