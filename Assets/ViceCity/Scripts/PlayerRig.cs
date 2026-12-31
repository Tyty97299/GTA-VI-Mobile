using UnityEngine;

/// <summary>
/// v0.3.4: drives the rigged player character (Animator + ThirdPerson.controller from the
/// imported humanoid pack). PlayerController calls SetMotion every frame instead of the old
/// limb-swing animation. No per-frame allocations.
/// v0.3.6: the locomotion blend and the playback speed follow the real ground speed, scaled
/// against the stride of the Walk_N (1.746 m/s) and Run_N (4.540 m/s) clips, so the feet stay
/// planted at every speed.
/// </summary>
public class PlayerRig : MonoBehaviour
{
    public Animator animator;
    public float walkBlend = 2.2f;
    public float runBlend = 6f;
    public float blendSmooth = 10f;
    /// <summary>Ground speed of the Walk_N clip at playback speed 1, measured from its foot stride.</summary>
    public float walkClipSpeed = 1.746f;
    /// <summary>Ground speed of the Run_N clip at playback speed 1, measured from its foot stride.</summary>
    public float runClipSpeed = 4.54f;

    /// <summary>Right hand bone of the rig (null when the rig has no such bone).</summary>
    public Transform rightHand { get; private set; }

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
    private static readonly int GroundedId = Animator.StringToHash("Grounded");
    private static readonly int FreeFallId = Animator.StringToHash("FreeFall");
    private static readonly int JumpId = Animator.StringToHash("Jump");
    private static readonly int IdleStateHash = Animator.StringToHash("Idle Walk Run Blend");

    private float smoothedSpeed;    // real planar speed in m/s (speed-matched mode)
    private float smoothedBlend;    // legacy 0..6 blend value (no speed supplied)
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
        ResolveAimBones();
        PedPalette.EnableAssetFill(gameObject);   // v0.4.1: turn the self-fill emission back on after the asset reload
    }

    // v0.3.6: procedural aim pose for the humanoid rig. The old limb rig raised the arms while
    // aiming; after the animator swap that code was no longer reached. The two arm chains are
    // now pointed at the aim point after the animator update, so aiming raises the pistol arm.
    private Transform aimUpperR, aimLowerR, aimHandR, aimUpperL, aimLowerL, aimHandL;
    private bool hasAimBones;
    private Vector3 aimPoint;

    private void ResolveAimBones()
    {
        if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.isHuman) return;
        aimUpperR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        aimLowerR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        aimHandR = animator.GetBoneTransform(HumanBodyBones.RightHand);
        aimUpperL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        aimLowerL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        aimHandL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
        hasAimBones = aimUpperR != null && aimLowerR != null && aimHandR != null && aimUpperL != null && aimLowerL != null && aimHandL != null;
    }

    private static void PointSegment(Transform bone, Transform child, Vector3 target)
    {
        Vector3 cur = child.position - bone.position;
        Vector3 want = target - bone.position;
        if (cur.sqrMagnitude < 0.000001f || want.sqrMagnitude < 0.000001f) return;
        bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
    }

    private void LateUpdate()
    {
        if (!aiming || !hasAimBones) return;
        Vector3 target = aimPoint;
        if (target.sqrMagnitude < 0.0001f) target = transform.position + transform.forward * 5f + Vector3.up * 1.4f;
        if ((target - aimUpperR.position).sqrMagnitude < 0.04f) return;
        PointSegment(aimUpperR, aimLowerR, target);
        PointSegment(aimLowerR, aimHandR, target);
        Vector3 support = aimHandR.position + transform.forward * 0.45f;
        PointSegment(aimUpperL, aimLowerL, support);
        PointSegment(aimLowerL, aimHandL, support);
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

    /// <summary>Called by PlayerController while on foot. moveAmount is 0..1, running selects the run blend.
    /// realSpeed is the real planar speed in m/s. When it is 0 or more, the blend tree position and the
    /// playback speed are derived from the clip stride so the feet match the ground.</summary>
    public void SetMotion(float moveAmount, bool running, bool grounded, bool jumped, float realSpeed = -1f)
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        float dt = Time.deltaTime;
        if (realSpeed >= 0f)
        {
            float goal = Mathf.Max(0f, realSpeed);
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, goal, 1f - Mathf.Exp(-blendSmooth * dt));
            if (smoothedSpeed < 0.03f && goal <= 0f) smoothedSpeed = 0f;

            // Blend tree thresholds: 0 = Idle, 2 = Walk_N, 6 = Run_N. Below the walk clip speed the
            // blend position rises linearly so the walk weight equals speed / walk clip speed.
            float s = smoothedSpeed;
            float blend;
            float rate;
            if (s <= walkClipSpeed)
            {
                blend = walkClipSpeed > 0.01f ? 2f * (s / walkClipSpeed) : 0f;
                rate = 1f;
            }
            else if (s <= runClipSpeed)
            {
                blend = Mathf.Lerp(2f, 6f, (s - walkClipSpeed) / Mathf.Max(runClipSpeed - walkClipSpeed, 0.01f));
                rate = 1f;
            }
            else
            {
                blend = 6f;
                rate = s / Mathf.Max(runClipSpeed, 0.01f);
            }
            animator.SetFloat(SpeedId, blend);
            animator.SetFloat(MotionSpeedId, rate);
        }
        else
        {
            float target = moveAmount <= 0.05f ? 0f : (running ? runBlend : walkBlend) * Mathf.Clamp01(moveAmount + 0.15f);
            if (aiming) target *= 0.65f;
            smoothedBlend = Mathf.Lerp(smoothedBlend, target, 1f - Mathf.Exp(-blendSmooth * dt));
            if (smoothedBlend < 0.02f && target <= 0f) smoothedBlend = 0f;
            animator.SetFloat(SpeedId, smoothedBlend);
            animator.SetFloat(MotionSpeedId, 1f);
        }
        animator.SetBool(GroundedId, grounded);
        animator.SetBool(FreeFallId, !grounded);
        if (jumped) animator.SetTrigger(JumpId);
    }

    /// <summary>Aim pose hook used by WeaponSystem through PlayerController.</summary>
    public void SetAim(bool aim)
    {
        aiming = aim;
    }

    /// <summary>Aim pose with the world point the weapon is aimed at.</summary>
    public void SetAim(bool aim, Vector3 worldPoint)
    {
        aiming = aim;
        if (aim) aimPoint = worldPoint;
    }

    // Animation events that are baked into the imported locomotion clips. They are kept as empty
    // hooks so the clips do not log "no receiver" warnings every step.
    private void OnFootstep() { }
    private void OnLand() { }

    /// <summary>Stops motion blending and returns the rig to its idle state
    /// (called when the player enters or exits a car, so no jump or fall state sticks).</summary>
    public void ResetMotion()
    {
        smoothedSpeed = 0f;
        smoothedBlend = 0f;
        aiming = false;
        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.SetFloat(SpeedId, 0f);
            animator.SetFloat(MotionSpeedId, 1f);
            animator.SetBool(FreeFallId, false);
            animator.SetBool(GroundedId, true);
            animator.ResetTrigger(JumpId);
            animator.Play(IdleStateHash, 0, 0f);
        }
    }
}
