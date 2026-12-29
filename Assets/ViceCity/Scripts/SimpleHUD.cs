using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small shooting HUD: a crosshair in the screen centre and a weapon / ammo readout in the top-right
/// safe area. Reads the public values of WeaponSystem. Built at runtime, shown only on foot while the
/// touch controls are on.
/// </summary>
[DisallowMultipleComponent]
public class SimpleHUD : MonoBehaviour
{
    private const float RefWidth = 1920f;
    private const float RefHeight = 1080f;

    private static readonly Color IdleColor = new Color(1f, 1f, 1f, 0.85f);
    private static readonly Color AimColor = new Color(0.62f, 0.88f, 1f, 0.95f);
    private static readonly Color LockedColor = new Color(1f, 0.36f, 0.32f, 1f);
    private static readonly Color HitColor = new Color(1f, 0.92f, 0.55f, 1f);
    private static readonly Color ReloadColor = new Color(1f, 0.78f, 0.26f, 1f);

    private Canvas canvas;
    private readonly Image[] ticks = new Image[4];
    private readonly Vector2[] tickBase = new Vector2[4];
    private Image dot;
    private Text weaponLabel;
    private Text ammoLabel;
    private Text statusLabel;

    private int lastAmmo = -1;
    private int lastWeapon = -1;
    private int lastMag = -1;
    private bool lastReloading;
    private bool lastLocked;
    private bool lastColourSet;
    private Color lastColour;

    private void Awake()
    {
        Build();
    }

    private void Build()
    {
        fontFallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fontFallback == null) fontFallback = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Segoe UI" }, 32);

        var canvasGo = new GameObject("HUDCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 190;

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

        // ---- crosshair (screen centre)
        var cross = MakeRect("Crosshair", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f));
        float gap = 14f;
        ticks[0] = MakeImage(cross, "Top", new Vector2(0f, gap + 7f), new Vector2(4f, 14f), IdleColor);
        ticks[1] = MakeImage(cross, "Bottom", new Vector2(0f, -(gap + 7f)), new Vector2(4f, 14f), IdleColor);
        ticks[2] = MakeImage(cross, "Left", new Vector2(-(gap + 7f), 0f), new Vector2(14f, 4f), IdleColor);
        ticks[3] = MakeImage(cross, "Right", new Vector2(gap + 7f, 0f), new Vector2(14f, 4f), IdleColor);
        for (int i = 0; i < 4; i++) tickBase[i] = ((RectTransform)ticks[i].transform).anchoredPosition;
        dot = MakeImage(cross, "Dot", Vector2.zero, new Vector2(5f, 5f), IdleColor);

        // ---- weapon / ammo readout (top-right safe corner, left of the round PHONE / PAUSE buttons)
        var panel = MakeRect("AmmoPanel", safe, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-118f, -14f), new Vector2(300f, 150f));
        weaponLabel = MakeText(panel, "Weapon", "PISTOL", 26, new Color(1f, 1f, 1f, 0.85f), new Vector2(-8f, -4f), new Vector2(300f, 32f));
        ammoLabel = MakeText(panel, "Ammo", "12 / \u221E", 48, new Color(1f, 1f, 1f, 0.98f), new Vector2(-8f, -38f), new Vector2(300f, 56f));
        statusLabel = MakeText(panel, "Status", "", 24, ReloadColor, new Vector2(-8f, -98f), new Vector2(300f, 30f));

        canvas.enabled = false;
    }

    private Font fontFallback;

    private void Update()
    {
        var ws = WeaponSystem.Instance;
        var player = ws != null ? ws.player : null;
        bool visible = ws != null && player != null && !player.InCar && GameFlow.Playing;
        if (canvas.enabled != visible) canvas.enabled = visible;
        if (!visible) return;
        ApplySafeArea();

        // ---- crosshair colour
        Color c = IdleColor;
        bool locked = ws.HasAimTarget;
        if (ws.IsHitConfirmed) c = HitColor;
        else if (locked) c = LockedColor;
        else if (ws.IsAiming) c = AimColor;

        if (!lastColourSet || c != lastColour)
        {
            lastColour = c;
            lastColourSet = true;
            for (int i = 0; i < 4; i++)
            {
                ticks[i].color = c;
                ((RectTransform)ticks[i].transform).anchoredPosition = tickBase[i];
            }
            dot.color = c;
        }
        if (locked != lastLocked)
        {
            lastLocked = locked;
            // Tighter crosshair when the aim is locked on a target.
            float squeeze = locked ? 0.72f : 1f;
            for (int i = 0; i < 4; i++)
                ((RectTransform)ticks[i].transform).anchoredPosition = tickBase[i] * squeeze;
        }

        // ---- ammo readout (text changes only when a value changes)
        int weapon = ws.CurrentWeaponIndex;
        int ammo = ws.CurrentAmmo;
        int mag = ws.MagazineSize;
        if (weapon != lastWeapon || ammo != lastAmmo || mag != lastMag)
        {
            lastWeapon = weapon;
            lastAmmo = ammo;
            lastMag = mag;
            weaponLabel.text = ws.CurrentWeaponName;
            ammoLabel.text = ammo + " / \u221E";
        }
        bool reloading = ws.IsReloading;
        if (reloading != lastReloading)
        {
            lastReloading = reloading;
            statusLabel.text = reloading ? "RELOADING..." : "";
        }
    }

    private void ApplySafeArea()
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

    private Text MakeText(RectTransform parent, string name, string text, int fontSize, Color color, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.AddComponent<Text>();
        t.font = fontFallback;
        t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.UpperRight;
        t.color = color;
        t.text = text;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
        sh.effectDistance = new Vector2(0f, -2f);
        return t;
    }
}
