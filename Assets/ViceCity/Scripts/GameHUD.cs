using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Game HUD (always on in play mode): cash, health, car condition, wanted stars, police status,
/// outcome banner, money toast and the marker prompt. Built once at runtime; texts and colours
/// only change when a value changes, so there is no garbage per frame.
/// </summary>
[DisallowMultipleComponent]
public class GameHUD : MonoBehaviour
{
    private const float RefWidth = 1920f;
    private const float RefHeight = 1080f;

    private static readonly Color Gold = new Color(1f, 0.82f, 0.22f, 1f);
    private static readonly Color StarOff = new Color(0.05f, 0.07f, 0.12f, 0.55f);
    private static readonly Color StarOn = new Color(1f, 0.84f, 0.20f, 1f);
    private static readonly Color CashColor = new Color(0.45f, 0.95f, 0.55f, 1f);
    private static readonly Color TextColor = new Color(1f, 1f, 1f, 0.96f);
    private static readonly Color WarnColor = new Color(1f, 0.42f, 0.36f, 1f);
    private static readonly Color HideColor = new Color(0.55f, 0.85f, 1f, 1f);

    private Canvas canvas;
    private Font font;
    private Sprite starSprite;
    private Texture2D starTex;

    private Text cashText;
    private Text healthLabel;
    private Image healthFill;
    private RectTransform healthFillRt;
    private Text carLabel;
    private Image carFill;
    private RectTransform carFillRt;
    private Image carBg;
    private readonly Image[] stars = new Image[WantedSystem.MaxStars];
    private Text statusText;
    private Text bannerText;
    private Text toastText;
    private Text promptText;

    private PlayerController player;
    private int lastCash = int.MinValue;
    private int lastStars = -1;
    private int lastHealth = int.MinValue;
    private int lastCarHealth = int.MinValue;
    private bool lastInCar;
    private string lastStatus = null;
    private string lastBanner = null;
    private string lastToast = null;
    private string lastPrompt = null;
    private bool lastHide;
    private bool lastCarBarShown;

    private void Awake()
    {
        Build();
    }

    private void OnDestroy()
    {
        if (starSprite != null) Destroy(starSprite);
        if (starTex != null) Destroy(starTex);
    }

    private void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Segoe UI" }, 32);

        starTex = CreateStarTexture(64);
        starSprite = Sprite.Create(starTex, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 100f);
        starSprite.name = "HudStar";

        var canvasGo = new GameObject("GameHUDCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 180;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;

        var safeGo = new GameObject("SafeArea", typeof(RectTransform));
        safeGo.transform.SetParent(canvasGo.transform, false);
        var safe = (RectTransform)safeGo.transform;
        safe.anchorMin = Vector2.zero;
        safe.anchorMax = Vector2.one;
        safe.offsetMin = Vector2.zero;
        safe.offsetMax = Vector2.zero;

        // ---- wanted stars (top centre)
        const float starSize = 62f;
        const float starGap = 8f;
        float rowWidth = WantedSystem.MaxStars * starSize + (WantedSystem.MaxStars - 1) * starGap;
        var starRow = MakeRect("Stars", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(rowWidth, starSize));
        for (int i = 0; i < stars.Length; i++)
        {
            var img = MakeImage(starRow, "Star" + i, new Vector2((i - (stars.Length - 1) * 0.5f) * (starSize + starGap), 0f), new Vector2(starSize, starSize), StarOff);
            img.sprite = starSprite;
            stars[i] = img;
        }
        statusText = MakeText(safe, "Status", "", 28, Gold, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(900f, 36f), TextAnchor.MiddleCenter);

        // ---- cash / health (top left, under the touch hint line)
        cashText = MakeText(safe, "Cash", "$0", 46, CashColor, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -46f), new Vector2(420f, 56f), TextAnchor.MiddleLeft);

