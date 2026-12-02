using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Explicit character-specific controller for Zaphire.
/// Duck/slide movement + collider logic live on <see cref="PlayerController"/> (shared by all characters).
/// </summary>
public class ZaphirePlayerController : PlayerController
{
    [Header("Zaphire fall")]
    public float fallAnimVelocityThreshold = -0.05f;

    [Header("Zaphire forward-half collider (physics + hurt)")]
    [Tooltip("Full conceptual Run width. Only the forward-facing 50% is applied as the real BoxCollider2D.")]
    public float runForwardFullWidth = 3.2f;
    [Tooltip("Full conceptual Jump / Jump Shoot width. Forward-facing 50% only.")]
    public float jumpForwardFullWidth = 2.5f;
    [Tooltip("Full conceptual Fall / Falling while shooting width. Forward-facing 50% only.")]
    public float fallForwardFullWidth = 2.5f;
    public string runAnimatorStateName = "Run";
    public string runShootAnimatorStateName = "Zaphire shoot while running";
    public string jumpAnimatorStateName = "Jump";
    public string jumpShootAnimatorStateName = "Jump Shoot";
    public string fallAnimatorStateName = "Fall";
    public string fallShootAnimatorStateName = "Falling while shooting";
    [Tooltip("Grounded Volt Bang animator state name.")]
    public string voltBangAnimatorStateName = "volt bang";
    [Tooltip("Air Volt Bang animator state name.")]
    public string voltBangAirAnimatorStateName = "volt bang in air";

    [Header("Zaphire wall cling (Mega Man X style)")]
    [Tooltip("Optional. Auto-finds child named \"Wall Check\" if empty.")]
    public Transform wallCheck;
    public float wallCheckRadius = 0.4f;
    [Tooltip("Layers treated as clingable walls (defaults to the Wall layer if empty).")]
    public LayerMask wallLayer;
    [Tooltip("Hold toward the wall at least this hard to start/keep clinging.")]
    public float wallClingInputThreshold = 0.35f;
    [Tooltip("Constant downward slide speed while clinging (Mega Man X).")]
    public float wallSlideSpeed = 3.5f;
    [Tooltip("Only START a cling while vertical speed is at or below this (0 = falling/apex only). Stops rise-into-wall flip/regrab loops.")]
    public float wallClingAcquireMaxYVelocity = 0.1f;
    [Tooltip("Horizontal kick away from the wall on wall jump (Mega Man X needs a strong kick for top mounts).")]
    public float wallJumpHorizontalForce = 28f;
    [Tooltip("Upward impulse on wall jump. Higher than normal jumpForce for more air time.")]
    public float wallJumpVerticalForce = 62f;
    [Tooltip("Time after wall jump before re-clinging the SAME wall (opposite wall can still be grabbed).")]
    public float wallClingRegrabLockout = 0.32f;
    public string wallClingAnimatorStateName = "Zaphire wall cling";
    public string wallClingShootAnimatorStateName = "Zaphire shooting while wall clinging";

    [Header("Zaphire charge auras (Visual Effect Spawner children)")]
    public GameObject healCoreAuraVisual;
    public GameObject powerCoreAuraBottomVisual;
    public GameObject powerCoreAuraTopVisual;
    public GameObject fingerBlastAuraVisual;
    public GameObject stunnedSparksVisual;
    public int chargeAuraSortingOrderOffset = 1;
    [Tooltip("Local offset on FirePoint 2 for the finger blast. Zero = centered on the muzzle.")]
    public Vector3 fingerBlastFirePointLocalOffset = Vector3.zero;
    [Tooltip("Extra distance ahead of FirePoint 2 in facing direction. Keep 0 to stay centered on the firepoint.")]
    public float fingerBlastForwardFromFirePoint = 0f;
    [Tooltip("If true, auto-computes finger blast local offset from the prefab authored pose (usually leave off so blast stays on FirePoint 2).")]
    public bool autoComputeFingerBlastFirePointOffset = false;
    [Tooltip("How far heal/power charge auras sit ahead of Zaphire in the facing direction.")]
    public float chargeAuraForwardOffset = 0.35f;
    [Tooltip("Extra forward nudge for stun sparks only when facing right (left uses chargeAuraForwardOffset alone).")]
    public float stunSparksRightExtraForward = 0.1f;

