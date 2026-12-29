using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared helpers for the liquid-glass user interface added in v0.3.0: rounded glass panels with a
/// soft shadow, highlight and bright border, glass pills, text with shadow, and simple tap input
/// from the Input System (touch and mouse). All sprites are generated once at runtime.
/// </summary>
public static class GlassUI
{
    public const float RefWidth = 1920f;
    public const float RefHeight = 1080f;

    private static Font font;
    private static Sprite roundFill;
    private static Sprite roundStroke;
    private static Sprite softCircle;
    private static Sprite disc;
    private static Sprite circleRing;
    private static Sprite arrow;
    private static Sprite gradV;

    public static Font UIFont
    {
        get
        {
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Segoe UI" }, 32);
            }
            return font;
        }
    }

    public static Sprite RoundFill { get { EnsureSprites(); return roundFill; } }
    public static Sprite RoundStroke { get { EnsureSprites(); return roundStroke; } }
    public static Sprite SoftCircle { get { EnsureSprites(); return softCircle; } }
    public static Sprite Disc { get { EnsureSprites(); return disc; } }
    public static Sprite CircleRing { get { EnsureSprites(); return circleRing; } }
    public static Sprite Arrow { get { EnsureSprites(); return arrow; } }
    public static Sprite GradV { get { EnsureSprites(); return gradV; } }

    // ---------------------------------------------------------------- sprites

    private static void EnsureSprites()
    {
        if (roundFill != null) return;
        roundFill = MakeRounded("GlassRoundFill", 64, 26f, false);
        roundStroke = MakeRounded("GlassRoundStroke", 64, 26f, true);
        softCircle = MakeSoftCircle("GlassSoftCircle", 128);
        disc = MakeDisc("GlassDisc", 64);
        circleRing = MakeRing("GlassRing", 128, 0.055f);
        arrow = MakeArrow("GlassArrow", 48);
        gradV = MakeGradientV("GlassGradV", 8, 64);
    }

    private static float RoundDist(float x, float y, float half, float r)
    {
        float dx = Mathf.Abs(x) - (half - r);
        float dy = Mathf.Abs(y) - (half - r);
        float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
    }

    private static Sprite MakeRounded(string name, int size, float radius, bool outline)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f, half = size * 0.5f - 1.5f;
        float aa = 1.1f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = RoundDist(x - c, y - c, half, radius);
                float a = Mathf.Clamp01(0.5f - d / aa);
                if (outline)
                {
                    float d2 = RoundDist(x - c, y - c, half - 2.6f, Mathf.Max(2f, radius - 2.6f));
                    float inner = Mathf.Clamp01(0.5f + d2 / aa);
                    a *= inner;
                }
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        int b = Mathf.CeilToInt(radius) + 3;
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        sp.name = name;
        return sp;
    }

    private static Sprite MakeSoftCircle(string name, int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f, half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / half, dy = (y - c) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (3f - 2f * a);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sp.name = name;
        return sp;
    }

    private static Sprite MakeDisc(string name, int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f, half = size * 0.5f - 1.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(half - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sp.name = name;
        return sp;
    }

    private static Sprite MakeRing(string name, int size, float thickness)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f, outer = size * 0.5f - 1.5f, t = size * thickness, aa = 1.4f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - (outer - t) + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sp.name = name;
        return sp;
    }

    private static Sprite MakeArrow(string name, int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x - half + 0.5f) / half;      // -1..1
                float v = (y - half + 0.5f) / half;      // -1..1 (up = +)
                // Arrow pointing up: width shrinks from bottom to the tip.
                float halfW = Mathf.Lerp(0.78f, 0.0f, Mathf.Clamp01((v + 0.72f) / 1.55f));
                float notch = Mathf.Lerp(0.0f, 0.34f, Mathf.Clamp01((-v - 0.25f) / 0.5f));
                float a = 0f;
                if (v > -0.78f && v < 0.86f && Mathf.Abs(u) < Mathf.Max(0.02f, halfW - notch * 0.0f)) a = 1f;
                // Notch at the bottom centre.
                if (v < -0.34f && Mathf.Abs(u) < 0.30f * Mathf.Clamp01((-0.34f - v) / 0.46f)) a = 0f;
                float edge = Mathf.Clamp01((Mathf.Abs(u) - halfW) * 8f + 0.5f);
                if (edge > 0.5f) a = 0f;
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sp.name = name;
        return sp;
    }

    private static Sprite MakeGradientV(string name, int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float a = Mathf.SmoothStep(0f, 1f, y / (float)(h - 1));
            for (int x = 0; x < w; x++) px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        sp.name = name;
        return sp;
    }

    // ---------------------------------------------------------------- canvas / rect factory

    public static Canvas MakeCanvas(Transform parent, string name, int sortingOrder)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;
        return canvas;
    }

    public static RectTransform FullRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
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

    public static Image Image(Transform parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rt = Rect(name, parent, anchor, pivot, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.type = sprite != null && sprite.border.sqrMagnitude > 0f ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Rounded glass panel with shadow, translucent fill, top highlight and bright border.</summary>
    public static RectTransform GlassPanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
        Color tint, float borderAlpha = 0.40f)
    {
        var root = Rect(name, parent, anchor, pivot, pos, size);

        var shadow = Image(root, "Shadow", RoundFill, new Color(0f, 0f, 0.02f, 0.34f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), size + new Vector2(18f, 22f));
        shadow.transform.SetAsFirstSibling();

        var fill = Image(root, "Fill", RoundFill, tint, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        fill.raycastTarget = true;

        // Soft top sheen: a vertical gradient clipped to the rounded shape is faked with a thin bright bar + a faint inner glow.
        Image(root, "Sheen", RoundFill, new Color(1f, 1f, 1f, 0.04f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(size.x - 10f, Mathf.Min(34f, size.y * 0.12f)));
        Image(root, "TopLine", RoundFill, new Color(1f, 1f, 1f, 0.34f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(size.x - 44f, 3f));
        var stroke = Image(root, "Stroke", RoundStroke, new Color(1f, 1f, 1f, borderAlpha), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        stroke.transform.SetAsLastSibling();
        return root;
    }

    public static Text Text(Transform parent, string name, string text, int fontSize, Color color, Vector2 anchor, Vector2 pivot,
        Vector2 pos, Vector2 size, TextAnchor align, bool shadow = true, FontStyle style = FontStyle.Bold)
    {
        var rt = Rect(name, parent, anchor, pivot, pos, size);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = UIFont;
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.alignment = align;
        t.color = color;
        t.text = text;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        if (shadow)
        {
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
            sh.effectDistance = new Vector2(0f, -2f);
        }
        return t;
    }

    public static bool Hit(RectTransform rt, Vector2 screenPoint)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy) return false;
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        float minX = Mathf.Min(corners[0].x, corners[1].x, corners[2].x, corners[3].x);
        float maxX = Mathf.Max(corners[0].x, corners[1].x, corners[2].x, corners[3].x);
        float minY = Mathf.Min(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
        float maxY = Mathf.Max(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
        return screenPoint.x >= minX && screenPoint.x <= maxX && screenPoint.y >= minY && screenPoint.y <= maxY;
    }

    public static Color A(Color c, float a) { c.a = a; return c; }
}

/// <summary>Tap / click helper that reads the Input System directly (touch first, then mouse).</summary>
public static class UiTap
{
    private static int lastTouchFrame = -1;

    /// <summary>True on the frame a finger touches down or the left mouse button is pressed.</summary>
    public static bool Pressed(out Vector2 screenPos)
    {
        screenPos = Vector2.zero;
        var ts = UnityEngine.InputSystem.Touchscreen.current;
        if (ts != null)
        {
            foreach (var t in ts.touches)
            {
                if (t == null) continue;
                if (t.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    screenPos = t.position.ReadValue();
                    lastTouchFrame = Time.frameCount;
                    return true;
                }
            }
        }
        var mb = UnityEngine.InputSystem.Mouse.current;
        if (mb != null && mb.leftButton.wasPressedThisFrame && Time.frameCount != lastTouchFrame)
        {
            screenPos = mb.position.ReadValue();
            return true;
        }
        return false;
    }

    /// <summary>True while any finger touches the screen or the left mouse button is held.</summary>
    public static bool Held(out Vector2 screenPos)
    {
        screenPos = Vector2.zero;
        var ts = UnityEngine.InputSystem.Touchscreen.current;
        if (ts != null)
        {
            foreach (var t in ts.touches)
            {
                if (t == null) continue;
                var ph = t.phase.ReadValue();
                if (ph == UnityEngine.InputSystem.TouchPhase.Began || ph == UnityEngine.InputSystem.TouchPhase.Moved || ph == UnityEngine.InputSystem.TouchPhase.Stationary)
                {
                    screenPos = t.position.ReadValue();
                    return true;
                }
            }
        }
        var mb = UnityEngine.InputSystem.Mouse.current;
        if (mb != null && mb.leftButton.isPressed)
        {
            screenPos = mb.position.ReadValue();
            return true;
        }
        return false;
    }
}