        healthLabel = MakeText(safe, "HealthLabel", "HEALTH", 20, new Color(1f, 1f, 1f, 0.85f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -104f), new Vector2(120f, 26f), TextAnchor.MiddleLeft);
        var healthBg = MakeImage(safe, "HealthBg", new Vector2(175f, -138f), new Vector2(290f, 20f), new Color(0.02f, 0.03f, 0.06f, 0.7f));
        healthBg.rectTransform.anchorMin = new Vector2(0f, 1f);
        healthBg.rectTransform.anchorMax = new Vector2(0f, 1f);
        healthBg.rectTransform.pivot = new Vector2(0f, 1f);
        healthBg.rectTransform.anchoredPosition = new Vector2(30f, -128f);
        healthFill = MakeImage(healthBg.rectTransform, "HealthFill", Vector2.zero, new Vector2(286f, 16f), CashColor);
        healthFillRt = healthFill.rectTransform;
        healthFillRt.anchorMin = new Vector2(0f, 0.5f);
        healthFillRt.anchorMax = new Vector2(0f, 0.5f);
        healthFillRt.pivot = new Vector2(0f, 0.5f);
        healthFillRt.anchoredPosition = new Vector2(2f, 0f);
        healthFillRt.sizeDelta = new Vector2(286f, 16f);

        carLabel = MakeText(safe, "CarLabel", "CAR", 20, new Color(1f, 1f, 1f, 0.85f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -156f), new Vector2(120f, 26f), TextAnchor.MiddleLeft);
        carBg = MakeImage(safe, "CarBg", new Vector2(175f, -190f), new Vector2(290f, 20f), new Color(0.02f, 0.03f, 0.06f, 0.7f));
        carBg.rectTransform.anchorMin = new Vector2(0f, 1f);
        carBg.rectTransform.anchorMax = new Vector2(0f, 1f);
        carBg.rectTransform.pivot = new Vector2(0f, 1f);
        carBg.rectTransform.anchoredPosition = new Vector2(30f, -180f);
        carFill = MakeImage(carBg.rectTransform, "CarFill", Vector2.zero, new Vector2(286f, 16f), new Color(0.35f, 0.85f, 1f, 1f));
        carFillRt = carFill.rectTransform;
        carFillRt.anchorMin = new Vector2(0f, 0.5f);
        carFillRt.anchorMax = new Vector2(0f, 0.5f);
        carFillRt.pivot = new Vector2(0f, 0.5f);
        carFillRt.anchoredPosition = new Vector2(2f, 0f);
        carFillRt.sizeDelta = new Vector2(286f, 16f);
        carBg.gameObject.SetActive(false);
        carLabel.gameObject.SetActive(false);

