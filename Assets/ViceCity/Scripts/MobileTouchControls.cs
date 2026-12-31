using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Settings for the on-screen touch controls.</summary>
[NoAutoStaticsCleanup] // read before Play mode starts, so it must not be reset on Play
public static class TouchControlsConfig
{
    /// <summary>EditorPrefs key toggled from the ViceCity > Touch Controls menu.</summary>
    public const string EditorPrefKey = "ViceCity.TouchControls.ShowInEditor";

    /// <summary>Set to true before Play mode starts to show the touch UI in the Editor without the menu flag.</summary>
    public static bool showInEditor = false;
}

/// <summary>
/// Input state written by MobileTouchControls and read by PlayerController, CarController and
/// ThirdPersonCamera. It is additive, so keyboard, mouse and gamepad keep working as before.
/// </summary>
[NoAutoStaticsCleanup] // cleared explicitly by MobileTouchControls (Awake, OnDisable, Deactivate)
public static class MobileTouchInput
{
    /// <summary>True while the on-screen touch controls are shown.</summary>
    public static bool Active { get; internal set; }

    /// <summary>True while a finger (or the test mouse) holds a touch control. Blocks mouse look so the camera does not turn twice.</summary>
    public static bool SuppressMouseLook { get; internal set; }

    /// <summary>On-foot movement from the left joystick (-1..1).</summary>
    public static Vector2 Move { get; internal set; }

    /// <summary>True when the joystick is pushed to its outer edge (run).</summary>
    public static bool Run { get; internal set; }

    /// <summary>Steering from the left joystick while driving (-1..1).</summary>
    public static float Steer { get; internal set; }

    /// <summary>Gas pedal while driving (0..1).</summary>
    public static float Throttle { get; internal set; }

    /// <summary>Brake / reverse pedal while driving (0..1).</summary>
    public static float Brake { get; internal set; }

    /// <summary>Handbrake held while driving.</summary>
    public static bool Handbrake { get; internal set; }

    /// <summary>AIM button held on foot (lock aim near the nearest target in front of the player).</summary>
    public static bool Aim { get; internal set; }

    /// <summary>FIRE button held on foot. A short tap fires one shot with snap aim.</summary>
    public static bool Fire { get; internal set; }

    /// <summary>RELOAD button held on foot (the weapon system reacts when it goes from up to down).</summary>
    public static bool Reload { get; internal set; }

    /// <summary>SWITCH button held on foot (the weapon system reacts when it goes from up to down).</summary>
    public static bool SwitchWeapon { get; internal set; }

    /// <summary>HORN / NITRO button held while driving.</summary>
    public static bool Horn { get; internal set; }

    private static Vector2 lookDelta;
    private static int jumpFrame = -1;
    private static int interactFrame = -1;
    private static int exitFrame = -1;

    /// <summary>Adds a look-drag delta, in canvas reference pixels.</summary>
    public static void AddLook(Vector2 delta)
    {
        lookDelta += delta;
        if (lookDelta.sqrMagnitude > 240f * 240f) lookDelta = lookDelta.normalized * 240f;
    }

    /// <summary>Returns the look-drag delta collected since the last call and clears it.</summary>
    public static Vector2 ConsumeLook()
    {
        Vector2 value = lookDelta;
        lookDelta = Vector2.zero;
        return value;
    }

    public static void PressJump() { jumpFrame = Time.frameCount; }

    public static bool ConsumeJump()
    {
        if (jumpFrame >= 0 && Time.frameCount - jumpFrame <= 1)
        {
            jumpFrame = -1;
            return true;
        }
        jumpFrame = -1;
        return false;
    }

    public static void PressInteract() { interactFrame = Time.frameCount; }

    public static bool ConsumeInteract()
    {
        if (interactFrame >= 0 && Time.frameCount - interactFrame <= 1)
        {
            interactFrame = -1;
            return true;
        }
        interactFrame = -1;
        return false;
    }

    /// <summary>EXIT button press while driving. CarController consumes it on the next Update.</summary>
    public static void PressExit() { exitFrame = Time.frameCount; }

    public static bool ConsumeExit()
    {
        if (exitFrame >= 0 && Time.frameCount - exitFrame <= 1)
        {
            exitFrame = -1;
            return true;
        }
        exitFrame = -1;
        return false;
    }

    /// <summary>Drops one-frame button presses that no gameplay script consumed in time.</summary>
    public static void EndFrame()
    {
        if (jumpFrame >= 0 && Time.frameCount - jumpFrame > 1) jumpFrame = -1;
        if (interactFrame >= 0 && Time.frameCount - interactFrame > 1) interactFrame = -1;
        if (exitFrame >= 0 && Time.frameCount - exitFrame > 1) exitFrame = -1;
    }

    /// <summary>Clears every touch value (used when the UI hides or the app loses focus).</summary>
    public static void ResetAll()
    {
        Active = false;
        SuppressMouseLook = false;
        Move = Vector2.zero;
        Run = false;
        Steer = 0f;
        Throttle = 0f;
        Brake = 0f;
        Handbrake = false;
        Aim = false;
        Fire = false;
        Reload = false;
        SwitchWeapon = false;
        Horn = false;
        lookDelta = Vector2.zero;
        jumpFrame = -1;
        interactFrame = -1;
        exitFrame = -1;
    }
}

