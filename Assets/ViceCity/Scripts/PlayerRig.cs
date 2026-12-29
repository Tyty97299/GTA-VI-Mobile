using UnityEngine;

/// <summary>
/// v0.3.4: drives the rigged player character (Animator + ThirdPerson.controller from the
/// imported humanoid pack). PlayerController calls SetMotion every frame instead of the old
/// limb-swing animation. No per-frame allocations.
/// </summary>
public class PlayerRig : MonoBehaviour
{
    public Animator animator;
    public float walkBlend = 2.2f;
    public float runBlend = 6f;
    public float blendSmooth = 10f;

    /// <summary>Right hand bone of the rig (null when the rig has no such bone).</summary>
    public Transform rightHand { get; private set; }

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int FreeFallId = Animator.StringToHash("FreeFall");
    private static readonly int JumpId = Animator.StringToHash("Jump");

    private float smoothedSpeed;
    private bool aiming;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null) animator = GetComponentInParent<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
        rightHand = FindRightHand(transform);
    }

    private static Transform FindRightHand(Transform root)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform c = root.GetChild(i);
            string n = c.name;
            if (n.IndexOf("RightHand", System.StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Hand_R", System.StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Right_Hand", System.StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("hand_r", System.StringComparison.Ordinal) >= 0)
                return c;
            Transform found = FindRightHand(c);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>Called by PlayerController while on foot. moveAmount is 0..1, running selects the run blend.</summary>
    public void SetMotion(float moveAmount, bool running, bool grounded, bool jumped)
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        float dt = Time.deltaTime;
        float target = moveAmount <= 0.05f ? 0f : (running ? runBlend : walkBlend) * Mathf.Clamp01(moveAmount + 0.15f);
        if (aiming) target *= 0.65f;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, target, 1f - Mathf.Exp(-blendSmooth * dt));
        if (smoothedSpeed < 0.02f && target <= 0f) smoothedSpeed = 0f;
        animator.SetFloat(SpeedId, smoothedSpeed);
        animator.SetFloat(MotionSpeedId, 1f);
        animator.SetBool(GroundedId, grounded);
        animator.SetBool(FreeFallId, !grounded);
        if (jumped) animator.SetTrigger(JumpId);
    }

    /// <summary>Aim pose hook used by WeaponSystem through PlayerController.</summary>
    public void SetAim(bool aim)
    {
        aiming = aim;
    }

    // Animation events that are baked into the imported locomotion clips. They are kept as empty
    // hooks so the clips do not log "no receiver" warnings every step.
    private void OnFootstep() { }
    private void OnLand() { }

    /// <summary>Stops motion blending (called when the player enters a car).</summary>
    public void ResetMotion()
    {
        smoothedSpeed = 0f;
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetFloat(SpeedId, 0f);
            animator.SetBool(FreeFallId, false);
            animator.SetBool(GroundedId, true);
        }
    }
}
