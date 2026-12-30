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
    private static Sprite pauseIcon;
    private static Sprite phoneIcon;
    private static Sprite speakerIcon;
    private static Sprite muteIcon;
    private static Sprite spinnerArc;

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
    public static Sprite PauseIcon { get { EnsureSprites(); return pauseIcon; } }
    public static Sprite PhoneIcon { get { EnsureSprites(); return phoneIcon; } }
    public static Sprite SpeakerIcon { get { EnsureSprites(); return speakerIcon; } }
    public static Sprite MuteIcon { get { EnsureSprites(); return muteIcon; } }
    public static Sprite SpinnerArc { get { EnsureSprites(); return spinnerArc; } }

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
        pauseIcon = MakePauseIcon("GlassPauseIcon", 64);
        phoneIcon = MakePhoneIcon("GlassPhoneIcon", 64);
        speakerIcon = MakeSpeakerIcon("GlassSpeakerIcon", 64, false);
        muteIcon = MakeSpeakerIcon("GlassMuteIcon", 64, true);
        spinnerArc = MakeSpinnerArc("GlassSpinnerArc", 128);
    }

    // ---------------------------------------------------------------- v0.3.5 icon sprites (drawn from shapes, no font glyphs)

    private static float RoundBox(float px, float py, float cx, float cy, float hx, float hy, float r)
    {
        float dx = Mathf.Abs(px - cx) - (hx - r);
        float dy = Mathf.Abs(py - cy) - (hy - r);
        float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
    }

    private static Sprite MakeShape(string name, int size, System.Func<float, float, float> alphaAt)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alphaAt(x + 0.5f, y + 0.5f)) * 255f));
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sp.name = name;
        return sp;
    }

    private static Sprite MakePauseIcon(string name, int size)
    {
        float s = size / 64f;
        return MakeShape(name, size, delegate (float x, float y)
        {
            float a = Mathf.Clamp01(0.5f - RoundBox(x, y, 22f * s, 32f * s, 5.5f * s, 17f * s, 3f * s));
            float b = Mathf.Clamp01(0.5f - RoundBox(x, y, 42f * s, 32f * s, 5.5f * s, 17f * s, 3f * s));
            return Mathf.Max(a, b);
        });
    }

    private static Sprite MakePhoneIcon(string name, int size)
    {
        float s = size / 64f;
        return MakeShape(name, size, delegate (float x, float y)
        {
            float d = RoundBox(x, y, 32f * s, 32f * s, 13f * s, 21f * s, 5.5f * s);
            float ring = Mathf.Clamp01(0.5f - d) - Mathf.Clamp01(0.5f - (d + 3.4f * s));
            float dot = Mathf.Clamp01(0.5f - RoundBox(x, y, 32f * s, 15.5f * s, 2.6f * s, 1.3f * s, 1.2f * s));
            float bar = Mathf.Clamp01(0.5f - RoundBox(x, y, 32f * s, 47.5f * s, 5f * s, 1.4f * s, 1.3f * s));
            return Mathf.Max(Mathf.Max(ring, dot), bar);
        });
    }

    private static Sprite MakeSpeakerIcon(string name, int size, bool muted)
    {
        float s = size / 64f;
        return MakeShape(name, size, delegate (float x, float y)
        {
            float px = x / s, py = y / s;
            // speaker box
            float box = Mathf.Clamp01(0.5f - RoundBox(px, py, 20f, 32f, 4.5f, 6f, 1.5f));
            // cone (triangle that grows to the right)
            float cone = 0f;
            if (px >= 21f && px <= 38f)
            {
                float t = (px - 21f) / 17f;
                float half = Mathf.Lerp(6f, 15f, t) * s;
                cone = Mathf.Clamp01(half - Mathf.Abs(y - 32f * s) + 0.5f);
            }
            float a = Mathf.Max(box, cone);
            if (!muted)
            {
                // two sound arcs opening to the right
                float dx = x - 38f * s, dy = y - 32f * s;
                float r = Mathf.Sqrt(dx * dx + dy * dy) / s;
                if (px > 40f)
                {
                    float w1 = Mathf.Clamp01(1.5f - Mathf.Abs(r - 9f)) * Mathf.Clamp01((px - 40f) * 1.4f);
                    float w2 = Mathf.Clamp01(1.5f - Mathf.Abs(r - 16f)) * Mathf.Clamp01((px - 40f) * 1.4f);
                    a = Mathf.Max(a, Mathf.Max(w1, w2));
                }
            }
            else
            {
                // cross
                float cx = px - 49f, cy = py - 32f;
                float d1 = Mathf.Abs(cx + cy) * 0.7071f - 1.6f;
                float d2 = Mathf.Abs(cx - cy) * 0.7071f - 1.6f;
                float l1 = Mathf.Abs(cx - cy) * 0.7071f - 8f;
                float l2 = Mathf.Abs(cx + cy) * 0.7071f - 8f;
                float cross = Mathf.Clamp01(0.5f - Mathf.Max(d1, l1)) + Mathf.Clamp01(0.5f - Mathf.Max(d2, l2));
                a = Mathf.Max(a, Mathf.Clamp01(cross));
            }
            return a;
        });
    }

    private static Sprite MakeSpinnerArc(string name, int size)
    {
        float c = size * 0.5f, radius = size * 0.38f, half = size * 0.052f;
        return MakeShape(name, size, delegate (float x, float y)
        {
            float dx = x - c, dy = y - c;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float ring = Mathf.Clamp01(half - Mathf.Abs(r - radius) + 0.5f);
            float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;           // -180..180
            float t = Mathf.Repeat((ang + 90f + 360f) % 360f, 360f) / 250f; // arc spans 250 degrees
            if (t > 1f) return 0f;
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.45f)) * Mathf.SmoothStep(1f, 0.86f, t);
            return ring * fade;
        });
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