/// <summary>
/// Builds the on-screen touch controls at runtime, so the existing scene works without a rebuild.
/// It shows itself on phones/tablets, and in the Editor when the ViceCity > Touch Controls flag is on,
/// when touch input is detected, or after pressing F2. Keyboard, mouse and gamepad keep working.
/// </summary>
[DisallowMultipleComponent]
public class MobileTouchControls : MonoBehaviour
{
    // ---- layout (canvas reference pixels; CanvasScaler reference is 1920x1080)
    private const float RefWidth = 1920f;
    private const float RefHeight = 1080f;
    private const float Margin = 34f;

    // v0.3.0: larger buttons for the iPhone 15 Pro screen; Settings > touch button size scales them 85%..130%.
    private const float JoystickDiameter = 320f;
    private const float JoystickRadius = JoystickDiameter * 0.5f;
    private const float KnobDiameter = 136f;
    private const float KnobTravel = JoystickRadius - KnobDiameter * 0.5f - 10f;
    private const float InputRadius = 128f;
    private const float StickDeadzone = 0.16f;
    private const float RunThreshold = 0.86f;
    private const float SteerDeadzone = 0.12f;

    private const float MainSlotDiameter = 224f;   // JUMP on foot / GAS in the car
    private const float CarButtonDiameter = 172f;  // ENTER / EXIT
    private const float BrakeDiameter = 184f;
    private const float HandbrakeDiameter = 156f;
    private const float ButtonGap = 24f;

    private const int DiscSize = 256;
    private const int NoPointer = int.MinValue;
    private const int MousePointerId = -1000;

    // ---- colours
    private static readonly Color FillColor = new Color(0.035f, 0.055f, 0.095f, 0.62f);
    private static readonly Color TextColor = new Color(1f, 1f, 1f, 0.97f);
    private static readonly Color PressedText = new Color(0.03f, 0.05f, 0.09f, 1f);
    private static readonly Color AccentJump = new Color(0.20f, 0.90f, 0.96f, 1f);       // cyan
    private static readonly Color AccentGas = new Color(0.36f, 0.95f, 0.62f, 1f);        // mint
    private static readonly Color AccentBrake = new Color(1f, 0.40f, 0.34f, 1f);         // coral red
    private static readonly Color AccentHandbrake = new Color(1f, 0.78f, 0.26f, 1f);     // amber
    private static readonly Color AccentCar = new Color(1f, 0.45f, 0.72f, 1f);           // neon pink
    private static readonly Color AccentRun = new Color(1f, 0.45f, 0.72f, 1f);           // neon pink
    private static readonly Color AccentFire = new Color(1f, 0.30f, 0.36f, 1f);          // red
    private static readonly Color AccentAim = new Color(0.62f, 0.88f, 1f, 1f);           // ice blue
    private static readonly Color AccentReload = new Color(1f, 0.78f, 0.26f, 1f);        // amber
    private static readonly Color AccentSwitch = new Color(0.72f, 0.55f, 1f, 1f);        // violet

    private class TouchButton
    {
        public RectTransform root;
        public Image fill;
        public Image ring;
        public Text label;
        public Color accent;
        public float radius;
        public float baseDiameter;
        public Vector2 slotOffset;
        public bool visible = true;
        public bool dimmed;
        public int pointerId = NoPointer;
        public Vector2 screenCenter;
        public float screenRadius;
    }

    private enum PointerRole { Joystick, Look, Button }

    private class PointerState
    {
        public int id;
        public PointerRole role;
        public TouchButton button;
        public Vector2 lastPos;
    }

    // ---- runtime objects
    private Canvas canvas;
    private RectTransform safeArea;
    private Font font;
    private Sprite circleFill;
    private Sprite circleRing;
    private Texture2D circleFillTex;
    private Texture2D circleRingTex;

    private RectTransform joystickRoot;
    private RectTransform knobRect;
    private Image joystickBaseFill;
    private Image joystickBaseRing;
    private Image knobFill;
    private Image knobRing;
    private Text joystickLabel;

    private TouchButton jumpButton;
    private TouchButton carButton;
    private TouchButton gasButton;
    private TouchButton brakeButton;
    private TouchButton handbrakeButton;
    private TouchButton fireButton;
    private TouchButton aimButton;
    private TouchButton reloadButton;
    private TouchButton switchButton;
    private TouchButton hornButton;

    // Slot positions kept so the ENTER button can move between the car layout and the on-foot layout.
    private Vector2 mainSlotPos;
    private Vector2 carSlotPos;
    private Vector2 enterFootSlotPos;

    // ---- state
    private PlayerController player;
    private CarController car;
    private readonly List<PointerState> pointers = new List<PointerState>();
    private readonly List<int> seenTouchIds = new List<int>(12);

    private int joystickPointerId = NoPointer;
    private Vector2 joystickRaw;          // finger offset from joystick centre / InputRadius, clamped to 1
    private bool driving;
    private bool built;
    private bool uiActive;
    private int userToggle;               // 0 = auto, 1 = forced on (F2), -1 = forced off (F2)
    private bool touchDeviceDetected;

    private Rect lastSafeArea;
    private int lastScreenWidth;
    private int lastScreenHeight;

    private Vector2 joystickCenter;       // screen pixels
    private float joystickZoneRight;
    private float joystickZoneLeft;
    private float joystickZoneTop;
    private float scaleFactor = 1f;       // reference pixels -> screen pixels
    private float touchScale = 1f;        // GameSettings.TouchScale
    private bool mirrored;                // GameSettings.TouchLayout == 1 (stick on the right)
    private int layoutVersion = -1;

    private void Awake()
    {
        MobileTouchInput.ResetAll();
        ResolveReferences();
    }

    private void OnDisable()
    {
        ReleaseAllPointers();
        if (canvas != null) canvas.enabled = false;
        uiActive = false;
        if (built) MobileTouchInput.ResetAll();
    }

