using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Shop / wardrobe panel. Built at runtime with uGUI text and images, and it reads taps itself
/// (Input System touch and mouse) because the project uses the Input System package only, where
/// legacy uGUI buttons get no events. Tap a row to buy, tap CLOSE, tap outside the panel, or
/// press Esc; keys 1-5 pick a row. MobileTouchControls ignores touches while this menu is open.
/// </summary>
[DisallowMultipleComponent]
public class ShopMenuUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    public const int MaxRows = 6;

    public struct RowInfo
    {
        public string name;
        public string desc;
        public string right;
        public int state;       // 0 = buy (gold), 1 = cannot afford (red), 2 = owned / action (cyan), 3 = disabled (dim)
        public bool clickable;
    }

    private const float RefWidth = 1920f;
    private const float RefHeight = 1080f;

    private static readonly Color PanelColor = new Color(0.035f, 0.05f, 0.10f, 0.95f);
    private static readonly Color RowColor = new Color(0.09f, 0.13f, 0.22f, 0.96f);
    private static readonly Color RowDisabled = new Color(0.07f, 0.09f, 0.14f, 0.90f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.24f, 1f);
    private static readonly Color CashGreen = new Color(0.48f, 0.95f, 0.58f, 1f);
    private static readonly Color Cyan = new Color(0.50f, 0.90f, 1f, 1f);
    private static readonly Color Red = new Color(1f, 0.45f, 0.40f, 1f);
    private static readonly Color SoftWhite = new Color(0.86f, 0.90f, 0.96f, 1f);
    private static readonly Color Dim = new Color(0.55f, 0.58f, 0.64f, 1f);

    private Canvas canvas;
    private RectTransform panel;
    private Image panelBg;
    private Image headerBar;
    private Image titleAccent;
    private RectTransform closeRect;
    private Image closeBg;
    private Text titleText;
    private Text cashText;
    private Text statusText;
    private Text closeText;
    private Text hintText;

    private readonly RectTransform[] rowRects = new RectTransform[MaxRows];
    private readonly Image[] rowBgs = new Image[MaxRows];
    private readonly Image[] rowAccents = new Image[MaxRows];
    private readonly Text[] rowNames = new Text[MaxRows];
    private readonly Text[] rowDescs = new Text[MaxRows];
    private readonly Text[] rowRights = new Text[MaxRows];
    private readonly RowInfo[] rows = new RowInfo[MaxRows];
    private readonly Vector3[] cornerBuffer = new Vector3[4];

    private int rowCount;
    private float openedAt;
    private bool built;

    private void Awake()
    {
        Build();
    }

    private void OnDestroy()
    {
        IsOpen = false;
    }

    public void Open(string title, Color accent)
    {
        if (!built) Build();
        canvas.enabled = true;
        IsOpen = true;
        openedAt = Time.unscaledTime;
        headerBar.color = accent;
        titleAccent.color = accent;
        closeBg.color = new Color(accent.r * 0.35f, accent.g * 0.35f, accent.b * 0.35f, 0.95f);
        titleText.text = title;
        statusText.text = "";
        hintText.text = "TAP AN ITEM TO BUY  -  KEYS 1-6  -  ESC CLOSES";
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (canvas != null) canvas.enabled = false;
        if (ShopSystem.Instance != null) ShopSystem.Instance.OnMenuClosed();
    }

    public void SetCash(int cash)
    {
        cashText.text = "$" + cash.ToString("N0");
    }

    public void SetStatus(string text, Color color)
    {
        statusText.text = text;
        statusText.color = color;
    }

    public void SetRows(RowInfo[] list, int count)
    {
        rowCount = Mathf.Clamp(count, 0, MaxRows);
        for (int i = 0; i < MaxRows; i++)
        {
            if (i >= rowCount)
            {
                rowRects[i].gameObject.SetActive(false);
                rows[i] = default;
                continue;
            }
            rowRects[i].gameObject.SetActive(true);
            RowInfo r = list[i];
            rows[i] = r;
            rowNames[i].text = r.name;
            rowDescs[i].text = r.desc;
            rowRights[i].text = r.right;
            bool enabled = r.state != 3;
            rowNames[i].color = enabled ? SoftWhite : Dim;
            rowDescs[i].color = enabled ? new Color(0.68f, 0.74f, 0.84f, 1f) : Dim;
            rowRights[i].color = r.state == 0 ? Gold : r.state == 1 ? Red : r.state == 2 ? Cyan : Dim;
            rowBgs[i].color = enabled ? RowColor : RowDisabled;
            rowAccents[i].color = r.state == 0 ? Gold : r.state == 1 ? Red : r.state == 2 ? Cyan : Dim;
        }
    }

    private void Update()
    {
        if (!IsOpen) return;
        if (!GameFlow.Playing) { Close(); return; }

        if (Time.unscaledTime - openedAt < 0.12f) return;

        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (kb.digit1Key.wasPressedThisFrame) { ClickRow(0); return; }
            if (kb.digit2Key.wasPressedThisFrame) { ClickRow(1); return; }
            if (kb.digit3Key.wasPressedThisFrame) { ClickRow(2); return; }
            if (kb.digit4Key.wasPressedThisFrame) { ClickRow(3); return; }
            if (kb.digit5Key.wasPressedThisFrame) { ClickRow(4); return; }
            if (kb.digit6Key.wasPressedThisFrame) { ClickRow(5); return; }
        }

        bool tapped = false;
        Vector2 point = Vector2.zero;

        var ts = Touchscreen.current;
        if (ts != null)
        {
            foreach (var t in ts.touches)
            {
                if (t == null) continue;
                if (t.phase.ReadValue() == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    point = t.position.ReadValue();
                    tapped = true;
                    break;
                }
            }
        }
        if (!tapped)
        {
            var mb = Mouse.current;
            if (mb != null && mb.leftButton.wasPressedThisFrame)
            {
                point = mb.position.ReadValue();
                tapped = true;
            }
        }
        if (!tapped) return;

        if (RectContains(closeRect, point)) { Close(); return; }
        for (int i = 0; i < rowCount; i++)
        {
            if (RectContains(rowRects[i], point)) { ClickRow(i); return; }
        }
        if (!RectContains(panel, point)) Close();
    }

    private void ClickRow(int index)
    {
        if (index < 0 || index >= rowCount) return;
        if (ShopSystem.Instance != null) ShopSystem.Instance.OnRowClicked(index);
    }

    private bool RectContains(RectTransform rt, Vector2 screenPoint)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy) return false;
        rt.GetWorldCorners(cornerBuffer);
        float minX = cornerBuffer[0].x, maxX = cornerBuffer[2].x;
        float minY = cornerBuffer[0].y, maxY = cornerBuffer[2].y;
        return screenPoint.x >= minX && screenPoint.x <= maxX && screenPoint.y >= minY && screenPoint.y <= maxY;
    }

    // ---------------------------------------------------------------- UI build

    private void Build()
    {
        if (built) return;
        built = true;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Segoe UI" }, 32);

        var canvasGo = new GameObject("ShopMenuCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 240;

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

        // Dim backdrop.
        var dimGo = new GameObject("Dim", typeof(RectTransform));
        var dimRt = (RectTransform)dimGo.transform;
        dimRt.SetParent(safe, false);
        dimRt.anchorMin = Vector2.zero;
        dimRt.anchorMax = Vector2.one;
        dimRt.offsetMin = Vector2.zero;
        dimRt.offsetMax = Vector2.zero;
        var dimImg = dimGo.AddComponent<Image>();
        dimImg.color = new Color(0.01f, 0.02f, 0.05f, 0.55f);
        dimImg.raycastTarget = false;

        // Panel.
        panel = MakeRect("Panel", safe, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1040f, 880f));
        panelBg = panel.gameObject.AddComponent<Image>();
        panelBg.color = PanelColor;
        panelBg.raycastTarget = false;

        headerBar = MakeImage(panel, "HeaderBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1040f, 8f), Gold);
        titleAccent = MakeImage(panel, "TitleAccent", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(10f, 46f), Gold);
        titleText = MakeText(panel, "Title", "SHOP", font, 42, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -26f), new Vector2(640f, 54f), TextAnchor.MiddleLeft);
        cashText = MakeText(panel, "Cash", "$0", font, 34, CashGreen, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -30f), new Vector2(340f, 48f), TextAnchor.MiddleRight);

        for (int i = 0; i < MaxRows; i++)
        {
            var row = MakeRect("Row" + i, panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f - i * 104f), new Vector2(960f, 96f));
            rowRects[i] = row;
            rowBgs[i] = row.gameObject.AddComponent<Image>();
            rowBgs[i].color = RowColor;
            rowBgs[i].raycastTarget = false;
            rowAccents[i] = MakeImage(row, "Accent", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(7f, 86f), Gold);
            rowNames[i] = MakeText(row, "Name", "", font, 30, SoftWhite, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -9f), new Vector2(560f, 40f), TextAnchor.MiddleLeft);
            rowDescs[i] = MakeText(row, "Desc", "", font, 20, new Color(0.68f, 0.74f, 0.84f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 10f), new Vector2(600f, 28f), TextAnchor.MiddleLeft);
            rowRights[i] = MakeText(row, "Right", "", font, 30, Gold, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(360f, 50f), TextAnchor.MiddleRight);
        }

        statusText = MakeText(panel, "Status", "", font, 24, Gold, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(960f, 36f), TextAnchor.MiddleCenter);
        closeRect = MakeRect("Close", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(320f, 56f));
        closeBg = closeRect.gameObject.AddComponent<Image>();
        closeBg.color = new Color(0.2f, 0.2f, 0.24f, 0.95f);
        closeBg.raycastTarget = false;
        closeText = MakeText(closeRect, "CloseLabel", "CLOSE  (ESC)", font, 26, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(320f, 56f), TextAnchor.MiddleCenter);
        hintText = MakeText(panel, "Hint", "", font, 18, new Color(0.62f, 0.68f, 0.78f, 0.9f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(960f, 20f), TextAnchor.MiddleCenter);

        canvas.enabled = false;
        IsOpen = false;
    }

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

    private static Image MakeImage(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        var rt = MakeRect(name, parent, anchor, pivot, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Text MakeText(Transform parent, string name, string text, Font font, int fontSize, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, TextAnchor alignment)
    {
        var rt = MakeRect(name, parent, anchor, pivot, pos, size);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = alignment;
        t.color = color;
        t.text = text;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var sh = rt.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
        sh.effectDistance = new Vector2(0f, -2f);
        return t;
    }
}