    [Header("FirePoint 2 left-authored shoot poses (mirrored when facing right)")]
    [Tooltip("Ground shoot FirePoint 2 local pose at shot start (left-facing).")]
    public Vector3 groundShootFirePoint2LeftLocalA = new Vector3(-2.01f, -0.32f, 0f);
    [Tooltip("Ground shoot FirePoint 2 local pose near end of shot (left-facing).")]
    public Vector3 groundShootFirePoint2LeftLocalB = new Vector3(-1.91f, 0.27f, 0f);
    [Tooltip("Seconds after light-attack start to switch from pose A to pose B.")]
    public float groundShootFirePoint2PoseSwitchTime = 0.06666667f;
    [Tooltip("Duck shoot FirePoint 2 local pose (left-facing).")]
    public Vector3 duckShootFirePoint2LeftLocal = new Vector3(-2.52f, -0.87f, 0f);
    [Tooltip("Jump shoot FirePoint 2 local pose (left-facing).")]
    public Vector3 jumpShootFirePoint2LeftLocal = new Vector3(-1.88f, 0.07f, 0f);
    [Tooltip("Falling shoot FirePoint 2 local pose (left-facing).")]
    public Vector3 fallShootFirePoint2LeftLocal = new Vector3(-1.74f, -0.22f, 0f);
    [Tooltip("Wall-cling shoot FirePoint 2 local pose (left-facing).")]
    public Vector3 wallClingShootFirePoint2LeftLocal = new Vector3(-1.43f, -0.18f, 0f);
    [Tooltip("Trapped shoot FirePoint 2 local pose (left-facing).")]
    public Vector3 trappedShootFirePoint2LeftLocal = new Vector3(-1.47f, -0.49f, 0f);
    public string trappedAnimatorStateName = "Zaphire trapped";
    public string trappedShootAnimatorStateName = "Zaphire shooting while trapped";
    [Tooltip("Run-shoot FirePoint 2 key times (seconds into clip, left-facing poses below).")]
    public float[] runShootFirePoint2KeyTimes = { 0f, 0.125f, 0.20833333f, 0.29166666f, 0.375f, 0.5833333f, 0.6666667f };
    [Tooltip("Run-shoot FirePoint 2 left-facing local poses matching runShootFirePoint2KeyTimes.")]
    public Vector3[] runShootFirePoint2LeftLocals =
    {
        new Vector3(-2.12f, -0.11f, 0f),
        new Vector3(-2.04f, -0.18f, 0f),
        new Vector3(-2.14f, -0.43f, 0f),
        new Vector3(-2.06f, -0.13f, 0f),
        new Vector3(-2.09f, -0.07f, 0f),
        new Vector3(-2.09f, -0.21f, 0f),
        new Vector3(-2.05f, -0.17f, 0f),
    };

    bool _vfxRefsResolved;
    bool _wasFalling;
    bool _wasWeakenedPose;
    bool _fingerBlastActive;
    bool _fingerBlastPending;
    bool _vfxFacingInitialized;
    bool _lastVfxFacingRight;
    bool _fingerBlastOffsetReady;
    float _lightAttackStartedAt;

    bool isWallClinging;
    float _wallClingSide; // -1 = wall on left, +1 = wall on right
    float _wallClingLockoutTimer;
    float _wallJumpLockoutSide; // side we jumped from; lockout only blocks regrabbing that side
    bool _wasWallClinging;
    Vector3 _wallCheckLeftLocal;
    bool _wallCheckCached;
    bool _wallClingRaisedCollisionDetection;
    CollisionDetectionMode2D _cachedCollisionDetectionMode;
    bool _runForwardColliderApplied;

    Transform _visualEffectSpawner;
    Vector3 _visualEffectSpawnerLeftLocal;
    bool _visualEffectSpawnerCached;

    Transform _fingerBlastOriginalParent;
    Vector3 _fingerBlastAuthoredLocalPos;
    bool _fingerBlastParentCached;
    Animator _fingerBlastAnimator;

    readonly Dictionary<Transform, Vector3> _vfxAuthoredLocalPos = new Dictionary<Transform, Vector3>();

    protected override void Start()
    {
        base.Start();
        showWeakenedOutline = true;
        if (string.IsNullOrEmpty(slideAnimatorStateName))
            slideAnimatorStateName = "Zaphire Slide";
        if (slideSpeed < 16f)
            slideSpeed = 17.5f;

        ResolveVfxRefs();
        CacheWallCheck();
        PrecomputeFingerBlastFirePointOffsetFromAuthoredPose();
        SetChildVisualActive(healCoreAuraVisual, false);
        SetChildVisualActive(powerCoreAuraBottomVisual, false);
        SetChildVisualActive(powerCoreAuraTopVisual, false);
        SetChildVisualActive(fingerBlastAuraVisual, false);
        SetChildVisualActive(stunnedSparksVisual, false);
    }

    void CacheWallCheck()
    {
        if (wallCheck == null)
            wallCheck = transform.Find("Wall Check");
        if (wallCheck == null)
        {
            _wallCheckCached = false;
            return;
        }
        // Always refresh so Inspector/prefab Wall Check moves apply without a weird stale offset.
        _wallCheckLeftLocal = wallCheck.localPosition;
        _wallCheckCached = true;
        if (wallLayer.value == 0)
            wallLayer = ResolveDefaultWallClingMask();
    }

    void OnDrawGizmosSelected()
    {
        // Scene/Play gizmos: body box (green) + wall-check probes (cyan). No gameplay effect.
        BoxCollider2D body = GetComponent<BoxCollider2D>();
        if (body != null)
        {
            Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.85f);
            Matrix4x4 old = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(body.bounds.center, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, body.bounds.size);
            Gizmos.matrix = old;
        }

        Transform check = wallCheck != null ? wallCheck : transform.Find("Wall Check");
        if (check == null) return;