    private void OnDestroy()
    {
        if (built) MobileTouchInput.ResetAll();
        Destroy(circleFill);
        Destroy(circleRing);
        Destroy(circleFillTex);
        Destroy(circleRingTex);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) CancelAllPointers();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) CancelAllPointers();
    }

    private void Update()
    {
        if (player == null || car == null) ResolveReferences();
        if (player == null && car == null)
        {
            if (uiActive) Deactivate();
            return;
        }
        // The player can drive the scene sports car or any carjacked traffic car: always follow the current car.
        if (player != null) car = player.car;

        HandleToggleKeys();

        bool wantVisible = ComputeVisibility();
        if (wantVisible && !uiActive) Activate();
        else if (!wantVisible && uiActive) Deactivate();
        if (!uiActive) return;

        if (layoutVersion != GameSettings.Version)
        {
            layoutVersion = GameSettings.Version;
            ApplyLayout();
        }
        UpdateSafeArea();
        UpdateMode();
        UpdatePointerInput();
        ApplyInputs();
        UpdateVisuals();
    }

    private void LateUpdate()
    {
        MobileTouchInput.EndFrame();
    }

    // ---------------------------------------------------------------- references / visibility

    private void ResolveReferences()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (car == null)
        {
            if (player != null && player.car != null) car = player.car;
            else car = FindAnyObjectByType<CarController>();
        }
    }

    private void HandleToggleKeys()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.f2Key.wasPressedThisFrame)
            userToggle = uiActive ? -1 : 1;
    }

    private bool ComputeVisibility()
    {
        if (!GameFlow.TouchAllowed) return false;   // hidden in the start menu, pause menu, phone and garage
        if (userToggle < 0) return false;
        if (userToggle > 0) return true;

        bool editorFlag = false;
#if UNITY_EDITOR
        editorFlag = TouchControlsConfig.showInEditor || UnityEditor.EditorPrefs.GetBool(TouchControlsConfig.EditorPrefKey, false);
#endif
        if (editorFlag) return true;
        if (Application.isMobilePlatform) return true;

        if (!touchDeviceDetected && TouchscreenInUse()) touchDeviceDetected = true;
        return touchDeviceDetected;
    }

    private static bool TouchscreenInUse()
    {
        var ts = Touchscreen.current;
        if (ts == null) return false;
        foreach (var t in ts.touches)
        {
            if (t == null) continue;
            var phase = t.phase.ReadValue();
            if (phase == UnityEngine.InputSystem.TouchPhase.Began ||
                phase == UnityEngine.InputSystem.TouchPhase.Moved ||
                phase == UnityEngine.InputSystem.TouchPhase.Stationary)
                return true;
        }
        return false;
    }

    private void Activate()
    {
        if (!built) Build();
        canvas.enabled = true;
        uiActive = true;
        ReleaseAllPointers();
        ApplySafeArea();
        SetDrivingState(car != null && car.Driven);
        ApplyInputs();
        UpdateVisuals();
    }

    private void Deactivate()
    {
        ReleaseAllPointers();
        uiActive = false;
        MobileTouchInput.ResetAll();
        if (canvas != null) canvas.enabled = false;
    }

    private void CancelAllPointers()
    {
        ReleaseAllPointers();
        if (!uiActive) return;
        MobileTouchInput.ResetAll();
        ApplyInputs();
        UpdateVisuals();
    }

    // ---------------------------------------------------------------- layout helpers

    private void UpdateSafeArea()
    {
        Rect sa = Screen.safeArea;
        if (Screen.width == lastScreenWidth && Screen.height == lastScreenHeight && sa == lastSafeArea) return;
        ApplySafeArea();
    }

    private void ApplySafeArea()
    {
        Rect sa = Screen.safeArea;
        float w = Mathf.Max(1, Screen.width);
        float h = Mathf.Max(1, Screen.height);
        safeArea.anchorMin = new Vector2(sa.xMin / w, sa.yMin / h);
        safeArea.anchorMax = new Vector2(sa.xMax / w, sa.yMax / h);
        safeArea.offsetMin = Vector2.zero;
        safeArea.offsetMax = Vector2.zero;
        lastSafeArea = sa;
        lastScreenWidth = Screen.width;
        lastScreenHeight = Screen.height;
        Canvas.ForceUpdateCanvases();
        RefreshGeometry();
    }

    private void RefreshGeometry()
    {
        if (!built) return;
        scaleFactor = Mathf.Max(0.01f, canvas.scaleFactor);

        joystickCenter = RectTransformUtility.WorldToScreenPoint(null, joystickRoot.position);
        float zone = (JoystickRadius + 96f) * touchScale * (driving ? 0.80f : 1f) * scaleFactor;
        joystickZoneRight = joystickCenter.x + zone;
        joystickZoneLeft = joystickCenter.x - zone;
        joystickZoneTop = joystickCenter.y + zone;

        RefreshButtonGeometry(jumpButton);
        RefreshButtonGeometry(carButton);
        RefreshButtonGeometry(gasButton);
        RefreshButtonGeometry(brakeButton);
        RefreshButtonGeometry(handbrakeButton);
        RefreshButtonGeometry(fireButton);
        RefreshButtonGeometry(aimButton);
        RefreshButtonGeometry(reloadButton);
        RefreshButtonGeometry(switchButton);
        RefreshButtonGeometry(hornButton);
    }

    private void RefreshButtonGeometry(TouchButton b)
    {
        if (b == null) return;
        b.screenCenter = RectTransformUtility.WorldToScreenPoint(null, b.root.position);
        b.screenRadius = b.radius * scaleFactor;
    }

    // ---------------------------------------------------------------- pointer input

    private void UpdatePointerInput()
    {
        // The shop / wardrobe menu and every full-screen overlay read taps themselves: drop touch pointers.
        if (ShopMenuUI.IsOpen || !GameFlow.TouchAllowed)
        {
            if (pointers.Count > 0) ReleaseAllPointers();
            return;
        }

        bool sawTouch = false;
        seenTouchIds.Clear();

        var ts = Touchscreen.current;
        if (ts != null)
        {
            foreach (var t in ts.touches)
            {
                if (t == null) continue;
                UnityEngine.InputSystem.TouchPhase phase = t.phase.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.None) continue;

                int id = t.touchId.ReadValue();
                Vector2 pos = t.position.ReadValue();
                seenTouchIds.Add(id);
                sawTouch = true;

                if (phase == UnityEngine.InputSystem.TouchPhase.Began) PointerDown(id, pos);
                else if (phase == UnityEngine.InputSystem.TouchPhase.Ended || phase == UnityEngine.InputSystem.TouchPhase.Canceled) PointerUp(id);
                else PointerMove(id, pos);
            }
        }

        // Safety: drop touch pointers that the device stopped reporting (for example an interrupted gesture).
        for (int i = pointers.Count - 1; i >= 0; i--)
        {
            int id = pointers[i].id;
            if (id >= 0 && !seenTouchIds.Contains(id)) PointerUp(id);
        }

        // In the Editor and on desktop the mouse can work the controls while the UI is shown,
        // so the layout can be tested without a touchscreen.
        if (!Application.isMobilePlatform && !sawTouch && Mouse.current != null)
        {
            var mb = Mouse.current.leftButton;
            Vector2 mpos = Mouse.current.position.ReadValue();
            if (mb.wasPressedThisFrame) PointerDown(MousePointerId, mpos);
            else if (mb.isPressed) PointerMove(MousePointerId, mpos);
            if (mb.wasReleasedThisFrame) PointerUp(MousePointerId);
        }
    }

    private void PointerDown(int id, Vector2 pos)
    {
        if (FindPointer(id) != null) return;
        // Leave the small PHONE / PAUSE quick buttons to the menu system.
        if (MenuSystem.HudButtonsContain(pos)) return;

        // 1. Buttons first.
        TouchButton hit = HitTestButton(pos);
        if (hit != null)
        {
            if (hit.pointerId == NoPointer)
            {
                hit.pointerId = id;
                pointers.Add(new PointerState { id = id, role = PointerRole.Button, button = hit, lastPos = pos });
                if (hit == jumpButton) MobileTouchInput.PressJump();
                else if (hit == carButton)
                {
                    // Driving: EXIT always works (moving or stopped). On foot: context action.
                    if (car != null && car.DrivenByPlayer) MobileTouchInput.PressExit();
                    else MobileTouchInput.PressInteract();
                }
            }
            return;
        }

        // 2. Lower corner zone (left by default, right when mirrored): virtual joystick.
        if (pos.y <= joystickZoneTop && (mirrored ? pos.x >= joystickZoneLeft : pos.x <= joystickZoneRight))
        {
            if (joystickPointerId == NoPointer)
            {
                joystickPointerId = id;
                pointers.Add(new PointerState { id = id, role = PointerRole.Joystick, lastPos = pos });
                UpdateJoystick(pos);
            }
            return;
        }

        // 3. Free screen area (right side and top): drag to look around.
        pointers.Add(new PointerState { id = id, role = PointerRole.Look, lastPos = pos });
    }

    private void PointerMove(int id, Vector2 pos)
    {
        PointerState p = FindPointer(id);
        if (p == null) return;

        if (p.role == PointerRole.Joystick)
        {
            UpdateJoystick(pos);
        }
        else if (p.role == PointerRole.Look)
        {
            Vector2 delta = pos - p.lastPos;
            if (delta.sqrMagnitude > 0f)
                MobileTouchInput.AddLook(delta / Mathf.Max(scaleFactor, 0.0001f));
        }
        p.lastPos = pos;
    }

    private void PointerUp(int id)
    {
        PointerState p = FindPointer(id);
        if (p == null) return;

        if (p.role == PointerRole.Button && p.button != null && p.button.pointerId == id)
        {
            p.button.pointerId = NoPointer;
        }
        else if (p.role == PointerRole.Joystick && joystickPointerId == id)
        {
            joystickPointerId = NoPointer;
            joystickRaw = Vector2.zero;
        }
        pointers.Remove(p);
    }

    private PointerState FindPointer(int id)
    {
        for (int i = 0; i < pointers.Count; i++)
            if (pointers[i].id == id) return pointers[i];
        return null;
    }

    private TouchButton HitTestButton(Vector2 pos)
    {
        TouchButton best = null;
        float bestDist = float.MaxValue;
        CheckHit(jumpButton, pos, ref best, ref bestDist);
        CheckHit(carButton, pos, ref best, ref bestDist);
        CheckHit(gasButton, pos, ref best, ref bestDist);
        CheckHit(brakeButton, pos, ref best, ref bestDist);
        CheckHit(handbrakeButton, pos, ref best, ref bestDist);
        CheckHit(fireButton, pos, ref best, ref bestDist);
        CheckHit(aimButton, pos, ref best, ref bestDist);
        CheckHit(reloadButton, pos, ref best, ref bestDist);
        CheckHit(switchButton, pos, ref best, ref bestDist);
        CheckHit(hornButton, pos, ref best, ref bestDist);
        return best;
    }

    private static void CheckHit(TouchButton b, Vector2 pos, ref TouchButton best, ref float bestDist)
    {
        if (b == null || !b.visible) return;
        float dist = Vector2.Distance(pos, b.screenCenter);
        if (dist <= b.screenRadius * 1.12f && dist < bestDist)
        {
            best = b;
            bestDist = dist;
        }
    }

    private void UpdateJoystick(Vector2 pos)
    {
        float radiusScreen = Mathf.Max(1f, InputRadius * touchScale * scaleFactor);
        Vector2 raw = (pos - joystickCenter) / radiusScreen;
        float mag = raw.magnitude;
        if (mag > 1f) raw /= mag;
        joystickRaw = raw;
    }

    private void ReleaseAllPointers()
    {
        pointers.Clear();
        joystickPointerId = NoPointer;
        joystickRaw = Vector2.zero;
        if (jumpButton != null) jumpButton.pointerId = NoPointer;
        if (carButton != null) carButton.pointerId = NoPointer;
        if (gasButton != null) gasButton.pointerId = NoPointer;
        if (brakeButton != null) brakeButton.pointerId = NoPointer;
        if (handbrakeButton != null) handbrakeButton.pointerId = NoPointer;
        if (fireButton != null) fireButton.pointerId = NoPointer;
        if (aimButton != null) aimButton.pointerId = NoPointer;
        if (reloadButton != null) reloadButton.pointerId = NoPointer;
        if (switchButton != null) switchButton.pointerId = NoPointer;
        if (hornButton != null) hornButton.pointerId = NoPointer;
    }

    // ---------------------------------------------------------------- mode / values / visuals

    private void UpdateMode()
    {
        bool nowDriving = car != null && car.Driven;
        if (nowDriving != driving) SetDrivingState(nowDriving);
    }

    private void SetDrivingState(bool nowDriving)
    {
        driving = nowDriving;
        // On foot: FIRE / AIM / SWITCH / RELOAD / JUMP and ENTER (above JUMP).
        // In the car: GAS / BRAKE / HAND BRAKE / ENTER-EXIT (above GAS).
        SetButtonVisible(jumpButton, !driving);
        SetButtonVisible(fireButton, !driving);
        SetButtonVisible(aimButton, !driving);
        SetButtonVisible(reloadButton, !driving);
        SetButtonVisible(switchButton, !driving);
        SetButtonVisible(gasButton, driving);
        SetButtonVisible(brakeButton, driving);
        SetButtonVisible(handbrakeButton, driving);
        SetButtonVisible(hornButton, driving);
        PlaceButton(carButton, driving ? carSlotPos : enterFootSlotPos);
        if (built) ApplyLayout();      // v0.4.1: compact, see-through driving layout
    }

    /// <summary>Puts a button at a corner slot (x = distance from the side edge), flipped when mirrored.</summary>
    private void PlaceButton(TouchButton b, Vector2 slot)
    {
        if (b == null) return;
        b.slotOffset = new Vector2(Mathf.Abs(slot.x), slot.y);
        // v0.4.1: while driving the pedal cluster is smaller and tucked closer into the corner.
        float k = driving ? 0.80f : 1f;
        b.root.anchoredPosition = new Vector2((mirrored ? 1f : -1f) * b.slotOffset.x * k, b.slotOffset.y * k);
    }

    /// <summary>Applies the Settings touch size and left / right handed layout to the whole control set.</summary>
    private void ApplyLayout()
    {
        if (!built) return;
        touchScale = Mathf.Clamp(GameSettings.TouchScale, 0.85f, 1.30f);
        mirrored = GameSettings.TouchLayout == 1;

        joystickRoot.anchorMin = joystickRoot.anchorMax = mirrored ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
        float jDrive = driving ? 0.80f : 1f;
        float jx = Margin + JoystickRadius * jDrive;
        joystickRoot.anchoredPosition = new Vector2(mirrored ? -jx : jx, jx);
        joystickRoot.localScale = new Vector3(touchScale * jDrive, touchScale * jDrive, 1f);

        Vector2 anchor = mirrored ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
        ApplyButtonLayout(jumpButton, anchor);
        ApplyButtonLayout(carButton, anchor);
        ApplyButtonLayout(gasButton, anchor);
        ApplyButtonLayout(brakeButton, anchor);
        ApplyButtonLayout(handbrakeButton, anchor);
        ApplyButtonLayout(fireButton, anchor);
        ApplyButtonLayout(aimButton, anchor);
        ApplyButtonLayout(reloadButton, anchor);
        ApplyButtonLayout(switchButton, anchor);
        ApplyButtonLayout(hornButton, anchor);

        Canvas.ForceUpdateCanvases();
        RefreshGeometry();
    }

    private void ApplyButtonLayout(TouchButton b, Vector2 anchor)
    {
        if (b == null) return;
        b.root.anchorMin = b.root.anchorMax = anchor;
        PlaceButton(b, b.slotOffset);
        float bs = touchScale * (driving ? 0.72f : 1f);
        b.root.localScale = new Vector3(bs, bs, 1f);
        b.radius = b.baseDiameter * 0.5f * bs;
    }

    private void SetButtonVisible(TouchButton b, bool visible)
    {
        if (b == null || b.visible == visible) return;
        b.visible = visible;
        if (b.root.gameObject.activeSelf != visible) b.root.gameObject.SetActive(visible);
        if (!visible) ReleaseButton(b);
    }

    private void ReleaseButton(TouchButton b)
    {
        if (b.pointerId == NoPointer) return;
        PointerState p = FindPointer(b.pointerId);
        if (p != null) pointers.Remove(p);
        b.pointerId = NoPointer;
    }

    private void ApplyInputs()
    {
        if (!uiActive)
        {
            MobileTouchInput.Active = false;
            return;
        }

        bool stickHeld = joystickPointerId != NoPointer;
        Vector2 raw = stickHeld ? joystickRaw : Vector2.zero;
        Vector2 move = Vector2.zero;
        float steer = 0f;
        bool run = false;

        if (!driving)
        {
            float mag = Mathf.Clamp01(raw.magnitude);
            if (mag > StickDeadzone)
            {
                float strength = Mathf.Clamp01((mag - StickDeadzone) / (RunThreshold - StickDeadzone));
                move = (raw / mag) * strength;
                run = mag >= RunThreshold;
            }
        }
        else
        {
            float ax = Mathf.Abs(raw.x);
            if (ax > SteerDeadzone)
            {
                float strength = Mathf.Clamp01((ax - SteerDeadzone) / (0.92f - SteerDeadzone));
                steer = Mathf.Sign(raw.x) * strength;
            }
        }

        MobileTouchInput.Active = true;
        MobileTouchInput.Move = move;
        MobileTouchInput.Run = run;
        MobileTouchInput.Steer = steer;
        MobileTouchInput.Throttle = driving && gasButton.pointerId != NoPointer ? 1f : 0f;
        MobileTouchInput.Brake = driving && brakeButton.pointerId != NoPointer ? 1f : 0f;
        MobileTouchInput.Handbrake = driving && handbrakeButton.pointerId != NoPointer;
        MobileTouchInput.Aim = !driving && aimButton.pointerId != NoPointer;
        MobileTouchInput.Fire = !driving && fireButton.pointerId != NoPointer;
        MobileTouchInput.Reload = !driving && reloadButton.pointerId != NoPointer;
        MobileTouchInput.SwitchWeapon = !driving && switchButton.pointerId != NoPointer;
        MobileTouchInput.Horn = driving && hornButton.pointerId != NoPointer;
        MobileTouchInput.SuppressMouseLook = pointers.Count > 0;
    }

    private void UpdateVisuals()
    {
        if (!built) return;

        // Joystick
        bool stickHeld = joystickPointerId != NoPointer;
        Vector2 raw = stickHeld ? joystickRaw : Vector2.zero;
        knobRect.anchoredPosition = driving ? new Vector2(raw.x * KnobTravel, 0f) : raw * KnobTravel;

        bool running = !driving && MobileTouchInput.Run;
        SetText(joystickLabel, driving ? "STEER" : (running ? "RUN" : "MOVE"));
        // v0.4.1: the driving controls are translucent so the road ahead stays readable.
        joystickBaseFill.color = driving
            ? new Color(FillColor.r, FillColor.g, FillColor.b, stickHeld ? 0.30f : 0.22f)
            : new Color(FillColor.r, FillColor.g, FillColor.b, stickHeld ? 0.50f : 0.40f);
        joystickBaseRing.color = driving
            ? new Color(1f, 1f, 1f, stickHeld ? 0.64f : 0.42f)
            : new Color(1f, 1f, 1f, stickHeld ? 0.80f : 0.58f);
        knobFill.color = running
            ? new Color(AccentRun.r, AccentRun.g, AccentRun.b, 0.96f)
            : new Color(0.93f, 0.97f, 1f, driving ? (stickHeld ? 0.82f : 0.58f) : (stickHeld ? 0.94f : 0.80f));
        knobRing.color = running
            ? new Color(1f, 1f, 1f, 0.95f)
            : new Color(AccentJump.r, AccentJump.g, AccentJump.b, driving ? 0.72f : 0.95f);
        joystickLabel.color = running ? new Color(1f, 0.62f, 0.82f, 1f) : new Color(1f, 1f, 1f, driving ? 0.62f : 0.78f);

        // Enter / Exit button: lights up when the action will work (same rules as the E key).
        if (driving)
        {
            // The exit button always works while driving, even at speed.
            carButton.dimmed = false;
            SetText(carButton.label, "EXIT");
        }
        else
        {
            string action = ShopSystem.Instance != null ? ShopSystem.Instance.ActionLabel : "";
            bool canEnter = player != null && player.CanEnterCar;
            bool jack = canEnter && player.NearDriverCar;
            string markerPrompt = WorldMarkers.Instance != null ? WorldMarkers.Instance.CurrentPrompt : "";
            string missionPrompt = MissionSystem.Instance != null ? MissionSystem.Instance.CurrentPrompt : "";
            if (action.Length > 0)
            {
                carButton.dimmed = false;
                SetText(carButton.label, action);
            }
            else if (canEnter)
            {
                carButton.dimmed = false;
                SetText(carButton.label, jack ? "JACK" : "ENTER");
            }
            else if (markerPrompt.Length > 0)
            {
                carButton.dimmed = false;
                SetText(carButton.label, "USE");
            }
            else if (missionPrompt.Length > 0)
            {
                carButton.dimmed = false;
                SetText(carButton.label, "MISSIONS");
            }
            else
            {
                carButton.dimmed = true;
                SetText(carButton.label, "ENTER\n<size=15>GET CLOSER</size>");
            }
        }

        UpdateButton(jumpButton);
        UpdateButton(carButton);
        UpdateButton(gasButton);
        UpdateButton(brakeButton);
        UpdateButton(handbrakeButton);
        UpdateButton(fireButton);
        UpdateButton(aimButton);
        UpdateButton(reloadButton);
        UpdateButton(switchButton);
        UpdateButton(hornButton);
    }

    private void UpdateButton(TouchButton b)
    {
        if (b == null || !b.visible) return;

        bool pressed = b.pointerId != NoPointer;
        Color fill, ring, text;
        if (b.dimmed)
        {
            fill = new Color(FillColor.r, FillColor.g, FillColor.b, 0.26f);
            ring = new Color(1f, 1f, 1f, 0.22f);
            text = new Color(1f, 1f, 1f, 0.44f);
        }
        else if (pressed)
        {
            fill = new Color(b.accent.r, b.accent.g, b.accent.b, 0.90f);
            ring = new Color(1f, 1f, 1f, 0.98f);
            text = Color.white;
        }
        else if (driving)
        {
            // v0.4.1: see-through driving buttons.
            fill = new Color(FillColor.r, FillColor.g, FillColor.b, 0.30f);
            ring = new Color(1f, 1f, 1f, 0.46f);
            text = new Color(1f, 1f, 1f, 0.84f);
        }
        else
        {
            fill = FillColor;
            ring = new Color(1f, 1f, 1f, 0.72f);
            text = TextColor;
        }

        b.fill.color = fill;
        b.ring.color = ring;
        b.label.color = text;

        float s = (pressed && !b.dimmed ? 0.94f : 1f) * touchScale * (driving ? 0.72f : 1f);
        if (!Mathf.Approximately(b.root.localScale.x, s)) b.root.localScale = new Vector3(s, s, 1f);
    }

    private static void SetText(Text label, string value)
    {
        if (label != null && label.text != value) label.text = value;
    }

    // ---------------------------------------------------------------- runtime UI build

    private void Build()
    {
        built = true;

        circleFillTex = CreateDiscTexture(DiscSize, false);
        circleRingTex = CreateDiscTexture(DiscSize, true);
        circleFill = Sprite.Create(circleFillTex, new Rect(0f, 0f, DiscSize, DiscSize), new Vector2(0.5f, 0.5f), 100f);
        circleRing = Sprite.Create(circleRingTex, new Rect(0f, 0f, DiscSize, DiscSize), new Vector2(0.5f, 0.5f), 100f);
        circleFill.name = "TouchCircleFill";
        circleRing.name = "TouchCircleRing";

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Segoe UI" }, 32);

        var canvasGo = new GameObject("TouchCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;

        var safeGo = new GameObject("SafeArea", typeof(RectTransform));
        safeGo.transform.SetParent(canvasGo.transform, false);
        safeArea = (RectTransform)safeGo.transform;
        safeArea.anchorMin = Vector2.zero;
        safeArea.anchorMax = Vector2.one;
        safeArea.offsetMin = Vector2.zero;
        safeArea.offsetMax = Vector2.zero;

        // ---- left joystick (move / run on foot, steer in the car)
        float joyCenter = Margin + JoystickRadius;
        joystickRoot = CreateRect("Joystick", safeArea, new Vector2(0f, 0f), new Vector2(joyCenter, joyCenter), JoystickDiameter);
        joystickBaseFill = CreateImage(joystickRoot, "Fill", circleFill, new Color(FillColor.r, FillColor.g, FillColor.b, 0.40f));
        joystickBaseRing = CreateImage(joystickRoot, "Ring", circleRing, new Color(1f, 1f, 1f, 0.58f));

        knobRect = CreateRect("Knob", joystickRoot, new Vector2(0.5f, 0.5f), Vector2.zero, KnobDiameter);
        knobFill = CreateImage(knobRect, "Fill", circleFill, new Color(0.93f, 0.97f, 1f, 0.80f));
        knobRing = CreateImage(knobRect, "Ring", circleRing, AccentJump);

        joystickLabel = CreateLabel(joystickRoot, "JoystickLabel", "MOVE", 26, new Color(1f, 1f, 1f, 0.78f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(280f, 38f));

        // ---- right-hand action cluster (anchored to the bottom-right safe corner), laid out like the reference HUD.
        // Bottom row (driving): HORN / NITRO, BRAKE / REVERSE, ACCELERATE. Above: CAMERA slot (FIRE on foot),
        // SHOOT / FIRE, HANDBRAKE, ENTER / EXIT VEHICLE.
        Vector2 br = new Vector2(1f, 0f);
        float gasD = 216f, brakeD = 176f, smallD = 150f, carD = 156f;
        Vector2 mainSlot = new Vector2(-(Margin + gasD * 0.5f), Margin + gasD * 0.5f);
        Vector2 brakeSlot = new Vector2(-(Margin + gasD + ButtonGap + brakeD * 0.5f), Margin + brakeD * 0.5f);
        Vector2 switchSlot = new Vector2(-(Margin + gasD + ButtonGap + brakeD + 16f + smallD * 0.5f), Margin + smallD * 0.5f);
        Vector2 handbrakeSlot = new Vector2(brakeSlot.x, Margin + brakeD + ButtonGap + smallD * 0.5f);
        // v0.3.2: EXIT sits in the right-hand column above HAND BRAKE (like the reference HUD), with room at 130 % size.
        Vector2 carSlot = new Vector2(handbrakeSlot.x, handbrakeSlot.y + (smallD + carD) * 0.5f + 48f);
        Vector2 enterSlot = new Vector2(mainSlot.x, carSlot.y + carD + ButtonGap + carD * 0.5f);
        // On foot: SHOOT / FIRE big at the bottom, AIM above-left, RELOAD further left, JUMP right of FIRE,
        // WEAPON WHEEL left of JUMP, SPRINT by pushing the stick and a small JUMP icon in the corner.
        Vector2 jumpSlot = brakeSlot;                 // on foot: JUMP sits left of SHOOT / FIRE
        // v0.3.2: on foot ENTER / USE sits above RELOAD in the cluster, not in the bottom centre over the mission prompt.
        Vector2 footEnterSlot = new Vector2(switchSlot.x, handbrakeSlot.y);

        mainSlotPos = mainSlot;
        carSlotPos = carSlot;
        enterFootSlotPos = footEnterSlot;

        jumpButton = CreateButton("JumpButton", br, jumpSlot, brakeD, "JUMP", AccentJump, 32);
        gasButton = CreateButton("GasButton", br, mainSlot, gasD, "ACCELERATE", AccentGas, 32);
        carButton = CreateButton("CarButton", br, enterSlot, carD, "ENTER / EXIT\n<size=15>VEHICLE</size>", AccentCar, 26);
        brakeButton = CreateButton("BrakeButton", br, brakeSlot, brakeD, "BRAKE\n<size=17>REVERSE</size>", AccentBrake, 32);
        handbrakeButton = CreateButton("HandbrakeButton", br, handbrakeSlot, smallD, "HANDBRAKE", AccentHandbrake, 24);
        fireButton = CreateButton("FireButton", br, mainSlot, gasD, "SHOOT / FIRE", AccentFire, 32);
        aimButton = CreateButton("AimButton", br, handbrakeSlot, smallD, "AIM", AccentAim, 30);
        reloadButton = CreateButton("ReloadButton", br, switchSlot, smallD, "RELOAD", AccentReload, 26);
        // v0.3.2: on foot the WEAPON WHEEL sits above AIM (same slot as EXIT while driving), clear of the HUD cards.
        switchButton = CreateButton("SwitchButton", br, carSlot, carD, "WEAPON\nWHEEL", AccentSwitch, 24);
        hornButton = CreateButton("HornButton", br, switchSlot, smallD, "HORN\n<size=15>NITRO</size>", AccentJump, 28);

        SetButtonVisible(gasButton, false);
        SetButtonVisible(brakeButton, false);
        SetButtonVisible(handbrakeButton, false);
        SetButtonVisible(fireButton, false);
        SetButtonVisible(aimButton, false);
        SetButtonVisible(reloadButton, false);
        SetButtonVisible(switchButton, false);
        SetButtonVisible(hornButton, false);

        // v0.3.5: the old "TOUCH CONTROLS TEST - F2 TOGGLES ..." debug line is removed from the HUD.
    }

    private TouchButton CreateButton(string name, Vector2 anchor, Vector2 anchoredPos, float diameter, string text, Color accent, int fontSize)
    {
        var b = new TouchButton();
        b.accent = accent;
        b.radius = diameter * 0.5f;
        b.baseDiameter = diameter;
        b.slotOffset = new Vector2(Mathf.Abs(anchoredPos.x), anchoredPos.y);
        b.root = CreateRect(name, safeArea, anchor, anchoredPos, diameter);
        b.fill = CreateImage(b.root, "Fill", circleFill, FillColor);
        // Glass look like the reference HUD: dark translucent disc with a thin bright white ring and a soft accent edge.
        b.ring = CreateImage(b.root, "Ring", circleRing, new Color(1f, 1f, 1f, 0.72f));
        var accentRing = CreateImage(b.root, "AccentRing", circleRing, new Color(accent.r, accent.g, accent.b, 0.35f));
        accentRing.rectTransform.localScale = Vector3.one * 0.93f;
        b.label = CreateLabel(b.root, "Label", text, fontSize, TextColor, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        var lrt = (RectTransform)b.label.transform;
        float pad = diameter * 0.12f;
        lrt.offsetMin = new Vector2(pad, pad);
        lrt.offsetMax = new Vector2(-pad, -pad);
        return b;
    }

    private static RectTransform CreateRect(string name, Transform parent, Vector2 anchor, Vector2 anchoredPos, float size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(size, size);
        return rt;
    }

    private static Image CreateImage(RectTransform parent, string name, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Simple;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Text CreateLabel(Transform parent, string name, string text, int fontSize, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.text = text;
        t.raycastTarget = false;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = 0.9f;
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
        sh.effectDistance = new Vector2(0f, -2f);
        return t;
    }

    private static Texture2D CreateDiscTexture(int size, bool ring)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = ring ? "TouchCircleRingTex" : "TouchCircleFillTex";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;

        float c = (size - 1) * 0.5f;
        float outer = size * 0.5f - 3f;
        float thickness = size * 0.065f;
        float aa = 1.6f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((outer - d) / aa + 0.5f);
                if (ring)
                {
                    float inner = outer - thickness;
                    a *= Mathf.Clamp01((d - inner) / aa + 0.5f);
                }
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}

/// <summary>
/// Creates the touch controls automatically after the scene loads, so the existing Vice City scene
/// needs no rebuild. Scenes without the player or the car are left alone.
/// </summary>
public static class TouchControlsBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnAfterSceneLoad()
    {
        TryCreate();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreate();
    }

    private static void TryCreate()
    {
        if (UnityEngine.Object.FindAnyObjectByType<MobileTouchControls>() != null) return;
        if (UnityEngine.Object.FindAnyObjectByType<PlayerController>() == null &&
            UnityEngine.Object.FindAnyObjectByType<CarController>() == null) return;
        var go = new GameObject("Mobile Touch Controls (Runtime)");
        go.AddComponent<MobileTouchControls>();
    }
}