        toastText = MakeText(safe, "Toast", "", 28, Gold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -208f), new Vector2(760f, 38f), TextAnchor.MiddleLeft);

        bannerText = MakeText(safe, "Banner", "", 60, Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1200f, 80f), TextAnchor.MiddleCenter);

        promptText = MakeText(safe, "Prompt", "", 32, TextColor, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1200f, 44f), TextAnchor.MiddleCenter);
    }

    private void SetCarBarVisible(bool visible)
    {
        if (lastCarBarShown == visible) return;
        lastCarBarShown = visible;
        if (carBg != null) carBg.gameObject.SetActive(visible);
        if (carLabel != null) carLabel.gameObject.SetActive(visible);
    }

    private void Update()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player == null || canvas == null) return;

        MoneySystem money = MoneySystem.Instance;
        WantedSystem wanted = WantedSystem.Instance;

        // ---- cash
        int cash = money != null ? money.Cash : 0;
        if (cash != lastCash)
        {
            lastCash = cash;
            cashText.text = "$" + cash.ToString("N0");
        }

        // ---- health
        int hp = Mathf.CeilToInt(player.HealthRatio * 100f);
        if (hp != lastHealth)
        {
            lastHealth = hp;
            healthFillRt.sizeDelta = new Vector2(Mathf.Max(0f, 286f * (hp / 100f)), 16f);
            healthFill.color = hp > 55 ? CashColor : (hp > 25 ? Gold : WarnColor);
            healthLabel.text = "HEALTH " + Mathf.CeilToInt(player.Health);
        }

        // ---- car condition bar (only while driving)
        bool inCar = player.InCar && player.car != null;
        SetCarBarVisible(inCar);
        if (inCar)
        {
            int ch = Mathf.CeilToInt(player.car.HealthRatio * 100f);
            if (ch != lastCarHealth || inCar != lastInCar)
            {
                lastCarHealth = ch;
                carFillRt.sizeDelta = new Vector2(Mathf.Max(0f, 286f * (ch / 100f)), 16f);
                carFill.color = ch > 45 ? new Color(0.35f, 0.85f, 1f, 1f) : WarnColor;
                carLabel.text = player.car.Wrecked ? "CAR WRECKED" : "CAR " + ch + "%";
            }
        }
        lastInCar = inCar;

        // ---- wanted stars
        int wantedStars = wanted != null ? wanted.Stars : 0;
        if (wantedStars != lastStars)
        {
            lastStars = wantedStars;
            for (int i = 0; i < stars.Length; i++)
                stars[i].color = i < wantedStars ? StarOn : StarOff;
        }
        if (wantedStars > 0)
        {
            // Flash softly while the police are actively searching.
            float pulse = wanted.PoliceSight ? 0.75f + 0.25f * Mathf.Sin(Time.time * 10f) : 1f;
            Color on = new Color(StarOn.r, StarOn.g, StarOn.b, pulse);
            for (int i = 0; i < wantedStars && i < stars.Length; i++) stars[i].color = on;
        }

        // ---- police status line
        bool hide = wanted != null && wanted.IsHiding && wantedStars > 0;
        string status = "";
        if (wanted != null && wantedStars > 0)
        {
            if (wanted.PoliceSight) status = "POLICE SEE YOU";
            else if (wanted.TimeSinceSeen < wanted.HideDelay) status = "SEARCHING  -  STAY OUT OF SIGHT  " + (wanted.HideDelay - wanted.TimeSinceSeen).ToString("0.0") + "s";
            else status = (hide ? "HIDING" : "LOST THEM") + "  -  NEXT STAR IN " + Mathf.Max(0f, wanted.SecondsToNextStar).ToString("0.0") + "s";
        }
        if (status != lastStatus)
        {
            lastStatus = status;
            statusText.text = status;
            statusText.color = wanted != null && wanted.PoliceSight ? WarnColor : (hide ? HideColor : Gold);
        }

        // ---- banner
        string banner = wanted != null ? wanted.BannerText : "";
        if (banner != lastBanner)
        {
            lastBanner = banner;
            bannerText.text = banner;
            bannerText.color = banner.StartsWith("BUSTED") || banner.StartsWith("WASTED") ? WarnColor : (banner.StartsWith("ESCAPED") ? CashColor : Gold);
        }

        // ---- money toast
        string toast = money != null && Time.time - money.LastChangeTime < 3f ? money.LastChangeText : "";
        if (toast != lastToast)
        {
            lastToast = toast;
            toastText.text = toast;
            toastText.color = money != null && money.LastChangeAmount < 0 ? WarnColor : CashColor;
        }

        // ---- marker prompt
        string prompt = ShopSystem.Instance != null ? ShopSystem.Instance.CurrentPrompt : "";
        if (prompt.Length == 0 && WorldMarkers.Instance != null) prompt = WorldMarkers.Instance.CurrentPrompt;
        if (prompt != lastPrompt)
        {
            lastPrompt = prompt;
            promptText.text = prompt;
        }
    }

    // ---------------------------------------------------------------- UI helpers

    private static RectTransform MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private static Image MakeImage(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Text MakeText(Transform parent, string name, string text, int fontSize, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = alignment;
        t.color = color;
        t.text = text;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
        sh.effectDistance = new Vector2(0f, -2f);
        return t;
    }

    private static Texture2D CreateStarTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "HudStarTex";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var pixels = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx) - Mathf.PI * 0.5f;
                float lobe = Mathf.Abs(Mathf.Cos(ang * 2.5f));
                float boundary = 0.94f * (0.42f + 0.58f * Mathf.Pow(lobe, 1.4f));
                float a = Mathf.Clamp01((boundary - r) * 14f + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}

/// <summary>
/// Creates the v0.0.2 gameplay systems after the scene loads, so ViceCity.unity needs no rebuild:
/// money, wanted level, world markers, police, pedestrians and the game HUD.
/// </summary>
public static class GameplayBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnAfterSceneLoad()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null) return;

        WorldEvents.Reset();
        PedPalette.Reset();

        Ensure<MoneySystem>("Money System");
        Ensure<WantedSystem>("Wanted System");
        Ensure<ShopSystem>("Shop System");
        Ensure<WorldMarkers>("World Markers");
        Ensure<PoliceSpawner>("Police System");
        Ensure<PedestrianSpawner>("Pedestrian System");
        Ensure<GameHUD>("Game HUD");
    }

    private static void Ensure<T>(string name) where T : Component
    {
        if (Object.FindAnyObjectByType<T>() != null) return;
        var go = new GameObject(name);
        go.AddComponent<T>();
    }
}