        float radius = Mathf.Max(0.05f, wallCheckRadius);
        Vector3 leftLocal = Application.isPlaying && _wallCheckCached ? _wallCheckLeftLocal : check.localPosition;
        Vector3 rightLocal = leftLocal;
        rightLocal.x = -rightLocal.x;

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.TransformPoint(leftLocal), radius);
        Gizmos.DrawWireSphere(transform.TransformPoint(rightLocal), radius);
    }

    static LayerMask ResolveDefaultWallClingMask()
    {
        int wall = LayerMask.NameToLayer("Wall");
        if (wall >= 0)
            return 1 << wall;
        return 0;
    }

    LayerMask GetWallClingMask()
    {
        if (wallLayer.value != 0)
            return wallLayer;
        return ResolveDefaultWallClingMask();
    }

    void SetWallClingCollisionDetection(bool clinging)
    {
        if (rb == null) return;

        if (clinging)
        {
            if (_wallClingRaisedCollisionDetection) return;
            _cachedCollisionDetectionMode = rb.collisionDetectionMode;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _wallClingRaisedCollisionDetection = true;
            return;
        }

        if (!_wallClingRaisedCollisionDetection) return;
        rb.collisionDetectionMode = _cachedCollisionDetectionMode;
        _wallClingRaisedCollisionDetection = false;
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        // After Animator Size.x curves (run/jump/fall), keep only the forward half.
        ApplyForwardHalfBodyCollider();
        // After Kit flip of resting poses, apply your left-authored shoot poses with proper X mirror.
        ApplyAuthoredShootFirePoint2ForFacing();
        SyncVisualEffectSpawnerFacing();
        SyncActiveVfxFacingAndSorting();
    }

    /// <summary>
    /// Applies your FirePoint 2 shoot placements in left-facing space, then mirrors X when facing right
    /// so right-facing looks like the left poses flipped across Zaphire (not raw left coords).
    /// </summary>
    void ApplyAuthoredShootFirePoint2ForFacing()
    {
        if (projectileFirePoint == null || !IsLightAttackAnimating)
            return;

        if (!TryResolveAuthoredShootFirePoint2LeftLocal(out Vector3 leftLocal))
            return;

        if (IsFacingRight())
            leftLocal.x = -leftLocal.x;

        projectileFirePoint.localPosition = leftLocal;
    }

    bool TryResolveAuthoredShootFirePoint2LeftLocal(out Vector3 leftLocal)
    {
        leftLocal = Vector3.zero;
        Animator anim = characterAnimator != null ? characterAnimator.anim : null;
        if (anim != null)
        {
            AnimatorStateInfo info = anim.IsInTransition(0)
                ? anim.GetNextAnimatorStateInfo(0)
                : anim.GetCurrentAnimatorStateInfo(0);

            if (info.IsName("ducking and shooting"))
            {
                leftLocal = duckShootFirePoint2LeftLocal;
                return true;
            }
            if (info.IsName("shooting on ground"))
            {
                leftLocal = ResolveGroundShootFirePoint2LeftLocal();
                return true;
            }
            if (info.IsName("Zaphire shoot while running"))
            {
                float clipTime = info.length > 0f
                    ? (info.normalizedTime - Mathf.Floor(info.normalizedTime)) * info.length
                    : Time.time - _lightAttackStartedAt;
                leftLocal = SampleRunShootFirePoint2LeftLocal(clipTime);
                return true;
            }
            if (info.IsName("Jump Shoot"))
            {
                leftLocal = jumpShootFirePoint2LeftLocal;
                return true;
            }
            if (info.IsName("Falling while shooting"))
            {
                leftLocal = fallShootFirePoint2LeftLocal;
                return true;
            }
            if (info.IsName("Zaphire shooting while wall clinging"))
            {
                leftLocal = wallClingShootFirePoint2LeftLocal;
                return true;
            }
            if (info.IsName("Zaphire shooting while trapped"))
            {
                leftLocal = trappedShootFirePoint2LeftLocal;
                return true;
            }
        }

        // Gameplay fallbacks when the animator state name is unavailable / mid-blend.
        if (IsDuckingActive || isSlideDashActive)
        {
            leftLocal = duckShootFirePoint2LeftLocal;
            return true;
        }
        if (isWallClinging)
        {
            leftLocal = wallClingShootFirePoint2LeftLocal;
            return true;
        }
        if (!isGrounded)
        {
            bool falling = rb != null && rb.linearVelocity.y <= fallAnimVelocityThreshold;
            leftLocal = falling ? fallShootFirePoint2LeftLocal : jumpShootFirePoint2LeftLocal;
            return true;
        }
        if (Mathf.Abs(moveInput.x) > 0.1f)
        {
            leftLocal = SampleRunShootFirePoint2LeftLocal(Time.time - _lightAttackStartedAt);
            return true;
        }

        leftLocal = ResolveGroundShootFirePoint2LeftLocal();
        return true;
    }

    Vector3 ResolveGroundShootFirePoint2LeftLocal()
    {
        float elapsed = Time.time - _lightAttackStartedAt;
        return elapsed >= groundShootFirePoint2PoseSwitchTime
            ? groundShootFirePoint2LeftLocalB
            : groundShootFirePoint2LeftLocalA;
    }

    Vector3 SampleRunShootFirePoint2LeftLocal(float timeSeconds)
    {
        if (runShootFirePoint2LeftLocals == null || runShootFirePoint2LeftLocals.Length == 0)
            return groundShootFirePoint2LeftLocalA;

        float[] times = runShootFirePoint2KeyTimes;
        int count = runShootFirePoint2LeftLocals.Length;
        if (times == null || times.Length != count)
            return runShootFirePoint2LeftLocals[0];

        if (timeSeconds <= times[0])
            return runShootFirePoint2LeftLocals[0];
        if (timeSeconds >= times[count - 1])
            return runShootFirePoint2LeftLocals[count - 1];

        for (int i = 0; i < count - 1; i++)
        {
            float t0 = times[i];
            float t1 = times[i + 1];
            if (timeSeconds > t1)
                continue;
            float u = t1 > t0 ? Mathf.InverseLerp(t0, t1, timeSeconds) : 0f;
            return Vector3.Lerp(runShootFirePoint2LeftLocals[i], runShootFirePoint2LeftLocals[i + 1], u);
        }

        return runShootFirePoint2LeftLocals[count - 1];
    }

    protected override bool ShouldFreezeAirYDuringDash()
    {
        return true;
    }

    protected override bool UsesAnimEventForCurrentLightShot(bool useAirVariant)
    {
        if (isWallClinging) return false;
        if (useAirVariant) return false;
        if (IsDuckingActive || isSlideDashActive) return false;
        if (Mathf.Abs(moveInput.x) > 0.1f) return false;
        return true;
    }

    protected override void UpdateCharacterSpecificAnimAndVfx()
    {
        UpdateWallClingState();
        UpdateFallAnimation();
        UpdateWeakenedAnimation();
        characterAnimator?.SetSliding(isSlideDashActive);
        characterAnimator?.SetWallCling(isWallClinging);

        if (IsBubbleGumTrapped)
        {
            if (isWallClinging)
                isWallClinging = false;
            string trappedPose = IsLightAttackAnimating ? trappedShootAnimatorStateName : trappedAnimatorStateName;
            characterAnimator?.TryPlayStateByNameIfExists(trappedPose, 0f);
            _wasWallClinging = isWallClinging;
            return;
        }

        if (isWallClinging && !_wasWallClinging && !IsLightAttackAnimating)
            characterAnimator?.TryPlayStateByNameIfExists(wallClingAnimatorStateName, 0f);
        _wasWallClinging = isWallClinging;
    }

    protected override void OnBubbleGumTrapChanged(bool trapped)
    {
        if (trapped)
        {
            isWallClinging = false;
            characterAnimator?.SetWallCling(false);
            characterAnimator?.SetAttackActive(false);
            characterAnimator?.TryPlayStateByNameIfExists(trappedAnimatorStateName, 0f);
        }
    }

    protected override void PlayLightAttackAnimation(bool useAirVariant)
    {
        if (IsBubbleGumTrapped)
        {
            characterAnimator?.SetAttackActive(true);
            characterAnimator?.TryPlayStateByNameIfExists(trappedShootAnimatorStateName, 0f);
            return;
        }
        if (isWallClinging)
        {
            characterAnimator?.RestartLightAttack(true);
            characterAnimator?.TryPlayStateByNameIfExists(wallClingShootAnimatorStateName, 0f);
            return;
        }
        base.PlayLightAttackAnimation(useAirVariant);
    }

    protected override void ApplyCharacterBodyColliderOverride()
    {
        ApplyForwardHalfBodyCollider();
    }

    void ApplyForwardHalfBodyCollider()
    {
        if (!TryGetStandingBodyCollider(out BoxCollider2D body, out Vector2 standingSize, out Vector2 standingOffset))
            return;

        if (!TryGetForwardHalfColliderFullWidth(out float fullWidth))
        {
            if (_runForwardColliderApplied)
            {
                // Don't clobber an active duck/slide shape.
                if (!IsDuckingActive && !isSlideDashActive)
                    RestoreStandingBodyCollider();
                _runForwardColliderApplied = false;
            }
            return;
        }

        // Conceptual full width from the clip/inspector: only the forward-facing half exists
        // for world collision + hurt (back half is non-existent).
        float halfWidth = Mathf.Max(0.1f, fullWidth) * 0.5f;
        float forward = IsFacingRight() ? 1f : -1f;
        body.size = new Vector2(halfWidth, standingSize.y);
        body.offset = new Vector2(forward * (halfWidth * 0.5f), standingOffset.y);
        _runForwardColliderApplied = true;
    }

    bool TryGetForwardHalfColliderFullWidth(out float fullWidth)
    {
        fullWidth = 0f;
        if (isWallClinging || isDashing || IsDuckingActive || isSlideDashActive)
            return false;
        if (IsControlLocked() || IsHurtStunActive)
            return false;

        Animator anim = characterAnimator != null ? characterAnimator.anim : null;
        if (anim == null || anim.runtimeAnimatorController == null)
            return false;

        AnimatorStateInfo info = anim.IsInTransition(0)
            ? anim.GetNextAnimatorStateInfo(0)
            : anim.GetCurrentAnimatorStateInfo(0);

        if (IsAnimatorState(info, runAnimatorStateName) || IsAnimatorState(info, runShootAnimatorStateName))
        {
            fullWidth = runForwardFullWidth;
            return true;
        }
        if (IsAnimatorState(info, jumpAnimatorStateName) || IsAnimatorState(info, jumpShootAnimatorStateName))
        {
            fullWidth = jumpForwardFullWidth;
            return true;
        }
        if (IsAnimatorState(info, fallAnimatorStateName) || IsAnimatorState(info, fallShootAnimatorStateName))
        {
            fullWidth = fallForwardFullWidth;
            return true;
        }
        return false;
    }

    static bool IsAnimatorState(AnimatorStateInfo info, string stateName)
    {
        return !string.IsNullOrEmpty(stateName) && info.IsName(stateName);
    }

    protected override bool TryCharacterMovementOverride()
    {
        if (!isWallClinging || rb == null)
            return false;

        // Mega Man X: face away from the wall, slide down at a controlled rate.
        // Keep horizontal velocity at 0 so we do not push into Wall/Ground and sink.
        if (sr != null)
            sr.flipX = _wallClingSide < 0f; // wall on left -> face right

        SetWallClingCollisionDetection(true);
        float slideY = -Mathf.Abs(wallSlideSpeed);
        rb.linearVelocity = new Vector2(0f, slideY);
        characterAnimator?.SetMoving(false);
        characterAnimator?.SetSprinting(false);
        wasSprinting = false;
        wasMoving = false;
        return true;
    }

    protected override bool ShouldApplyBetterJump()
    {
        return !isWallClinging;
    }

    protected override void TryJump()
    {
        if (IsBubbleGumTrapped) return;
        if (isWallClinging)
        {
            PerformWallJump();
            return;
        }
        base.TryJump();
    }

    protected override void PlayHeavyAttackAnimation(bool useAirHeavy)
    {
        // Force-play Volt Bang by name so fragile Any State trigger edges cannot leave her in Idle
        // while the delayed heavy projectile still fires.
        string state = useAirHeavy ? voltBangAirAnimatorStateName : voltBangAnimatorStateName;
        characterAnimator?.SetAttackActive(true);
        characterAnimator?.SetGrounded(!useAirHeavy);
        bool played = characterAnimator != null && characterAnimator.TryPlayStateByNameIfExists(state, 0f);
        if (!played)
            base.PlayHeavyAttackAnimation(useAirHeavy);
    }

    void UpdateWallClingState()
    {
        if (_wallClingLockoutTimer > 0f)
            _wallClingLockoutTimer -= Time.deltaTime;

        // Refresh every cling update so manual Wall Check tweaks stay live.
        CacheWallCheck();

        bool wasClinging = isWallClinging;

        if (isGrounded || isDashing || IsControlLocked() || IsHurtStunActive)
        {
            isWallClinging = false;
            if (wasClinging)
                SetWallClingCollisionDetection(false);
            return;
        }

        if (!_wallCheckCached || wallCheck == null)
        {
            isWallClinging = false;
            if (wasClinging)
                SetWallClingCollisionDetection(false);
            return;
        }

        LayerMask mask = GetWallClingMask();
        if (mask.value == 0)
        {
            isWallClinging = false;
            if (wasClinging)
                SetWallClingCollisionDetection(false);
            return;
        }

        bool leftWall = ProbeWallSide(-1f, mask);
        bool rightWall = ProbeWallSide(1f, mask);

        float towardLeft = moveInput.x <= -wallClingInputThreshold ? 1f : 0f;
        float towardRight = moveInput.x >= wallClingInputThreshold ? 1f : 0f;

        if (isWallClinging)
        {
            bool stillOnWall = (_wallClingSide < 0f && leftWall) || (_wallClingSide > 0f && rightWall);
            bool holdingIntoWall = (_wallClingSide < 0f && towardLeft > 0f) || (_wallClingSide > 0f && towardRight > 0f);
            if (!stillOnWall || !holdingIntoWall)
                isWallClinging = false;
        }
        else
        {
            // Mega Man X: grab only once you're not rising. Prevents run+jump into wall from
            // instantly clinging, canceling the jump, regrabbing, and flip/wall-jump stuttering.
            float vy = rb != null ? rb.linearVelocity.y : 0f;
            bool canAcquireCling = vy <= wallClingAcquireMaxYVelocity;

            if (canAcquireCling)
            {
                if (leftWall && towardLeft > 0f && CanGrabWallSide(-1f))
                {
                    isWallClinging = true;
                    _wallClingSide = -1f;
                }
                else if (rightWall && towardRight > 0f && CanGrabWallSide(1f))
                {
                    isWallClinging = true;
                    _wallClingSide = 1f;
                }
            }
        }

        if (wasClinging && !isWallClinging)
            SetWallClingCollisionDetection(false);
    }

    bool CanGrabWallSide(float sideSign)
    {
        // After a wall jump, only block regrabbing the wall we kicked off from.
        if (_wallClingLockoutTimer <= 0f)
            return true;
        return !Mathf.Approximately(Mathf.Sign(sideSign), Mathf.Sign(_wallJumpLockoutSide));
    }

    bool ProbeWallSide(float sideSign, LayerMask mask)
    {
        // Use flipX-independent world offsets (Zaphire faces with SpriteRenderer.flipX, not negative scale).
        Vector2 origin = rb != null ? rb.position : (Vector2)transform.position;
        float side = Mathf.Sign(sideSign);
        if (Mathf.Abs(side) < 0.01f) side = -1f;

        float checkDist = Mathf.Abs(_wallCheckLeftLocal.x) + Mathf.Max(0.05f, wallCheckRadius);
        Vector2 dir = new Vector2(side, 0f);

        // Primary: raycast for a vertical wall face (more reliable than a small overlap when body collision separates you).
        RaycastHit2D hit = Physics2D.Raycast(origin, dir, checkDist + 0.4f, mask);
        if (hit.collider != null && Mathf.Abs(hit.normal.x) >= 0.55f)
            return true;

        float probeX = Mathf.Abs(_wallCheckLeftLocal.x) * side; // left -, right +
        Vector2 world = origin + new Vector2(probeX, _wallCheckLeftLocal.y);
        return Physics2D.OverlapCircle(world, Mathf.Max(0.05f, wallCheckRadius), mask) != null;
    }

    void PerformWallJump()
    {
        if (PausePopupUI.IsPaused) return;
        if (IsControlLocked()) return;
        if (rb == null) return;

        float away = -_wallClingSide;
        float up = wallJumpVerticalForce > 0.01f ? wallJumpVerticalForce : Mathf.Max(jumpForce * 1.2f, jumpForce + 8f);
        float kickX = wallJumpHorizontalForce > 0.01f ? wallJumpHorizontalForce : 28f;
        _wallJumpLockoutSide = _wallClingSide;
        isWallClinging = false;
        SetWallClingCollisionDetection(false);
        // Same-wall lockout so the kick can clear; opposite wall can still be grabbed while rising/falling.
        _wallClingLockoutTimer = Mathf.Max(0.2f, wallClingRegrabLockout);
        characterAnimator?.SetWallCling(false);

        // Face the kick-off direction (away from wall), Mega Man X style.
        if (sr != null)
            sr.flipX = away > 0f;

        rb.linearVelocity = new Vector2(away * kickX, up);
        characterAnimator?.TriggerJump();
    }

    protected override void OnLightAttackStarted()
    {
        base.OnLightAttackStarted();
        _lightAttackStartedAt = Time.time;
        // Pose+mirror before muzzle VFX / free-fire spawn (Update runs before LateUpdate).
        ApplyAuthoredShootFirePoint2ForFacing();
        if (!IsBubbleGumTrapped)
            RequestFingerBlastMuzzle();
    }

    protected override void FireLightAttackProjectile()
    {
        // Anim-event shots also fire during Animator update, before LateUpdate mirror.
        ApplyAuthoredShootFirePoint2ForFacing();
        base.FireLightAttackProjectile();
    }

    protected override void OnCoreChargeVisualsChanged(bool healingCharging, bool powerCharging)
    {
        ResolveVfxRefs();
        SetChildVisualActive(healCoreAuraVisual, healingCharging, chargeAuraForwardOffset, flipAroundOwnCenter: true);
        SetChildVisualActive(powerCoreAuraBottomVisual, powerCharging, chargeAuraForwardOffset);
        SetChildVisualActive(powerCoreAuraTopVisual, powerCharging, chargeAuraForwardOffset);
    }

    protected override void OnHurtStunVisualsChanged(bool hurtStunned)
    {
        ResolveVfxRefs();
        // Same facing path as heal core aura: own-center flip + forward nudge for right-facing alignment.
        SetChildVisualActive(stunnedSparksVisual, hurtStunned, GetStunSparksForwardOffset(IsFacingRight()), flipAroundOwnCenter: true);
    }

    float GetStunSparksForwardOffset(bool facingRight)
    {
        float offset = chargeAuraForwardOffset;
        if (facingRight)
            offset += stunSparksRightExtraForward;
        return offset;
    }

    void RequestFingerBlastMuzzle()
    {
        // Each shoot press requests a flash; if one is already playing, wait until it hides then spawn the next.
        if (_fingerBlastActive)
            _fingerBlastPending = true;
        else
            PlayFingerBlastMuzzle();
    }

    void PlayFingerBlastMuzzle()
    {
        ResolveVfxRefs();
        Transform muzzle = GetFingerBlastMuzzlePoint();
        if (fingerBlastAuraVisual == null || muzzle == null)
            return;

        EnsureFingerBlastFirePointOffset();

        _fingerBlastActive = true;
        bool facingRight = IsFacingRight();
        Transform t = fingerBlastAuraVisual.transform;
        // Always mount on primary muzzle (FirePoint 2) so the blast flips with facing.
        t.SetParent(muzzle, false);
        t.localPosition = GetFingerBlastFirePointLocalPosition();
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;

        // Enable first, then play from frame 0 (no Rebind — that caused flicker).
        if (!fingerBlastAuraVisual.activeSelf)
            fingerBlastAuraVisual.SetActive(true);

        SyncAuraSorting(fingerBlastAuraVisual);
        ApplyAuraSpriteFlip(fingerBlastAuraVisual, facingRight);

        if (_fingerBlastAnimator != null)
        {
            _fingerBlastAnimator.enabled = true;
            _fingerBlastAnimator.Play("Zaphire Finger Blaster aura", 0, 0f);
            _fingerBlastAnimator.Update(0f);
        }

        CancelInvoke(nameof(HideFingerBlastMuzzle));
        float hideAfter = 0.12f;
        if (_fingerBlastAnimator != null && _fingerBlastAnimator.runtimeAnimatorController != null)
        {
            AnimationClip[] clips = _fingerBlastAnimator.runtimeAnimatorController.animationClips;
            for (int i = 0; i < clips.Length; i++)
            {
                AnimationClip c = clips[i];
                if (c != null && c.name.IndexOf("Finger", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hideAfter = Mathf.Max(0.05f, c.length);
                    break;
                }
            }
        }
        Invoke(nameof(HideFingerBlastMuzzle), hideAfter);
    }

    /// <summary>Primary muzzle = FirePoint 2 on Zaphire (wired to <see cref="PlayerController.projectileFirePoint"/>).</summary>
    Transform GetFingerBlastMuzzlePoint()
    {
        return projectileFirePoint;
    }

    Vector3 GetFingerBlastFirePointLocalPosition()
    {
        Vector3 local = fingerBlastFirePointLocalOffset;
        if (fingerBlastForwardFromFirePoint != 0f)
        {
            // +X is world-right; facing uses flipX, not negative scale on the firepoint.
            float forward = IsFacingRight() ? fingerBlastForwardFromFirePoint : -fingerBlastForwardFromFirePoint;
            local.x += forward;
        }
        return local;
    }

    void HideFingerBlastMuzzle()
    {
        _fingerBlastActive = false;
        if (fingerBlastAuraVisual == null) return;

        fingerBlastAuraVisual.SetActive(false);
        if (_fingerBlastParentCached)
        {
            fingerBlastAuraVisual.transform.SetParent(_fingerBlastOriginalParent, false);
            fingerBlastAuraVisual.transform.localPosition = _fingerBlastAuthoredLocalPos;
        }

        if (_fingerBlastPending)
        {
            _fingerBlastPending = false;
            PlayFingerBlastMuzzle();
        }
    }

    void PrecomputeFingerBlastFirePointOffsetFromAuthoredPose()
    {
        if (_fingerBlastOffsetReady || !autoComputeFingerBlastFirePointOffset)
            return;
        if (!_fingerBlastParentCached || projectileFirePoint == null || !_visualEffectSpawnerCached)
            return;

        // Character-local authored point (spawner + child), measured for left-facing FirePoint layout.
        Vector3 authoredCharacterLocal = _visualEffectSpawnerLeftLocal + _fingerBlastAuthoredLocalPos;
        Vector3 authoredWorld = transform.TransformPoint(authoredCharacterLocal);

        // Temporarily ensure left-facing firepoint layout for a stable InverseTransform.
        bool facingRight = IsFacingRight();
        if (facingRight && sr != null)
            sr.flipX = false;
        ApplyFirePointLayoutForFacing();
        fingerBlastFirePointLocalOffset = projectileFirePoint.InverseTransformPoint(authoredWorld);
        if (facingRight && sr != null)
            sr.flipX = true;
        ApplyFirePointLayoutForFacing();

        _fingerBlastOffsetReady = true;
    }

    void EnsureFingerBlastFirePointOffset()
    {
        if (!_fingerBlastOffsetReady)
            PrecomputeFingerBlastFirePointOffsetFromAuthoredPose();
        if (!_fingerBlastOffsetReady)
            _fingerBlastOffsetReady = true;
    }

    void UpdateFallAnimation()
    {
        if (IsDuckingActive || isSlideDashActive || isWallClinging)
        {
            characterAnimator?.SetFalling(false);
            _wasFalling = false;
            return;
        }

        bool falling = !isGrounded
            && rb != null
            && rb.linearVelocity.y <= fallAnimVelocityThreshold
            && !isDashing
            && !IsControlLocked();

        characterAnimator?.SetFalling(falling);

        if (falling && !_wasFalling)
            characterAnimator?.TryPlayStateByNameIfExists("Fall", 0f);

        _wasFalling = falling;
    }

    void UpdateWeakenedAnimation()
    {
        bool weakened = CoreManager.Instance != null && CoreManager.Instance.IsInWeakenedState;
        characterAnimator?.SetWeakened(weakened);

        if (weakened)
            showWeakenedOutline = true;

        bool wantPose = weakened
            && isGrounded
            && !isDashing
            && !isSlideDashActive
            && !IsLightAttackAnimating
            && !IsControlLocked()
            && Mathf.Abs(moveInput.x) <= 0.1f;

        if (wantPose && !_wasWeakenedPose)
            characterAnimator?.TryPlayStateByNameIfExists("Zaphire in weakend state", 0f);

        _wasWeakenedPose = wantPose;
    }

    /// <summary>
    /// Visual Effect Spawner is authored with a non-zero local X. Mirror that parent horizontally
    /// so heal/power/stun auras stay aligned after flip without re-tuning each child.
    /// Vertical is left untouched.
    /// </summary>
    void SyncVisualEffectSpawnerFacing()
    {
        ResolveVfxRefs();
        if (_visualEffectSpawner == null) return;

        bool facingRight = IsFacingRight();
        Vector3 local = _visualEffectSpawnerLeftLocal;
        if (facingRight)
            local.x = -local.x;
        // Keep current Y/Z from authored left pose (vertical placement stays as authored).
        _visualEffectSpawner.localPosition = local;
    }

    void SyncActiveVfxFacingAndSorting()
    {
        if (sr == null) return;
        bool facingRight = IsFacingRight();
        bool facingChanged = !_vfxFacingInitialized || facingRight != _lastVfxFacingRight;
        _vfxFacingInitialized = true;
        _lastVfxFacingRight = facingRight;

        // Body auras: authored local + forward nudge. Heal + stun sparks flip via scale around own center.
        SyncOneBodyAura(healCoreAuraVisual, facingRight, chargeAuraForwardOffset, flipAroundOwnCenter: true);
        SyncOneBodyAura(powerCoreAuraBottomVisual, facingRight, chargeAuraForwardOffset);
        SyncOneBodyAura(powerCoreAuraTopVisual, facingRight, chargeAuraForwardOffset);
        SyncOneBodyAura(stunnedSparksVisual, facingRight, GetStunSparksForwardOffset(facingRight), flipAroundOwnCenter: true);

        // Finger blast stays centered on FirePoint 2 and mirrors Zaphire's facing for the whole flash.
        if (fingerBlastAuraVisual != null && fingerBlastAuraVisual.activeInHierarchy && _fingerBlastActive)
        {
            Transform muzzle = GetFingerBlastMuzzlePoint();
            if (muzzle != null && fingerBlastAuraVisual.transform.parent != muzzle)
                fingerBlastAuraVisual.transform.SetParent(muzzle, false);
            fingerBlastAuraVisual.transform.localPosition = GetFingerBlastFirePointLocalPosition();
            fingerBlastAuraVisual.transform.localRotation = Quaternion.identity;
            ApplyAuraSpriteFlip(fingerBlastAuraVisual, facingRight);
        }
    }

    void SyncOneBodyAura(GameObject visual, bool facingRight, float forwardOffset, bool flipAroundOwnCenter = false)
    {
        if (visual == null || !visual.activeInHierarchy) return;
        SyncAuraSorting(visual);

        // Restore authored local under the (already mirrored) Visual Effect Spawner, then nudge forward.
        Transform t = visual.transform;
        if (_vfxAuthoredLocalPos.TryGetValue(t, out Vector3 authored))
            t.localPosition = ApplyFacingForwardOffset(authored, facingRight, forwardOffset);

        // Re-apply every frame so animator curves cannot clear facing.
        if (flipAroundOwnCenter)
            ApplyAuraTransformFlip(visual, facingRight);
        else
            ApplyAuraSpriteFlip(visual, facingRight);
    }

    static Vector3 ApplyFacingForwardOffset(Vector3 localPos, bool facingRight, float forwardOffset)
    {
        if (forwardOffset == 0f) return localPos;
        localPos.x += facingRight ? forwardOffset : -forwardOffset;
        return localPos;
    }

    void ResolveVfxRefs()
    {
        if (_vfxRefsResolved) return;
        _vfxRefsResolved = true;

        _visualEffectSpawner = transform.Find("Visual Effect Spawner");
        if (_visualEffectSpawner != null && !_visualEffectSpawnerCached)
        {
            _visualEffectSpawnerLeftLocal = _visualEffectSpawner.localPosition;
            _visualEffectSpawnerCached = true;
        }

        Transform visualRoot = _visualEffectSpawner;
        if (healCoreAuraVisual == null)
            healCoreAuraVisual = FindChildVisual(visualRoot, "Zaphire Heal Core aura V.E");
        if (powerCoreAuraBottomVisual == null)
            powerCoreAuraBottomVisual = FindChildVisual(visualRoot, "Zaphire Power Core aura V.E bottom layer");
        if (powerCoreAuraTopVisual == null)
            powerCoreAuraTopVisual = FindChildVisual(visualRoot, "Zaphire Power Core aura V.E top layer");
        if (fingerBlastAuraVisual == null)
            fingerBlastAuraVisual = FindChildVisual(visualRoot, "Zaphire finger blast aura");
        if (stunnedSparksVisual == null)
            stunnedSparksVisual = FindChildVisual(visualRoot, "Zaphire Stunned Sparks");

        CacheVfxAuthoredPos(healCoreAuraVisual);
        CacheVfxAuthoredPos(powerCoreAuraBottomVisual);
        CacheVfxAuthoredPos(powerCoreAuraTopVisual);
        CacheVfxAuthoredPos(fingerBlastAuraVisual);
        CacheVfxAuthoredPos(stunnedSparksVisual);

        if (fingerBlastAuraVisual != null && !_fingerBlastParentCached)
        {
            _fingerBlastOriginalParent = fingerBlastAuraVisual.transform.parent;
            _fingerBlastAuthoredLocalPos = fingerBlastAuraVisual.transform.localPosition;
            _fingerBlastParentCached = true;
            _fingerBlastAnimator = fingerBlastAuraVisual.GetComponent<Animator>();
        }
    }

    void CacheVfxAuthoredPos(GameObject visual)
    {
        if (visual == null) return;
        Transform t = visual.transform;
        if (!_vfxAuthoredLocalPos.ContainsKey(t))
            _vfxAuthoredLocalPos[t] = t.localPosition;
    }

    GameObject FindChildVisual(Transform visualRoot, string childName)
    {
        if (visualRoot != null)
        {
            Transform t = visualRoot.Find(childName);
            if (t != null) return t.gameObject;
        }

        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform t = children[i];
            if (t != null && t.name == childName)
                return t.gameObject;
        }

        return null;
    }

    void SetChildVisualActive(GameObject visual, bool active, float forwardOffset = 0f, bool flipAroundOwnCenter = false)
    {
        if (visual == null) return;

        CacheVfxAuthoredPos(visual);

        if (visual.activeSelf != active)
            visual.SetActive(active);

        if (active)
        {
            SyncAuraSorting(visual);
            bool facingRight = IsFacingRight();
            if (_vfxAuthoredLocalPos.TryGetValue(visual.transform, out Vector3 authored))
                visual.transform.localPosition = ApplyFacingForwardOffset(authored, facingRight, forwardOffset);
            if (flipAroundOwnCenter)
                ApplyAuraTransformFlip(visual, facingRight);
            else
                ApplyAuraSpriteFlip(visual, facingRight);
        }
    }

    void SyncAuraSorting(GameObject aura)
    {
        if (aura == null || sr == null) return;

        SpriteRenderer[] renderers = aura.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer r = renderers[i];
            if (r == null) continue;
            Color c = r.color;
            if (c.a < 0.999f || c.r < 0.999f || c.g < 0.999f || c.b < 0.999f)
                r.color = Color.white;
            r.sortingLayerID = sr.sortingLayerID;
            r.sortingOrder = sr.sortingOrder + chargeAuraSortingOrderOffset;
        }
    }

    void ApplyAuraSpriteFlip(GameObject aura, bool facingRight)
    {
        if (aura == null) return;
        SpriteRenderer[] renderers = aura.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer r = renderers[i];
            if (r == null) continue;
            r.flipX = facingRight;
        }
    }

    /// <summary>
    /// Mirrors the aura around its own transform center (localScale.x), not Zaphire's center.
    /// Keeps SpriteRenderer.flipX cleared so clip curves cannot fight facing.
    /// </summary>
    void ApplyAuraTransformFlip(GameObject aura, bool facingRight)
    {
        if (aura == null) return;

        Transform t = aura.transform;
        Vector3 scale = t.localScale;
        float magX = Mathf.Abs(scale.x) < 0.0001f ? 1f : Mathf.Abs(scale.x);
        scale.x = facingRight ? -magX : magX;
        t.localScale = scale;

        SpriteRenderer[] renderers = aura.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer r = renderers[i];
            if (r == null) continue;
            r.flipX = false;
        }
    }
}
