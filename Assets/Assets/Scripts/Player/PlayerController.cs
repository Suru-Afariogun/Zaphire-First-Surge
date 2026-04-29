using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Zaphire playable-character controller.
/// Inherits shared setup/input bootstrap from <see cref="BasePlayerController"/>.
/// </summary>
public class PlayerController : BasePlayerController
{
    // ============================================
    // PUBLIC VARIABLES (Set in Inspector)
    // ============================================
    
    [Header("Movement")]
    public float moveSpeed = 5f;                  // Horizontal movement speed
    public float jumpForce = 10f;                 // Vertical force applied when jumping
    public float fallMultiplier = 2.5f;           // Makes falling faster for snappier feel
    public float groundCheckRadius = 0.12f;       // Size of circle used to detect ground

    [Header("Sprinting")]
    public float sprintMoveSpeed = 8f;            // Horizontal speed while sprinting (movement + dash held)

    [Header("Regular Dash")]
    [Tooltip("Horizontal speed for regular dash.")]
    public float regularDashSpeed = 12f;
    [Tooltip("Travel distance for regular dash.")]
    public float regularDashDistance = 2.4f;
    public float dashCooldown = 0.5f;             // Time before the player can dash again
    [Tooltip("How long before dash end to ease horizontal speed down (0 = hard stop).")]
    public float dashSmoothStopDuration = 0.08f;
    [Tooltip("Minimum speed multiplier reached at dash end (0 = full stop).")]
    [Range(0f, 1f)] public float dashEndSpeedMultiplier = 0f;

    [Header("Charged Dash Movement")]
    [Tooltip("Horizontal speed for charged dash.")]
    public float chargedDashSpeed = 15f;
    [Tooltip("Travel distance for charged dash.")]
    public float chargedDashDistance = 3.5f;

    [Header("Charged Dash Combat")]
    [Tooltip("Damage applied when charged dash passes through an enemy.")]
    public int chargedDashDamage = 20;
    [Tooltip("Knockback force applied to enemies hit by charged dash.")]
    public float chargedDashKnockbackForceOnEnemy = 8f;
    [Tooltip("Layers that charged dash should phase through (typically enemy layers).")]
    public LayerMask chargedDashPhaseThroughLayers;
    [Tooltip("Hit radius used to detect enemies during charged dash (works even while phasing through layers).")]
    public float chargedDashHitRadius = 0.7f;
    [Tooltip("Layers considered valid for charged dash contact damage checks.")]
    public LayerMask chargedDashDamageLayers = ~0;
    
    [Header("Combat")]
    public float attackCooldown = 1.2f;           // Time between attacks (prevents spam)
    [Tooltip("Projectile fired when performing Light Attack (shoot).")]
    public Projectile lightAttackProjectilePrefab;
    [Tooltip("Optional: projectile for heavy attack. Spawn from Animation Event OnHeavyAttackSpawnProjectile when assigned.")]
    public Projectile heavyAttackProjectilePrefab;
    [Tooltip("Primary fire point (FirePoint 1). Shoots in facing direction.")]
    public Transform projectileFirePoint;
    [Tooltip("Secondary fire point (FirePoint 2). Shoots opposite facing direction when used.")]
    public Transform projectileFirePoint2;
    [Tooltip("How long IsAttacking stays true after a light attack (should match or exceed clip length).")]
    public float lightAttackEndDelay = 0.6f;
    [Tooltip("How long IsAttacking stays true after a heavy attack.")]
    public float heavyAttackEndDelay = 0.8f;
    [Tooltip("Minimum seconds between accepting light attack presses (prevents double-fire on one click).")]
    public float lightAttackInputMinInterval = 0.05f;
    [Tooltip("Attack timer applied per light attack (small value allows fast chaining; still gates core burst etc.).")]
    public float lightAttackChainAttackTimer = 0.12f;
    [Tooltip("Minimum seconds between heavy attack presses when chaining heavy.")]
    public float heavyAttackInputMinInterval = 0.05f;
    [Tooltip("Attack timer applied per heavy attack while chaining.")]
    public float heavyAttackChainAttackTimer = 0.15f;
    [Tooltip("If vertical speed is above this (upward), use air light/heavy even when ground overlap is still true.")]
    public float airAttackVerticalSpeedThreshold = 0.12f;
    [Tooltip("How long control/movement is locked after taking damage (seconds).")]
    public float hurtStunDuration = 2f;
    [Tooltip("Approximate horizontal knockback distance when hurt.")]
    public float hurtKnockbackDistance = 2f;
    [Tooltip("Time used to travel knockback distance (smaller = snappier knockback).")]
    public float hurtKnockbackTravelTime = 0.2f;
    [Tooltip("Trigger name used for hurt animation on this character.")]
    public string hurtTriggerName = "Hurt";
    [Tooltip("Optional exact hurt state name to force-play when transition conditions block Hurt trigger.")]
    public string hurtStateName = "Zaphire got hit";
    [Tooltip("While stunned, replay hurt animation every X seconds to keep it visible.")]
    public float hurtAnimationReplayInterval = 0.2f;

    [Header("Heavy Attack (Zaphire-specific)")]
    [Tooltip("Heavy projectile used from FirePoint 1.")]
    public Projectile heavyAttackFirePoint1ProjectilePrefab;
    [Tooltip("Heavy projectile used from FirePoint 2 (opposite direction).")]
    public Projectile heavyAttackFirePoint2ProjectilePrefab;
    [Tooltip("Stronger projectile used by heavy attack. Falls back to heavyAttackProjectilePrefab if empty.")]
    public Projectile heavyAttackStrongProjectilePrefab;
    [Tooltip("How many strong projectiles heavy attack spawns at once.")]
    public int heavyProjectileCount = 2;
    [Tooltip("How many charged cores are consumed when heavy attack starts.")]
    [Range(1, 5)] public int heavyAttackCoreCost = 2;
    [Tooltip("Vertical spacing between heavy projectiles when spawning multiple.")]
    public float heavyProjectileVerticalSpacing = 0.35f;
    [Tooltip("Delay after heavy animation ends before strong projectiles spawn.")]
    public float heavyProjectileDelayAfterAnimation = 0.5f;
    [Tooltip("Minimum duration the player is frozen in place after heavy starts.")]
    public float heavyFreezeMinDuration = 1f;
    [Tooltip("Extra delay after heavy projectiles spawn before movement is unfrozen.")]
    public float heavyUnfreezeDelayAfterSpawn = 0.5f;
    [Tooltip("When enabled, heavy attack projectiles are spawned by delayed code path instead of animation event.")]
    public bool useDelayedHeavyProjectileSpawn = true;
    [Tooltip("Layers heavy-freeze should phase through while frozen. Use broad mask if you want 'all things' to pass through.")]
    public LayerMask heavyFreezePhaseThroughLayers = ~0;
    
    [Header("Core Abilities (Hold to Charge)")]
    public float healingCoreHoldDuration = 8f;    // Time in seconds to hold HealingCore button
    public float powerCoreHoldDuration = 8f;      // Time in seconds to hold PowerCore button

    [Header("Core Burst Visual")]
    [Tooltip("Enable pulsing green outline while Core Burst is active.")]
    public bool showCoreBurstOutline = true;
    [Tooltip("Color for the Core Burst outline glow.")]
    public Color coreBurstOutlineColor = new Color(0f, 1f, 0f, 1f);
    [Tooltip("Minimum alpha/brightness of the pulsing outline.")]
    [Range(0f, 2f)] public float coreBurstOutlineMinAlpha = 0.25f;
    [Tooltip("Maximum alpha/brightness of the pulsing outline.")]
    [Range(0f, 2f)] public float coreBurstOutlineMaxAlpha = 1.5f;
    [Tooltip("Pulse speed for the Core Burst outline.")]
    public float coreBurstOutlinePulseSpeed = 2.5f;
    [Tooltip("Extra scale for outline sprite copy.")]
    public float coreBurstOutlineScale = 1.06f;
    [Tooltip("Enable pulsing red outline while in weakened state after Core Burst.")]
    public bool showWeakenedOutline = true;
    [Tooltip("Color for weakened-state outline glow.")]
    public Color weakenedOutlineColor = new Color(1f, 0f, 0f, 1f);
    [Tooltip("Minimum alpha/brightness of weakened-state outline.")]
    [Range(0f, 2f)] public float weakenedOutlineMinAlpha = 0.2f;
    [Tooltip("Maximum alpha/brightness of weakened-state outline.")]
    [Range(0f, 2f)] public float weakenedOutlineMaxAlpha = 1.2f;
    [Tooltip("Pulse speed for weakened-state outline.")]
    public float weakenedOutlinePulseSpeed = 2f;
    [Tooltip("Extra scale for weakened-state outline sprite copy.")]
    public float weakenedOutlineScale = 1.05f;
    [Tooltip("Delay after Core Burst animation ends before gravity returns when started in air.")]
    public float coreBurstAirFallDelayAfterAnimation = 0.5f;
    [Tooltip("Core Burst animation lock duration used by code.")]
    public float coreBurstAnimationDuration = 1.0f;
    [Tooltip("Player is fully frozen for this long when Core Burst is activated. Core Burst timer starts after this.")]
    public float coreBurstCastFreezeDuration = 0.2f;
    [Tooltip("How often Core Burst is re-triggered during cast freeze. Smaller = more replays.")]
    public float coreBurstCastReplayInterval = 0.05f;

    [Header("Core Burst Afterimages")]
    [Tooltip("Enable two delayed yellow afterimages during active Core Burst.")]
    public bool showCoreBurstAfterimages = true;
    [Tooltip("Tint color used by Core Burst afterimages.")]
    public Color coreBurstAfterimageColor = Color.yellow;
    [Tooltip("Delay for the first afterimage (seconds).")]
    public float coreBurstAfterimage1Delay = 0.2f;
    [Tooltip("Delay for the second afterimage (seconds).")]
    public float coreBurstAfterimage2Delay = 0.4f;
    [Tooltip("Alpha for the first afterimage.")]
    [Range(0f, 1f)] public float coreBurstAfterimage1Alpha = 0.45f;
    [Tooltip("Alpha for the second afterimage (usually lower than first).")]
    [Range(0f, 1f)] public float coreBurstAfterimage2Alpha = 0.25f;
    [Tooltip("Brightness multiplier for the first afterimage color.")]
    [Range(0f, 4f)] public float coreBurstAfterimage1Brightness = 1f;
    [Tooltip("Brightness multiplier for the second afterimage color.")]
    [Range(0f, 4f)] public float coreBurstAfterimage2Brightness = 1f;
    [Tooltip("Enable separate glow sprites for afterimages (different from brightness).")]
    public bool showCoreBurstAfterimageGlow = true;
    [Tooltip("Glow tint color for afterimages.")]
    public Color coreBurstAfterimageGlowColor = Color.yellow;
    [Tooltip("Scale multiplier for glow sprites (bigger = softer halo).")]
    [Range(1f, 2f)] public float coreBurstAfterimageGlowScale = 1.1f;
    [Tooltip("Glow strength for the first afterimage.")]
    [Range(0f, 4f)] public float coreBurstAfterimage1GlowStrength = 1f;
    [Tooltip("Glow strength for the second afterimage.")]
    [Range(0f, 4f)] public float coreBurstAfterimage2GlowStrength = 0.8f;

    // ============================================
    // PRIVATE VARIABLES (Internal state)
    // ============================================
    
    private bool wasMoving = false;               // Previous frame's movement state (for animation optimization)
    private float attackTimer = 0f;               // Countdown timer for attack cooldown
    private bool isAttacking = false;             // Whether attack animation is playing

    // Core ability charging (hold-to-charge mechanic)
    private float healingCoreHoldTimer = 0f;      // Current hold time for HealingCore
    private float powerCoreHoldTimer = 0f;        // Current hold time for PowerCore
    private bool isHoldingHealingCore = false;    // Whether HealingCore button is currently held
    private bool isHoldingPowerCore = false;      // Whether PowerCore button is currently held
    private bool isChargingHealingCore = false;   // Whether currently charging HealingCore
    private bool isChargingPowerCore = false;     // Whether currently charging PowerCore

    // Dash state
    private bool isDashing = false;               // Whether dash is currently active
    private float dashTimer = 0f;                 // Remaining dash time
    private float dashCooldownTimer = 0f;         // Remaining cooldown before next dash
    private int dashDirection = 0;                // -1 = left, 1 = right
    private float _activeDashSpeed = 0f;          // Runtime speed of current dash variant

    // Sprint state (for logging transitions)
    private bool wasSprinting = false;

    private float _nextLightAttackAllowedTime;
    private float _nextHeavyAttackAllowedTime;
    private Projectile.ProjectileBouncePattern _queuedLightBouncePattern = Projectile.ProjectileBouncePattern.RicochetReverse;
    private bool _lightAttackAnimating;
    private bool _heavyAttackAnimating;
    private bool _isDucking;
    private float _hurtStunTimer = 0f;
    private float _hurtKnockbackTimer = 0f;
    private float _hurtKnockbackDuration = 0f;
    private float _hurtKnockbackPeakSpeed = 0f;
    private float _hurtKnockbackDirectionX = 0f;
    private float _nextHurtAnimationReplayTime = 0f;
    private bool _isHeavyFrozen = false;
    private bool _isChargedDashActive = false;

    /// <summary>Remaining bonus air jumps (refilled while grounded when <see cref="GetMaxBonusAirJumps"/> &gt; 0).</summary>
    protected int _bonusAirJumpsRemaining;
    private bool _dashAirFreezeActive = false;
    private bool _coreBurstAirFreezeActive = false;
    private bool _coreBurstCastFreezeActive = false;
    private float _pendingPostHeavyFreezeDuration = 0f;
    private float _cachedGravityScale = 1f;
    private bool _gravitySuppressed = false;
    private bool _firePointLayoutInitialized = false;
    private Vector3 _firePoint1RightLocalPos;
    private Vector3 _firePoint2RightLocalPos;
    private readonly System.Collections.Generic.HashSet<int> _chargedDashHitTargetIds = new System.Collections.Generic.HashSet<int>();
    private readonly HashSet<Collider2D> _chargedDashIgnoredTargetColliders = new HashSet<Collider2D>();
    private bool _chargedDashPhaseThroughLayersHeld;
    private Collider2D[] _playerColliders;
    private readonly Collider2D[] _chargedDashOverlapBuffer = new Collider2D[24];
    private readonly int[] _phaseLayerRefCount = new int[32];
    private SpriteRenderer _coreBurstOutlineRenderer;
    private bool _warnedMissingCoreManagerForDashPoints;
    private SpriteRenderer _coreBurstAfterimage1Renderer;
    private SpriteRenderer _coreBurstAfterimage2Renderer;
    private SpriteRenderer _coreBurstAfterimage1GlowRenderer;
    private SpriteRenderer _coreBurstAfterimage2GlowRenderer;
    private readonly List<CoreBurstAfterimageSnapshot> _coreBurstAfterimageSnapshots = new List<CoreBurstAfterimageSnapshot>();

    struct CoreBurstAfterimageSnapshot
    {
        public float time;
        public Vector3 position;
        public Vector3 scale;
        public Sprite sprite;
        public bool flipX;
        public bool flipY;
    }

    // ============================================
    // INITIALIZATION
    // ============================================
    
    /// <summary>
    /// Sets up input controls. Called before Start().
    /// </summary>
    protected override void Awake()
    {
        base.Awake();
        
        // Subscribe to input events once (prevents duplicate subscriptions)
        // These callbacks will fire whenever the input is pressed
        controls.Player.Jump.performed += ctx => TryJump();

        // Dash input – quick horizontal burst for snappy movement
        controls.Player.Dash.performed += ctx => TryDash();
        controls.Player.Dash.canceled += ctx => CancelDashEarly();

        // AttackA/AttackB input actions are treated as Light/Heavy attack buttons
        controls.Player.LightAttack.performed += ctx => TryLightAttack();
        controls.Player.HeavyAttack.performed += ctx => TryHeavyAttack();
        
        // HealingCore and PowerCore abilities (hold-to-charge)
        controls.Player.HealingCore.started += ctx => StartChargingHealingCore();
        controls.Player.HealingCore.canceled += ctx => CancelChargingHealingCore();
        controls.Player.PowerCore.started += ctx => StartChargingPowerCore();
        controls.Player.PowerCore.canceled += ctx => CancelChargingPowerCore();

        
        // Combat Style Menu button is currently used to toggle the Pause popup.
        controls.Player.CombatStyleMenu.performed += ctx =>
        {
            if (PausePopupUI.Instance != null)
                PausePopupUI.Instance.TogglePause();
        };
        
        // Combat Style Cycling (left/right triggers)
        controls.Player.CombatStyleLeft.performed += ctx => CycleCombatStylePrevious();
        controls.Player.CombatStyleRight.performed += ctx => CycleCombatStyleNext();
        
        // NOTE: Core Burst is activated by pressing HealingCore + PowerCore simultaneously
        // No separate input action needed - detected in Update() via combo
    }

    protected override void OnEnable()
    {
        base.OnEnable();
    }

    /// <summary>
    /// Disables input when object becomes inactive. Prevents input when disabled.
    /// </summary>
    protected override void OnDisable()
    {
        base.OnDisable();
        CancelInvoke();
        isDashing = false;
        _isHeavyFrozen = false;
        _isChargedDashActive = false;
        _dashAirFreezeActive = false;
        _coreBurstAirFreezeActive = false;
        _coreBurstCastFreezeActive = false;
        _hurtStunTimer = 0f;
        _hurtKnockbackTimer = 0f;
        _hurtKnockbackDuration = 0f;
        _hurtKnockbackPeakSpeed = 0f;
        _hurtKnockbackDirectionX = 0f;
        _nextHurtAnimationReplayTime = 0f;
        _activeDashSpeed = 0f;
        _warnedMissingCoreManagerForDashPoints = false;
        RestoreChargedDashIgnoredCollisions();
        if (_chargedDashPhaseThroughLayersHeld)
        {
            SetPhaseThroughLayers(chargedDashPhaseThroughLayers, false);
            _chargedDashPhaseThroughLayersHeld = false;
        }
        SetPhaseThroughLayers(heavyFreezePhaseThroughLayers, false);
        RefreshGravitySuppression();
        if (_coreBurstOutlineRenderer != null)
            _coreBurstOutlineRenderer.enabled = false;
        if (_coreBurstAfterimage1Renderer != null)
            _coreBurstAfterimage1Renderer.enabled = false;
        if (_coreBurstAfterimage2Renderer != null)
            _coreBurstAfterimage2Renderer.enabled = false;
        if (_coreBurstAfterimage1GlowRenderer != null)
            _coreBurstAfterimage1GlowRenderer.enabled = false;
        if (_coreBurstAfterimage2GlowRenderer != null)
            _coreBurstAfterimage2GlowRenderer.enabled = false;
        _coreBurstAfterimageSnapshots.Clear();
        characterAnimator?.SetHurtStunned(false);
    }

    void OnDestroy()
    {
        if (_coreBurstAfterimage1Renderer != null)
            Destroy(_coreBurstAfterimage1Renderer.gameObject);
        if (_coreBurstAfterimage2Renderer != null)
            Destroy(_coreBurstAfterimage2Renderer.gameObject);
        if (_coreBurstAfterimage1GlowRenderer != null)
            Destroy(_coreBurstAfterimage1GlowRenderer.gameObject);
        if (_coreBurstAfterimage2GlowRenderer != null)
            Destroy(_coreBurstAfterimage2GlowRenderer.gameObject);
    }

    /// <summary>
    /// Gets component references. Called after Awake().
    /// </summary>
    protected override void Start()
    {
        base.Start();
        if (rb != null)
            _cachedGravityScale = rb.gravityScale;
        _playerColliders = GetComponentsInChildren<Collider2D>(true);
        InitializeFirePointLayout();
    }

    // ============================================
    // UPDATE LOOP (Runs every frame)
    // ============================================
    
    void LateUpdate()
    {
        // Keep firepoint layout synced after Animator updates (prevents animation curves from overriding swaps).
        ApplyFirePointLayoutForFacing();
        UpdateCoreBurstOutline();
        UpdateCoreBurstAfterimages();
        SyncSpriteSortingWithGround();
    }

    /// <summary>
    /// Main update loop. Handles attack cooldown, ground detection, movement, and physics.
    /// </summary>
    void Update()
    {
        // Skip gameplay updates while the game is paused (via Pause popup or Game Over)
        if (Time.timeScale == 0f)
            return;

        // Count down attack cooldown timer
        if (attackTimer > 0f) 
            attackTimer -= Time.deltaTime;
        if (_hurtStunTimer > 0f)
            _hurtStunTimer -= Time.deltaTime;
        bool hurtStunnedActive = _hurtStunTimer > 0f;
        characterAnimator?.SetHurtStunned(hurtStunnedActive);
        if (hurtStunnedActive && Time.time >= _nextHurtAnimationReplayTime)
        {
            PlayHurtAnimationRobust();
            _nextHurtAnimationReplayTime = Time.time + Mathf.Max(0.05f, hurtAnimationReplayInterval);
        }
        if (_hurtKnockbackTimer > 0f)
            _hurtKnockbackTimer -= Time.deltaTime;

        // Update dash cooldown and active dash timer
        if (dashCooldownTimer > 0f)
            dashCooldownTimer -= Time.deltaTime;
        if (isDashing)
        {
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f)
                EndDash(cancelled: false);
        }

        DetectChargedDashTargets();
        
        // Ground: circle at groundCheck OR rigidbody touching ground layers (circle alone can miss if the check is misaligned).
        if (groundCheck != null)
        {
            bool circleHit = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
            bool bodyHit = rb != null && rb.IsTouchingLayers(groundLayer);
            isGrounded = circleHit || bodyHit;
        }
        // Fallback: if groundCheck isn't assigned, use collision-based detection
        // (OnCollisionEnter/Exit methods below handle this)
        
        // Update animator with grounded state (affects jump/fall animations)
        characterAnimator?.SetGrounded(isGrounded);

        if (isGrounded)
        {
            int maxBonus = Mathf.Max(0, GetMaxBonusAirJumps());
            if (maxBonus > 0)
                _bonusAirJumpsRemaining = maxBonus;
        }

        // Duck uses "down" on movement input while grounded (no separate crouch button).
        bool pressingDown = moveInput.y < -0.35f;
        SetDuckState(pressingDown);
        
        // Update core ability charging (hold-to-charge mechanic)
        UpdateCoreAbilityCharging();
        
        // Check for Core Burst combo (HealingCore + PowerCore pressed simultaneously)
        // Only trigger if both are fully charged or being held together
        bool healingCorePressed = controls.Player.HealingCore.IsPressed();
        bool powerCorePressed = controls.Player.PowerCore.IsPressed();
        if (!IsControlLocked() && healingCorePressed && powerCorePressed && attackTimer <= 0f && !isAttacking)
        {
            TryCoreBurst();
        }
        
        // Move player horizontally (always allow movement, even while attacking)
        // This lets you shoot while moving for responsive combat
        MovePlayer();

        // Apply enhanced falling physics for snappier jump feel
        ApplyBetterJump();
        
        // Allow combat style cycling even when menu is closed
        // This lets players quickly switch without opening the menu
        // The menu toggle is handled separately via button press
    }

    // ============================================
    // MOVEMENT
    // ============================================
    
    /// <summary>
    /// Handles horizontal movement and sprite flipping.
    /// In this style, the player can move while attacking (unlike traditional fighting games).
    /// </summary>
    void MovePlayer()
    {
        if (IsControlLocked())
        {
            if (rb != null)
            {
                bool fullyFrozen = _isHeavyFrozen || _coreBurstCastFreezeActive;
                float knockbackX = (!fullyFrozen && _hurtKnockbackTimer > 0f) ? GetCurrentHurtKnockbackVelocityX() : 0f;
                // Heavy/CoreBurst-cast freeze should stop vertical movement too (freeze in air).
                float y = fullyFrozen ? 0f : rb.linearVelocity.y;
                rb.linearVelocity = new Vector2(knockbackX, y);
            }
            characterAnimator?.SetMoving(false);
            characterAnimator?.SetSprinting(false);
            wasSprinting = false;
            wasMoving = false;
            return;
        }

        // Character-specific hook: some characters (e.g., Bubble Blum) should not move while firing projectile attacks.
        if (ShouldLockMovementDuringProjectileAttacks() && IsProjectileAttackAnimating())
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            characterAnimator?.SetMoving(false);
            characterAnimator?.SetSprinting(false);
            wasSprinting = false;
            wasMoving = false;
            return;
        }

        // If we're currently dashing, override horizontal velocity and skip normal movement logic
        if (isDashing)
        {
            // Dash moves in a fixed direction, but eases out near the end for a smoother stop.
            float dashY = _dashAirFreezeActive ? 0f : rb.linearVelocity.y;
            float dashSpeedNow = GetCurrentDashHorizontalSpeed();
            rb.linearVelocity = new Vector2(dashDirection * dashSpeedNow, dashY);
            return;
        }

        // While ducking, lock horizontal movement.
        if (_isDucking)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            characterAnimator?.SetMoving(false);
            characterAnimator?.SetSprinting(false);
            wasSprinting = false;
            wasMoving = false;
            return;
        }

        // Determine current movement / sprint state
        bool isMoving = Mathf.Abs(moveInput.x) > 0.1f;  // Small threshold to avoid jitter
        bool isDashButtonHeld = controls != null && controls.Player.Dash.IsPressed();
        bool isSprinting = isMoving && isDashButtonHeld;

        // Pick speed: sprint speed when sprinting, otherwise normal move speed
        float currentSpeed = isSprinting ? sprintMoveSpeed : moveSpeed;
        if (CoreManager.Instance != null)
            currentSpeed = CoreManager.Instance.GetAdjustedMoveSpeed(currentSpeed);

        // Apply horizontal velocity based on current speed, preserve vertical velocity
        // NOTE: Using rb.linearVelocity (see explanation at bottom of file)
        rb.linearVelocity = new Vector2(moveInput.x * currentSpeed, rb.linearVelocity.y);
        
        // Flip sprite to face movement direction
        // If your sprites all face left by default, flip when moving right
        if (moveInput.x != 0)
            sr.flipX = moveInput.x > 0;  // Flip horizontally when moving right (if sprites face left)
        
        // Update animation based on movement and sprint
        characterAnimator?.SetMoving(isMoving);

        // Only log when sprint state changes (to avoid spamming the console)
        if (isSprinting != wasSprinting)
        {
            Debug.Log(isSprinting
                ? $"Sprint started. speed={sprintMoveSpeed}"
                : "Sprint stopped.");
        }
        characterAnimator?.SetSprinting(isSprinting);
        wasSprinting = isSprinting;
        wasMoving = isMoving;
    }

    protected virtual bool ShouldLockMovementDuringProjectileAttacks()
    {
        return false;
    }

    /// <summary>
    /// Whether this character can use offensive actions right now (light/heavy/core burst).
    /// Characters can override to enforce stance/trade-off rules.
    /// </summary>
    protected virtual bool CanUseOffensiveAbilities()
    {
        return true;
    }

    /// <summary>
    /// Whether this character can trigger Core Burst right now.
    /// Defaults to the same gate as other offensive abilities.
    /// </summary>
    protected virtual bool CanUseCoreBurstAbility()
    {
        return CanUseOffensiveAbilities();
    }

    /// <summary>
    /// Extra jumps allowed after leaving the ground (0 = Zaphire-style single jump only).
    /// </summary>
    protected virtual int GetMaxBonusAirJumps()
    {
        return 0;
    }

    /// <summary>
    /// Vertical impulse for each bonus air jump.
    /// </summary>
    protected virtual float GetBonusAirJumpImpulse()
    {
        return jumpForce;
    }

    bool IsProjectileAttackAnimating()
    {
        return _lightAttackAnimating || _heavyAttackAnimating;
    }

    protected virtual bool ShouldFreezeAirYDuringDash()
    {
        return false;
    }

    float GetCurrentDashHorizontalSpeed()
    {
        float baseSpeed = Mathf.Max(0f, _activeDashSpeed);
        float smoothWindow = Mathf.Max(0f, dashSmoothStopDuration);
        if (smoothWindow <= 0.0001f)
            return baseSpeed;

        float remaining = Mathf.Max(0f, dashTimer);
        if (remaining >= smoothWindow)
            return baseSpeed;

        float t = Mathf.Clamp01(remaining / smoothWindow); // 1 at smooth-window start, 0 at dash end
        float easedMultiplier = Mathf.SmoothStep(Mathf.Clamp01(dashEndSpeedMultiplier), 1f, t);
        return baseSpeed * easedMultiplier;
    }

    bool IsControlLocked()
    {
        return _hurtStunTimer > 0f || _isHeavyFrozen || _coreBurstCastFreezeActive;
    }

    public override bool IsInvincible()
    {
        return _isChargedDashActive || _isHeavyFrozen;
    }

    bool IsFacingRight()
    {
        // In this project, sprites face left by default and flipX == true means facing right.
        return sr != null && sr.flipX;
    }

    /// <summary>Horizontal dash direction set when a dash starts (-1 or 1). Zero if not dashing.</summary>
    protected int GetDashDirectionSign()
    {
        return dashDirection;
    }

    void InitializeFirePointLayout()
    {
        if (projectileFirePoint == null || projectileFirePoint2 == null) return;
        _firePoint1RightLocalPos = projectileFirePoint.localPosition;
        _firePoint2RightLocalPos = projectileFirePoint2.localPosition;
        _firePointLayoutInitialized = true;
    }

    void ApplyFirePointLayoutForFacing()
    {
        if (projectileFirePoint == null || projectileFirePoint2 == null) return;
        if (!_firePointLayoutInitialized) InitializeFirePointLayout();
        if (!_firePointLayoutInitialized) return;

        bool facingRight = IsFacingRight();
        if (facingRight)
        {
            projectileFirePoint.localPosition = _firePoint1RightLocalPos;
            projectileFirePoint2.localPosition = _firePoint2RightLocalPos;
        }
        else
        {
            // Swap places when facing left.
            projectileFirePoint.localPosition = _firePoint2RightLocalPos;
            projectileFirePoint2.localPosition = _firePoint1RightLocalPos;
        }
    }

    void SetDuckState(bool value)
    {
        // Keep duck as a grounded-only animation state.
        bool shouldDuck = value && isGrounded && !isDashing;
        if (_isDucking == shouldDuck) return;
        _isDucking = shouldDuck;
        characterAnimator?.SetDucking(_isDucking);
    }

    /// <summary>
    /// Called by PlayerHealth when the player is damaged.
    /// Plays hurt animation and applies configurable stun + knockback distance.
    /// </summary>
    public override void ApplyHurtReaction(Vector2 hitFromPosition)
    {
        PlayHurtAnimationRobust();

        _hurtStunTimer = Mathf.Max(_hurtStunTimer, Mathf.Max(0f, hurtStunDuration));
        characterAnimator?.SetHurtStunned(_hurtStunTimer > 0f);
        _nextHurtAnimationReplayTime = Time.time + Mathf.Max(0.05f, hurtAnimationReplayInterval);
        SetDuckState(false);

        if (rb == null || hurtKnockbackDistance <= 0f)
            return;

        Vector2 away = ((Vector2)transform.position - hitFromPosition).normalized;
        if (away.sqrMagnitude < 0.001f)
            away = (sr != null && sr.flipX) ? Vector2.right : Vector2.left;

        float travelTime = Mathf.Max(0.01f, hurtKnockbackTravelTime);
        float peakSpeed = (hurtKnockbackDistance * 2f) / travelTime;
        _hurtKnockbackDirectionX = away.x >= 0f ? 1f : -1f;
        _hurtKnockbackDuration = travelTime;
        _hurtKnockbackTimer = travelTime;
        _hurtKnockbackPeakSpeed = peakSpeed;
        rb.linearVelocity = new Vector2(GetCurrentHurtKnockbackVelocityX(), rb.linearVelocity.y);
    }

    public override float GetHorizontalMoveInput()
    {
        return moveInput.x;
    }

    void PlayHurtAnimationRobust()
    {
        if (characterAnimator == null) return;

        if (!string.IsNullOrEmpty(hurtTriggerName))
            characterAnimator.TriggerByName(hurtTriggerName);

        // Fallback: force-play a known hurt state if trigger transitions are blocked by Animator conditions.
        if (!string.IsNullOrEmpty(hurtStateName))
            characterAnimator.TryPlayStateByNameIfExists(hurtStateName, 0f);
    }

    float GetCurrentHurtKnockbackVelocityX()
    {
        if (_hurtKnockbackTimer <= 0f || _hurtKnockbackDuration <= 0f || _hurtKnockbackPeakSpeed <= 0f)
            return 0f;

        float t = 1f - Mathf.Clamp01(_hurtKnockbackTimer / _hurtKnockbackDuration);
        // Smoothly ease from strong push to 0 (less abrupt than fixed velocity).
        float eased = 1f - Mathf.SmoothStep(0f, 1f, t);
        return _hurtKnockbackDirectionX * _hurtKnockbackPeakSpeed * eased;
    }

    /// <summary>
    /// Makes falling faster for snappier, more responsive jump feel.
    /// Only applies extra gravity when falling (not when rising).
    /// </summary>
    void ApplyBetterJump()
    {
        if (rb == null) return;

        // Only apply extra gravity when falling (y velocity is negative)
        if (rb.linearVelocity.y < 0)
        {
            // Multiply gravity by fallMultiplier to make falling faster
            // Subtracting 1 because we're adding to existing gravity
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1) * Time.deltaTime;
        }
    }

    /// <summary>
    /// Makes player jump if grounded, or performs bonus air jumps when implemented. Called when jump button is pressed.
    /// </summary>
    protected virtual void TryJump()
    {
        if (IsControlLocked()) return;

        if (isGrounded)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            _bonusAirJumpsRemaining = Mathf.Max(0, GetMaxBonusAirJumps());
            characterAnimator?.TriggerJump();
            return;
        }

        if (GetMaxBonusAirJumps() > 0 && _bonusAirJumpsRemaining > 0)
        {
            _bonusAirJumpsRemaining--;
            float vy = GetBonusAirJumpImpulse();
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, vy);
            characterAnimator?.TriggerJump();
        }
    }

    /// <summary>
    /// Starts a horizontal dash if not already dashing and cooldown has expired.
    /// Works on ground or in air.
    /// </summary>
    void TryDash()
    {
        if (IsControlLocked()) return;

        // Only allow dash if not already dashing and off cooldown (ground or air)
        if (isDashing || dashCooldownTimer > 0f)
            return;

        // Determine dash direction: use input if available, otherwise use facing direction
        float dir = moveInput.x;
        if (Mathf.Abs(dir) < 0.1f)
        {
            // If sprites face left by default and we flip when moving right,
            // then flipX == true means facing right
            dir = (sr != null && sr.flipX) ? 1f : -1f;
        }
        dashDirection = dir >= 0 ? 1 : -1;

        bool isEmpoweredDash = IsEmpoweredDashAvailable();
        SetEmpoweredDashAnimatorState(isEmpoweredDash);

        float selectedSpeed = Mathf.Max(0.01f, isEmpoweredDash ? chargedDashSpeed : regularDashSpeed);
        float selectedDistance = Mathf.Max(0f, isEmpoweredDash ? chargedDashDistance : regularDashDistance);
        float selectedDuration = selectedDistance / selectedSpeed;

        // Explicitly request charged-vs-regular dash animation path.
        // If Animator has "ChargedDash" trigger, it will be used for charged dashes.
        // Otherwise it falls back to "Dash" and uses IsCharged bool conditions.
        TriggerEmpoweredDashAnimation(isEmpoweredDash);

        _activeDashSpeed = selectedSpeed;
        _isChargedDashActive = isEmpoweredDash;
        _dashAirFreezeActive = ShouldFreezeAirYDuringDash() && !isGrounded;
        if (_dashAirFreezeActive && rb != null)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
        RefreshGravitySuppression();
        isDashing = selectedDuration > 0.0001f;
        dashTimer = selectedDuration;
        dashCooldownTimer = dashCooldown;
        if (!isDashing)
        {
            characterAnimator?.SetDashing(false);
            SetEmpoweredDashAnimatorState(false);
            _isChargedDashActive = false;
            _dashAirFreezeActive = false;
            RefreshGravitySuppression();
        }

        if (_isChargedDashActive)
        {
            _chargedDashHitTargetIds.Clear();
            RestoreChargedDashIgnoredCollisions();
            _chargedDashPhaseThroughLayersHeld = false;
            if (ShouldChargedDashPhaseThroughEnemyLayers())
            {
                SetPhaseThroughLayers(chargedDashPhaseThroughLayers, true);
                _chargedDashPhaseThroughLayersHeld = true;
            }
        }

        Debug.Log($"Dash started. {GetEmpoweredDashLabel()}={isEmpoweredDash}, dir={dashDirection}, speed={selectedSpeed}, distance={selectedDistance}, duration={selectedDuration}, cooldown={dashCooldown}");
    }

    void CancelDashEarly()
    {
        if (!isDashing) return;
        EndDash(cancelled: true);
    }

    void EndDash(bool cancelled)
    {
        isDashing = false;
        _activeDashSpeed = 0f;
        _dashAirFreezeActive = false;
        RefreshGravitySuppression();

        // End dash animation state immediately when dash stops (natural or cancelled).
        characterAnimator?.SetDashing(false);
        SetEmpoweredDashAnimatorState(false);

        if (_isChargedDashActive)
        {
            _isChargedDashActive = false;
            RestoreChargedDashIgnoredCollisions();
            if (_chargedDashPhaseThroughLayersHeld)
            {
                SetPhaseThroughLayers(chargedDashPhaseThroughLayers, false);
                _chargedDashPhaseThroughLayersHeld = false;
            }
        }

        if (cancelled)
            Debug.Log("Dash cancelled early by button release.");
    }

    /// <summary>
    /// Gets grounded state right now (overlap + body-touch fallback).
    /// Useful when attack input fires before Update so we choose correct air/ground animation.
    /// </summary>
    protected bool ComputeGroundedNow()
    {
        if (groundCheck == null)
            return isGrounded;

        bool circleHit = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        bool bodyHit = rb != null && rb.IsTouchingLayers(groundLayer);
        return circleHit || bodyHit;
    }

    /// <summary>
    /// True when light/heavy (and Bubble Blum air hammer queue) should use air variants:
    /// not overlapping ground, or moving vertically enough (jump / double-jump / fall) while overlap is ambiguous.
    /// </summary>
    protected bool ComputeUseAirCombatMoves()
    {
        if (!ComputeGroundedNow())
            return true;
        if (rb != null && Mathf.Abs(rb.linearVelocity.y) > airAttackVerticalSpeedThreshold)
            return true;
        return false;
    }

    /// <summary>
    /// Zaphire-style charged dash phases through enemy layers. Bubble Blum overrides to false while bubbled.
    /// </summary>
    protected virtual bool ShouldChargedDashPhaseThroughEnemyLayers()
    {
        return true;
    }

    /// <summary>
    /// Hook before charged-dash damage and optional collision-ignore (e.g. Bubble Blum shield dash bounce).
    /// </summary>
    protected virtual void PrepareChargedDashHit(Collider2D hitCollider, Component damageableRoot)
    {
    }

    // ============================================
    // COMBAT & ABILITIES (Light/Heavy/HealingCore/PowerCore/CoreBurst)
    // ============================================
    
    /// <summary>
    /// Light attack (was Attack A).
    /// - Projectile spawns only when Animation Event calls <see cref="OnLightAttackSpawnProjectile"/> on this object (same GameObject as Animator).
    /// - Rapid presses restart the light animation; each spawn still goes through the event.
    /// </summary>
    protected virtual void TryLightAttack()
    {
        if (!CanUseOffensiveAbilities()) return;
        if (!TryBeginLightAttackWindow())
            return;

        bool useAirVariant = ComputeUseAirCombatMoves();
        characterAnimator?.SetGrounded(!useAirVariant);
        _queuedLightBouncePattern = ResolveLightAttackBouncePatternFromInput();
        PlayLightAttackAnimation(useAirVariant);

        Invoke(nameof(EndLightAttackWindow), GetLightAttackWindowDuration());
    }

    /// <summary>Guards and shared state when starting a light attack window.</summary>
    protected bool TryBeginLightAttackWindow()
    {
        if (IsControlLocked()) return false;

        if (isChargingHealingCore || isChargingPowerCore)
            return false;
        if (attackTimer > 0f && !_lightAttackAnimating)
            return false;
        if (Time.time < _nextLightAttackAllowedTime)
            return false;

        CancelInvoke(nameof(EndLightAttackWindow));

        _lightAttackAnimating = true;
        isAttacking = true;
        attackTimer = lightAttackChainAttackTimer;

        _nextLightAttackAllowedTime = Time.time + lightAttackInputMinInterval;
        return true;
    }

    /// <summary>How long until <see cref="EndLightAttackWindow"/> runs after light input (default: light clip window).</summary>
    protected virtual float GetLightAttackWindowDuration()
    {
        return lightAttackEndDelay;
    }

    /// <summary>
    /// Maps directional input at light-attack press time to projectile bounce pattern.
    /// - Down + Light => LowForward
    /// - Up + Light => HighForward
    /// - Neutral/Left/Right + Light => RicochetReverse
    /// </summary>
    protected virtual Projectile.ProjectileBouncePattern ResolveLightAttackBouncePatternFromInput()
    {
        if (moveInput.y <= -0.35f)
            return Projectile.ProjectileBouncePattern.LowForward;
        if (moveInput.y >= 0.35f)
            return Projectile.ProjectileBouncePattern.HighForward;
        return Projectile.ProjectileBouncePattern.RicochetReverse;
    }

    /// <summary>Default: Zaphire-style light triggers. Override for character-specific sequences.</summary>
    protected virtual void PlayLightAttackAnimation(bool useAirVariant)
    {
        characterAnimator?.RestartLightAttack(useAirVariant);
    }

    /// <summary>
    /// Animation Event: call from light attack clip at the frame the shot should appear.
    /// </summary>
    public void OnLightAttackSpawnProjectile()
    {
        FireLightAttackProjectile();
    }

    protected void EndLightAttackWindow()
    {
        _lightAttackAnimating = false;
        EndAttack();
    }

    protected void FireLightAttackProjectile()
    {
        if (lightAttackProjectilePrefab == null || projectileFirePoint == null) return;

        SpawnProjectile(lightAttackProjectilePrefab, projectileFirePoint, GetForwardDirection(), _queuedLightBouncePattern);

        // Inform CoreManager that the player fired a shot so risk logic can drain power bars if needed.
        if (CoreManager.Instance != null)
            CoreManager.Instance.OnPlayerShotFired();
    }
    
    /// <summary>
    /// Heavy attack (was Attack B).
    /// - Optional projectile: Animation Event <see cref="OnHeavyAttackSpawnProjectile"/> when <see cref="heavyAttackProjectilePrefab"/> is set.
    /// - Rapid heavy presses restart the heavy animation (same rules as light).
    /// </summary>
    protected virtual void TryHeavyAttack()
    {
        if (!CanUseOffensiveAbilities()) return;
        if (IsControlLocked()) return;

        if (isChargingHealingCore || isChargingPowerCore)
            return;
        if (_lightAttackAnimating)
            return;
        if (attackTimer > 0f && !_heavyAttackAnimating)
            return;
        if (isAttacking && !_heavyAttackAnimating)
            return;
        if (Time.time < _nextHeavyAttackAllowedTime)
            return;
        if (!TryConsumeHeavyAttackResource())
            return;

        CancelInvoke(nameof(EndHeavyAttackWindow));

        _heavyAttackAnimating = true;
        isAttacking = true;
        attackTimer = heavyAttackChainAttackTimer;

        bool useAirHeavy = ComputeUseAirCombatMoves();
        characterAnimator?.SetGrounded(!useAirHeavy);
        bool shouldFreezeHeavy = ShouldFreezeDuringHeavyAttack(useAirHeavy);
        float postHeavyFreezeDuration = Mathf.Max(0f, GetPostHeavyEndFreezeDuration(useAirHeavy));

        if (shouldFreezeHeavy)
        {
            _isHeavyFrozen = true;
            SetPhaseThroughLayers(heavyFreezePhaseThroughLayers, true);
            SetHeavyFreezeActive(true);
        }
        else
        {
            _isHeavyFrozen = false;
            SetHeavyFreezeActive(false);
            SetPhaseThroughLayers(heavyFreezePhaseThroughLayers, false);
        }

        PlayHeavyAttackAnimation(useAirHeavy);

        _nextHeavyAttackAllowedTime = Time.time + heavyAttackInputMinInterval;

        float heavyAnimDuration = GetHeavyAttackWindowDuration();
        Invoke(nameof(EndHeavyAttackWindow), heavyAnimDuration);

        float delayedSpawnTime = heavyAnimDuration + Mathf.Max(0f, heavyProjectileDelayAfterAnimation);
        float unfreezeTime = Mathf.Max(Mathf.Max(0f, heavyFreezeMinDuration), delayedSpawnTime + Mathf.Max(0f, heavyUnfreezeDelayAfterSpawn));

        CancelInvoke(nameof(SpawnHeavyProjectilesDelayed));
        CancelInvoke(nameof(ReleaseHeavyFreeze));
        if (useDelayedHeavyProjectileSpawn)
            Invoke(nameof(SpawnHeavyProjectilesDelayed), delayedSpawnTime);
        if (shouldFreezeHeavy)
        {
            Invoke(nameof(ReleaseHeavyFreeze), unfreezeTime);
        }
        else if (postHeavyFreezeDuration > 0f)
        {
            _pendingPostHeavyFreezeDuration = postHeavyFreezeDuration;
            CancelInvoke(nameof(BeginPostHeavyEndFreeze));
            Invoke(nameof(BeginPostHeavyEndFreeze), heavyAnimDuration);
        }
    }

    /// <summary>How long until <see cref="EndHeavyAttackWindow"/> runs after heavy input (default: heavy clip window).</summary>
    protected virtual float GetHeavyAttackWindowDuration()
    {
        return heavyAttackEndDelay;
    }

    /// <summary>Default: Zaphire-style heavy triggers. Override for character-specific sequences.</summary>
    protected virtual void PlayHeavyAttackAnimation(bool useAirHeavy)
    {
        characterAnimator?.RestartHeavyAttack(useAirHeavy);
    }

    /// <summary>
    /// Whether this heavy attack should freeze movement (default true).
    /// Character controllers can disable freeze for specific heavy variants.
    /// </summary>
    protected virtual bool ShouldFreezeDuringHeavyAttack(bool useAirHeavy)
    {
        return true;
    }

    /// <summary>
    /// Optional tiny freeze at the end of heavy (after animation window). Default: none.
    /// </summary>
    protected virtual float GetPostHeavyEndFreezeDuration(bool useAirHeavy)
    {
        return 0f;
    }

    void BeginPostHeavyEndFreeze()
    {
        float duration = Mathf.Max(0f, _pendingPostHeavyFreezeDuration);
        _pendingPostHeavyFreezeDuration = 0f;
        if (duration <= 0f) return;

        SetHeavyFreezeActive(true);
        CancelInvoke(nameof(ReleaseHeavyFreeze));
        Invoke(nameof(ReleaseHeavyFreeze), duration);
    }

    /// <summary>
    /// Called when heavy attack starts to consume character-specific resources.
    /// Default behavior spends charged cores.
    /// </summary>
    protected virtual bool TryConsumeHeavyAttackResource()
    {
        return CoreManager.Instance != null && CoreManager.Instance.UseChargedCores(Mathf.Max(1, heavyAttackCoreCost));
    }

    /// <summary>
    /// Whether this character should use empowered dash (Zaphire: charged cores).
    /// </summary>
    protected virtual bool IsEmpoweredDashAvailable()
    {
        return CoreManager.Instance != null && CoreManager.Instance.GetChargedCores() >= 2;
    }

    /// <summary>
    /// Updates animator bool that marks empowered dash state.
    /// Default uses IsCharged.
    /// </summary>
    protected virtual void SetEmpoweredDashAnimatorState(bool value)
    {
        characterAnimator?.SetCharged(value);
    }

    /// <summary>
    /// Triggers dash animation for normal vs empowered dash.
    /// </summary>
    protected virtual void TriggerEmpoweredDashAnimation(bool empowered)
    {
        characterAnimator?.TriggerDashVariant(empowered);
    }

    /// <summary>
    /// Debug label for empowered dash state.
    /// </summary>
    protected virtual string GetEmpoweredDashLabel()
    {
        return "charged";
    }

    /// <summary>
    /// Animation Event: call from heavy attack clip when the projectile should spawn (only if prefab assigned).
    /// </summary>
    public void OnHeavyAttackSpawnProjectile()
    {
        if (useDelayedHeavyProjectileSpawn) return;
        FireHeavyAttackProjectile();
    }

    protected void EndHeavyAttackWindow()
    {
        _heavyAttackAnimating = false;
        EndAttack();
    }

    /// <summary>
    /// Transforms for heavy projectiles: first = forward, second = opposite. Override for character-specific origins.
    /// </summary>
    protected virtual void GetHeavyAttackFirePointPair(out Transform point1, out Transform point2)
    {
        point1 = projectileFirePoint;
        point2 = projectileFirePoint2;
    }

    protected void FireHeavyAttackProjectile()
    {
        GetHeavyAttackFirePointPair(out Transform fp1, out Transform fp2);
        if (fp1 == null) return;

        Projectile fp1Prefab = GetHeavyProjectileForPoint(true);
        Projectile fp2Prefab = GetHeavyProjectileForPoint(false);

        bool spawned1 = SpawnProjectile(fp1Prefab, fp1, GetForwardDirection());
        bool spawned2 = fp2 != null && SpawnProjectile(fp2Prefab, fp2, -GetForwardDirection());

        if (CoreManager.Instance != null)
        {
            if (spawned1) CoreManager.Instance.OnPlayerShotFired();
            if (spawned2)
                CoreManager.Instance.OnPlayerShotFired();
        }
    }

    void SpawnHeavyProjectilesDelayed()
    {
        GetHeavyAttackFirePointPair(out Transform p1, out Transform p2);
        if (p1 == null) return;

        int count = Mathf.Max(1, heavyProjectileCount);
        float spacing = Mathf.Max(0f, heavyProjectileVerticalSpacing);
        float centerOffset = (count - 1) * 0.5f;
        Vector2 forward = GetForwardDirection();
        int shotsSpawned = 0;

        for (int i = 0; i < count; i++)
        {
            if (p2 != null)
            {
                // FirePoint1 shoots forward, FirePoint2 shoots opposite.
                Transform point = (i % 2 == 0) ? p1 : p2;
                Vector2 dir = (i % 2 == 0) ? forward : -forward;
                Projectile prefabToUse = (i % 2 == 0) ? GetHeavyProjectileForPoint(true) : GetHeavyProjectileForPoint(false);
                if (SpawnProjectile(prefabToUse, point, dir))
                    shotsSpawned++;
            }
            else
            {
                // Fallback layout when only one fire point exists.
                float yOffset = (i - centerOffset) * spacing;
                Vector3 spawnPos = p1.position + new Vector3(0f, yOffset, 0f);
                Projectile prefabToUse = GetHeavyProjectileForPoint(true);
                if (prefabToUse != null)
                {
                    Projectile proj = Instantiate(prefabToUse, spawnPos, Quaternion.identity);
                    // Ensure delayed heavy projectiles use the same player hit path and scaling rules.
                    proj.owner = transform;
                    proj.isPlayerProjectile = true;
                    proj.SetDirection(forward);
                    shotsSpawned++;
                }
            }
        }

        if (CoreManager.Instance != null)
        {
            for (int i = 0; i < shotsSpawned; i++)
                CoreManager.Instance.OnPlayerShotFired();
        }
    }

    void ReleaseHeavyFreeze()
    {
        SetHeavyFreezeActive(false);
        SetPhaseThroughLayers(heavyFreezePhaseThroughLayers, false);
    }

    Vector2 GetForwardDirection()
    {
        return IsFacingRight() ? Vector2.right : Vector2.left;
    }

    Projectile GetHeavyProjectileForPoint(bool isFirePoint1)
    {
        if (isFirePoint1)
        {
            if (heavyAttackFirePoint1ProjectilePrefab != null) return heavyAttackFirePoint1ProjectilePrefab;
        }
        else
        {
            if (heavyAttackFirePoint2ProjectilePrefab != null) return heavyAttackFirePoint2ProjectilePrefab;
            if (heavyAttackFirePoint1ProjectilePrefab != null) return heavyAttackFirePoint1ProjectilePrefab;
        }

        if (heavyAttackStrongProjectilePrefab != null) return heavyAttackStrongProjectilePrefab;
        return heavyAttackProjectilePrefab;
    }

    bool SpawnProjectile(Projectile prefab, Transform firePoint, Vector2 direction, Projectile.ProjectileBouncePattern? bouncePatternOverride = null)
    {
        if (prefab == null || firePoint == null) return false;
        Projectile proj = Instantiate(prefab, firePoint.position, Quaternion.identity);
        // Ensure player-fired projectiles don't immediately collide with the player and always use player targeting.
        proj.owner = transform;
        proj.isPlayerProjectile = true;
        proj.SetDirection(direction);
        if (bouncePatternOverride.HasValue)
            proj.SetBouncePattern(bouncePatternOverride.Value);
        return true;
    }

    void SetHeavyFreezeActive(bool active)
    {
        _isHeavyFrozen = active;
        if (active && rb != null)
            rb.linearVelocity = Vector2.zero;
        RefreshGravitySuppression();
    }

    void RefreshGravitySuppression()
    {
        if (rb == null) return;

        bool shouldSuppress = _isHeavyFrozen || _dashAirFreezeActive || _coreBurstAirFreezeActive || _coreBurstCastFreezeActive;
        if (shouldSuppress)
        {
            if (!_gravitySuppressed)
                _cachedGravityScale = rb.gravityScale;
            rb.gravityScale = 0f;
            _gravitySuppressed = true;
        }
        else if (_gravitySuppressed)
        {
            rb.gravityScale = _cachedGravityScale;
            _gravitySuppressed = false;
        }
    }

    void SetPhaseThroughLayers(LayerMask mask, bool enable)
    {
        int playerLayer = gameObject.layer;
        int bits = mask.value;
        for (int layer = 0; layer < 32; layer++)
        {
            int bit = 1 << layer;
            if ((bits & bit) == 0) continue;

            if (enable)
            {
                _phaseLayerRefCount[layer]++;
                if (_phaseLayerRefCount[layer] == 1)
                    Physics2D.IgnoreLayerCollision(playerLayer, layer, true);
            }
            else
            {
                if (_phaseLayerRefCount[layer] <= 0) continue;
                _phaseLayerRefCount[layer]--;
                if (_phaseLayerRefCount[layer] == 0)
                    Physics2D.IgnoreLayerCollision(playerLayer, layer, false);
            }
        }
    }

    void UpdateCoreBurstOutline()
    {
        bool coreBurstActive = showCoreBurstOutline && CoreManager.Instance != null && CoreManager.Instance.IsInCoreBurst;
        bool weakenedActive = showWeakenedOutline && CoreManager.Instance != null && CoreManager.Instance.IsInWeakenedState;
        if (!coreBurstActive && !weakenedActive)
        {
            if (_coreBurstOutlineRenderer != null)
                _coreBurstOutlineRenderer.enabled = false;
            return;
        }

        if (sr == null || sr.sprite == null) return;
        EnsureCoreBurstOutlineRenderer();
        if (_coreBurstOutlineRenderer == null) return;

        _coreBurstOutlineRenderer.enabled = true;
        _coreBurstOutlineRenderer.sprite = sr.sprite;
        _coreBurstOutlineRenderer.flipX = sr.flipX;
        _coreBurstOutlineRenderer.flipY = sr.flipY;
        _coreBurstOutlineRenderer.sortingLayerID = sr.sortingLayerID;
        _coreBurstOutlineRenderer.sortingOrder = sr.sortingOrder + visualSorting.coreBurstOutlineSortingOrderOffset;
        _coreBurstOutlineRenderer.transform.localPosition = Vector3.zero;
        
        Color outlineColor;
        float minA;
        float maxA;
        float pulseSpeed;
        float scale;
        if (coreBurstActive)
        {
            outlineColor = coreBurstOutlineColor;
            minA = Mathf.Min(coreBurstOutlineMinAlpha, coreBurstOutlineMaxAlpha);
            maxA = Mathf.Max(coreBurstOutlineMinAlpha, coreBurstOutlineMaxAlpha);
            pulseSpeed = Mathf.Max(0.01f, coreBurstOutlinePulseSpeed);
            scale = Mathf.Max(1f, coreBurstOutlineScale);
        }
        else
        {
            outlineColor = weakenedOutlineColor;
            minA = Mathf.Min(weakenedOutlineMinAlpha, weakenedOutlineMaxAlpha);
            maxA = Mathf.Max(weakenedOutlineMinAlpha, weakenedOutlineMaxAlpha);
            pulseSpeed = Mathf.Max(0.01f, weakenedOutlinePulseSpeed);
            scale = Mathf.Max(1f, weakenedOutlineScale);
        }

        _coreBurstOutlineRenderer.transform.localScale = Vector3.one * scale;
        float t = Mathf.PingPong(Time.time * pulseSpeed, 1f);
        float alpha = Mathf.Lerp(minA, maxA, t);
        Color c = outlineColor;
        c.a = alpha;
        _coreBurstOutlineRenderer.color = c;
    }

    void UpdateCoreBurstAfterimages()
    {
        bool shouldShow = showCoreBurstAfterimages && CoreManager.Instance != null && CoreManager.Instance.IsInCoreBurst;
        if (!shouldShow)
        {
            if (_coreBurstAfterimage1Renderer != null)
                _coreBurstAfterimage1Renderer.enabled = false;
            if (_coreBurstAfterimage2Renderer != null)
                _coreBurstAfterimage2Renderer.enabled = false;
            if (_coreBurstAfterimage1GlowRenderer != null)
                _coreBurstAfterimage1GlowRenderer.enabled = false;
            if (_coreBurstAfterimage2GlowRenderer != null)
                _coreBurstAfterimage2GlowRenderer.enabled = false;
            _coreBurstAfterimageSnapshots.Clear();
            return;
        }

        if (sr == null || sr.sprite == null) return;
        EnsureCoreBurstAfterimageRenderers();
        if (_coreBurstAfterimage1Renderer == null || _coreBurstAfterimage2Renderer == null) return;

        float now = Time.time;
        _coreBurstAfterimageSnapshots.Add(new CoreBurstAfterimageSnapshot
        {
            time = now,
            position = transform.position,
            scale = transform.localScale,
            sprite = sr.sprite,
            flipX = sr.flipX,
            flipY = sr.flipY
        });

        float maxDelay = Mathf.Max(Mathf.Max(0f, coreBurstAfterimage1Delay), Mathf.Max(0f, coreBurstAfterimage2Delay));
        float pruneBefore = now - maxDelay - 0.5f;
        while (_coreBurstAfterimageSnapshots.Count > 0 && _coreBurstAfterimageSnapshots[0].time < pruneBefore)
            _coreBurstAfterimageSnapshots.RemoveAt(0);

        ApplyCoreBurstAfterimage(
            _coreBurstAfterimage1Renderer,
            _coreBurstAfterimage1GlowRenderer,
            now - Mathf.Max(0f, coreBurstAfterimage1Delay),
            Mathf.Clamp01(coreBurstAfterimage1Alpha),
            Mathf.Max(0f, coreBurstAfterimage1Brightness),
            Mathf.Max(0f, coreBurstAfterimage1GlowStrength),
            visualSorting.coreBurstAfterimage1SortingOrderOffset
        );
        ApplyCoreBurstAfterimage(
            _coreBurstAfterimage2Renderer,
            _coreBurstAfterimage2GlowRenderer,
            now - Mathf.Max(0f, coreBurstAfterimage2Delay),
            Mathf.Clamp01(coreBurstAfterimage2Alpha),
            Mathf.Max(0f, coreBurstAfterimage2Brightness),
            Mathf.Max(0f, coreBurstAfterimage2GlowStrength),
            visualSorting.coreBurstAfterimage2SortingOrderOffset
        );
    }

    void ApplyCoreBurstAfterimage(
        SpriteRenderer target,
        SpriteRenderer glowTarget,
        float targetTime,
        float alpha,
        float brightness,
        float glowStrength,
        int sortOffset
    )
    {
        if (!TryGetCoreBurstAfterimageSnapshot(targetTime, out CoreBurstAfterimageSnapshot snap))
        {
            target.enabled = false;
            if (glowTarget != null)
                glowTarget.enabled = false;
            return;
        }

        target.enabled = true;
        target.sprite = snap.sprite;
        target.flipX = snap.flipX;
        target.flipY = snap.flipY;
        target.sortingLayerID = sr.sortingLayerID;
        target.sortingOrder = sr.sortingOrder + sortOffset;
        target.transform.position = snap.position;
        target.transform.localScale = snap.scale;
        Color c = coreBurstAfterimageColor * brightness;
        c.a = alpha;
        target.color = c;

        if (glowTarget == null) return;
        if (!showCoreBurstAfterimageGlow || glowStrength <= 0f)
        {
            glowTarget.enabled = false;
            return;
        }

        glowTarget.enabled = true;
        glowTarget.sprite = snap.sprite;
        glowTarget.flipX = snap.flipX;
        glowTarget.flipY = snap.flipY;
        glowTarget.sortingLayerID = sr.sortingLayerID;
        glowTarget.sortingOrder = sr.sortingOrder + sortOffset + visualSorting.coreBurstAfterimageGlowSortingOrderOffset;
        glowTarget.transform.position = snap.position;
        glowTarget.transform.localScale = snap.scale * Mathf.Max(1f, coreBurstAfterimageGlowScale);
        Color glow = coreBurstAfterimageGlowColor * glowStrength;
        glow.a = Mathf.Clamp01(alpha * glowStrength);
        glowTarget.color = glow;
    }

    bool TryGetCoreBurstAfterimageSnapshot(float targetTime, out CoreBurstAfterimageSnapshot snapshot)
    {
        for (int i = _coreBurstAfterimageSnapshots.Count - 1; i >= 0; i--)
        {
            if (_coreBurstAfterimageSnapshots[i].time <= targetTime)
            {
                snapshot = _coreBurstAfterimageSnapshots[i];
                return true;
            }
        }

        snapshot = default;
        return false;
    }

    void EnsureCoreBurstAfterimageRenderers()
    {
        if (_coreBurstAfterimage1Renderer == null)
            _coreBurstAfterimage1Renderer = CreateCoreBurstAfterimageRenderer("CoreBurstAfterimage_1");
        if (_coreBurstAfterimage2Renderer == null)
            _coreBurstAfterimage2Renderer = CreateCoreBurstAfterimageRenderer("CoreBurstAfterimage_2");
        if (_coreBurstAfterimage1GlowRenderer == null)
            _coreBurstAfterimage1GlowRenderer = CreateCoreBurstAfterimageRenderer("CoreBurstAfterimageGlow_1");
        if (_coreBurstAfterimage2GlowRenderer == null)
            _coreBurstAfterimage2GlowRenderer = CreateCoreBurstAfterimageRenderer("CoreBurstAfterimageGlow_2");
    }

    SpriteRenderer CreateCoreBurstAfterimageRenderer(string name)
    {
        GameObject go = new GameObject(name);
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        if (sr != null)
        {
            renderer.sharedMaterial = sr.sharedMaterial;
            renderer.sortingLayerID = sr.sortingLayerID;
            int minOffset = Mathf.Min(visualSorting.coreBurstAfterimage1SortingOrderOffset, visualSorting.coreBurstAfterimage2SortingOrderOffset);
            renderer.sortingOrder = sr.sortingOrder + minOffset;
        }
        renderer.enabled = false;
        return renderer;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
    }

    void EnsureCoreBurstOutlineRenderer()
    {
        if (_coreBurstOutlineRenderer != null) return;

        Transform child = transform.Find("CoreBurstOutline");
        GameObject outlineGO;
        if (child != null)
            outlineGO = child.gameObject;
        else
        {
            outlineGO = new GameObject("CoreBurstOutline");
            outlineGO.transform.SetParent(transform, false);
        }

        _coreBurstOutlineRenderer = outlineGO.GetComponent<SpriteRenderer>();
        if (_coreBurstOutlineRenderer == null)
            _coreBurstOutlineRenderer = outlineGO.AddComponent<SpriteRenderer>();

        if (sr != null)
        {
            _coreBurstOutlineRenderer.sharedMaterial = sr.sharedMaterial;
            _coreBurstOutlineRenderer.sortingLayerID = sr.sortingLayerID;
            _coreBurstOutlineRenderer.sortingOrder = sr.sortingOrder + visualSorting.coreBurstOutlineSortingOrderOffset;
        }

        _coreBurstOutlineRenderer.enabled = false;
    }

    // ============================================
    // CORE ABILITY CHARGING (Hold-to-Charge System)
    // ============================================

    /// <summary>
    /// Starts charging HealingCore when button is pressed.
    /// </summary>
    void StartChargingHealingCore()
    {
        if (IsControlLocked()) return;

        // Don't start charging if already attacking or on cooldown
        if (attackTimer > 0f || isAttacking || isChargingPowerCore)
            return;

        isHoldingHealingCore = true;
        isChargingHealingCore = true;
        healingCoreHoldTimer = 0f;

        // Small camera shake at the start of HealingCore charge
        if (CameraFollow.Instance != null)
            CameraFollow.Instance.ShakeSmall();
        // Start shaking the active core icon
        if (CoreManager.Instance != null)
            CoreManager.Instance.SetActiveCoreShaking(true);

        Debug.Log("Started charging HealingCore...");
    }

    /// <summary>
    /// Cancels HealingCore charge if button is released early.
    /// </summary>
    void CancelChargingHealingCore()
    {
        if (isChargingHealingCore && healingCoreHoldTimer < healingCoreHoldDuration)
        {
            // Button released before full charge - cancel
            Debug.Log("HealingCore charge cancelled (released early)");
            ResetHealingCoreCharge();
        }
        
        isHoldingHealingCore = false;
        // Stop shaking core icon on cancel
        if (CoreManager.Instance != null)
            CoreManager.Instance.SetActiveCoreShaking(false);
    }

    /// <summary>
    /// Starts charging PowerCore when button is pressed.
    /// </summary>
    void StartChargingPowerCore()
    {
        if (IsControlLocked()) return;

        // Don't start charging if already attacking or on cooldown
        if (attackTimer > 0f || isAttacking || isChargingHealingCore)
            return;

        isHoldingPowerCore = true;
        isChargingPowerCore = true;
        powerCoreHoldTimer = 0f;

        // Small camera shake at the start of PowerCore charge
        if (CameraFollow.Instance != null)
            CameraFollow.Instance.ShakeSmall();
        // Start shaking the active core icon
        if (CoreManager.Instance != null)
            CoreManager.Instance.SetActiveCoreShaking(true);

        Debug.Log("Started charging PowerCore...");
    }

    /// <summary>
    /// Cancels PowerCore charge if button is released early.
    /// </summary>
    void CancelChargingPowerCore()
    {
        if (isChargingPowerCore && powerCoreHoldTimer < powerCoreHoldDuration)
        {
            // Button released before full charge - cancel
            Debug.Log("PowerCore charge cancelled (released early)");
            ResetPowerCoreCharge();
        }
        
        isHoldingPowerCore = false;
        // Stop shaking core icon on cancel
        if (CoreManager.Instance != null)
            CoreManager.Instance.SetActiveCoreShaking(false);
    }

    /// <summary>
    /// Updates the charging timers for both core abilities.
    /// Called every frame in Update().
    /// </summary>
    void UpdateCoreAbilityCharging()
    {
        // Update HealingCore charging
        if (isChargingHealingCore && isHoldingHealingCore)
        {
            healingCoreHoldTimer += Time.deltaTime;
            
            // Update animator with charging state and progress
            float progress = GetHealingCoreChargeProgress();
            characterAnimator?.SetHealingCoreCharging(true, progress);
            
            // Check if fully charged
            if (healingCoreHoldTimer >= healingCoreHoldDuration)
            {
                ActivateHealingCore();
            }
        }
        else
        {
            // Not charging - reset animator parameters
            characterAnimator?.SetHealingCoreCharging(false, 0f);
        }

        // Update PowerCore charging
        if (isChargingPowerCore && isHoldingPowerCore)
        {
            powerCoreHoldTimer += Time.deltaTime;
            
            // Update animator with charging state and progress
            float progress = GetPowerCoreChargeProgress();
            characterAnimator?.SetPowerCoreCharging(true, progress);
            
            // Check if fully charged
            if (powerCoreHoldTimer >= powerCoreHoldDuration)
            {
                ActivatePowerCore();
            }
        }
        else
        {
            // Not charging - reset animator parameters
            characterAnimator?.SetPowerCoreCharging(false, 0f);
        }
    }

    /// <summary>
    /// Activates HealingCore ability after full charge.
    /// </summary>
    void ActivateHealingCore()
    {
        if (attackTimer > 0f || isAttacking)
        {
            ResetHealingCoreCharge();
            return;
        }

        // Spend a core to heal (updates PlayerHealth and core UI)
        if (CoreManager.Instance == null || !CoreManager.Instance.UseCoreForHeal())
        {
            Debug.Log("HealingCore tried to activate but no charged cores were available.");
            ResetHealingCoreCharge();
            return;
        }

        isAttacking = true;
        attackTimer = attackCooldown;

        // Reset charging state
        ResetHealingCoreCharge();

        // Trigger the ability
        characterAnimator?.TriggerHealingCore();
        if (PlayerHealth.Instance != null)
            PlayerHealth.Instance.PlayHealingCoreFlicker();
        Debug.Log("HealingCore activated!");

        // Small camera shake at the end of a successful charge
        if (CameraFollow.Instance != null)
            CameraFollow.Instance.ShakeSmall();
        // Stop shaking the active core icon
        if (CoreManager.Instance != null)
            CoreManager.Instance.SetActiveCoreShaking(false);

        // Duration can be tweaked based on your animation length
        Invoke(nameof(EndAttack), 0.7f);
    }

    /// <summary>
    /// Activates PowerCore ability after full charge.
    /// </summary>
    void ActivatePowerCore()
    {
        if (attackTimer > 0f || isAttacking)
        {
            ResetPowerCoreCharge();
            return;
        }

        // Spend a core to power up (updates power level and UI)
        if (CoreManager.Instance == null || !CoreManager.Instance.UseCoreForPowerUp())
        {
            Debug.Log("PowerCore tried to activate but no charged cores were available or power is maxed.");
            ResetPowerCoreCharge();
            return;
        }

        isAttacking = true;
        attackTimer = attackCooldown;

        // Reset charging state
        ResetPowerCoreCharge();

        // Trigger the ability
        characterAnimator?.TriggerPowerCore();
        if (PlayerHealth.Instance != null)
            PlayerHealth.Instance.PlayPowerCoreFlicker();
        Debug.Log("PowerCore activated!");

        // Small camera shake at the end of a successful charge
        if (CameraFollow.Instance != null)
            CameraFollow.Instance.ShakeSmall();
        // Stop shaking the active core icon
        if (CoreManager.Instance != null)
            CoreManager.Instance.SetActiveCoreShaking(false);

        Invoke(nameof(EndAttack), 0.7f);
    }

    /// <summary>
    /// Resets HealingCore charging state.
    /// </summary>
    void ResetHealingCoreCharge()
    {
        isChargingHealingCore = false;
        isHoldingHealingCore = false;
        healingCoreHoldTimer = 0f;
    }

    /// <summary>
    /// Resets PowerCore charging state.
    /// </summary>
    void ResetPowerCoreCharge()
    {
        isChargingPowerCore = false;
        isHoldingPowerCore = false;
        powerCoreHoldTimer = 0f;
    }

    /// <summary>
    /// Gets the current HealingCore charge progress (0.0 to 1.0).
    /// Useful for UI progress bars or visual feedback.
    /// </summary>
    public float GetHealingCoreChargeProgress()
    {
        if (!isChargingHealingCore) return 0f;
        return Mathf.Clamp01(healingCoreHoldTimer / healingCoreHoldDuration);
    }

    /// <summary>
    /// Gets the current PowerCore charge progress (0.0 to 1.0).
    /// Useful for UI progress bars or visual feedback.
    /// </summary>
    public float GetPowerCoreChargeProgress()
    {
        if (!isChargingPowerCore) return 0f;
        return Mathf.Clamp01(powerCoreHoldTimer / powerCoreHoldDuration);
    }

    /// <summary>
    /// Core Burst ability (your "super" move).
    /// Activated by pressing HealingCore + PowerCore simultaneously.
    /// Animation only for now – damage/effects can be added later.
    /// </summary>
    void TryCoreBurst()
    {
        if (!CanUseCoreBurstAbility()) return;
        if (IsControlLocked()) return;

        if (attackTimer > 0f || isAttacking)
            return;

        // Require 5 charged cores and CoreManager approval before starting Core Burst.
        if (CoreManager.Instance == null || !CoreManager.Instance.CanStartCoreBurst())
            return;

        isAttacking = true;
        attackTimer = attackCooldown;

        CancelInvoke(nameof(FinishCoreBurstCastFreeze));
        CancelInvoke(nameof(ReplayCoreBurstAnimationDuringCastFreeze));
        CancelInvoke(nameof(EndCoreBurstAirFreeze));

        characterAnimator?.TriggerCoreBurst();
        float castFreeze = Mathf.Max(0f, coreBurstCastFreezeDuration);
        _coreBurstCastFreezeActive = castFreeze > 0f;
        if (_coreBurstCastFreezeActive && rb != null)
            rb.linearVelocity = Vector2.zero;
        RefreshGravitySuppression();

        if (_coreBurstCastFreezeActive)
        {
            float replayInterval = Mathf.Max(0.01f, coreBurstCastReplayInterval);
            InvokeRepeating(nameof(ReplayCoreBurstAnimationDuringCastFreeze), replayInterval, replayInterval);
        }

        bool coreBurstStartedInAir = !isGrounded;
        if (coreBurstStartedInAir)
        {
            _coreBurstAirFreezeActive = true;
            if (rb != null)
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            RefreshGravitySuppression();
            float delay = castFreeze + Mathf.Max(0f, coreBurstAirFallDelayAfterAnimation);
            Invoke(nameof(EndCoreBurstAirFreeze), delay);
        }
        else
        {
            _coreBurstAirFreezeActive = false;
            RefreshGravitySuppression();
        }

        if (_coreBurstCastFreezeActive)
            Invoke(nameof(FinishCoreBurstCastFreeze), castFreeze);
        else
            FinishCoreBurstCastFreeze();
    }

    void EndCoreBurstAirFreeze()
    {
        _coreBurstAirFreezeActive = false;
        RefreshGravitySuppression();
    }

    void ReplayCoreBurstAnimationDuringCastFreeze()
    {
        if (!_coreBurstCastFreezeActive) return;
        characterAnimator?.TriggerCoreBurst();
    }

    void FinishCoreBurstCastFreeze()
    {
        CancelInvoke(nameof(ReplayCoreBurstAnimationDuringCastFreeze));
        _coreBurstCastFreezeActive = false;
        RefreshGravitySuppression();

        // Core Burst timer/effects start only after cast freeze completes.
        if (CoreManager.Instance != null)
            CoreManager.Instance.StartCoreBurst();

        EndAttack();
    }
    
    /// <summary>
    /// Called when any attack/ability animation finishes. Clears IsAttacking so the Animator can transition back to Idle.
    /// </summary>
    void EndAttack()
    {
        isAttacking = false;
        characterAnimator?.SetAttackActive(false);
    }

    // ============================================
    // COMBAT STYLE MENU (weapon wheel)
    // ============================================

    /// <summary>
    /// Toggles the combat style menu open/closed (weapon select wheel style).
    /// </summary>
    void ToggleCombatStyleMenu()
    {
        // Don't toggle if paused/game over
        if (Time.timeScale == 0f) return;

        if (CombatStyleMenu.Instance != null)
        {
            CombatStyleMenu.Instance.ToggleMenu();
        }
        else
        {
            Debug.LogWarning("CombatStyleMenu.Instance not found! Make sure a CombatStyleMenu object exists in the scene.");
        }
    }

    /// <summary>
    /// Cycles to the previous combat style.
    /// Works whether menu is open or closed.
    /// </summary>
    void CycleCombatStylePrevious()
    {
        // Don't cycle if paused/game over
        if (Time.timeScale == 0f) return;

        // Check if GameManager exists before using it
        if (GameManager.Instance == null)
        {
            Debug.LogWarning("GameManager.Instance is null. Cannot cycle combat style.");
            return;
        }

        GameManager.Instance.CycleToPreviousCombatStyle();
        
        // If menu is open, it should update to show the new selection
        // (You'll handle UI updates in the CombatStyleMenu script when you create the UI)
    }

    /// <summary>
    /// Cycles to the next combat style.
    /// Works whether menu is open or closed.
    /// </summary>
    void CycleCombatStyleNext()
    {
        // Don't cycle if paused/game over
        if (Time.timeScale == 0f) return;

        // Check if GameManager exists before using it
        if (GameManager.Instance == null)
        {
            Debug.LogWarning("GameManager.Instance is null. Cannot cycle combat style.");
            return;
        }

        GameManager.Instance.CycleToNextCombatStyle();
        
        // If menu is open, it should update to show the new selection
        // (You'll handle UI updates in the CombatStyleMenu script when you create the UI)
    }

    // ============================================
    // COLLISION DETECTION (Backup ground detection)
    // ============================================
    
    /// <summary>
    /// Backup ground detection using collision. Used if groundCheck isn't assigned.
    /// </summary>
    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryApplyChargedDashDamage(collision.collider);
        if (collision.gameObject.CompareTag("Ground"))
            isGrounded = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryApplyChargedDashDamage(other);
    }

    /// <summary>
    /// Backup ground detection - marks as not grounded when leaving ground collision.
    /// </summary>
    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
            isGrounded = false;
    }

    void TryApplyChargedDashDamage(Collider2D other)
    {
        if (!_isChargedDashActive) return;
        if (other == null) return;

        IPlayerDamageable damageable = other.GetComponentInParent<IPlayerDamageable>();
        if (damageable == null) return;

        Component targetComponent = damageable as Component;
        if (targetComponent == null) return;

        int id = targetComponent.GetInstanceID();
        if (_chargedDashHitTargetIds.Contains(id)) return;
        _chargedDashHitTargetIds.Add(id);

        PrepareChargedDashHit(other, targetComponent);
        if (ShouldChargedDashPhaseThroughEnemyLayers())
            IgnoreChargedDashCollisionWithTarget(other);

        ApplyChargedDashDamageAndPoints(damageable);
    }

    protected void ApplyChargedDashDamageAndPoints(IPlayerDamageable damageable)
    {
        int dmg = Mathf.Max(1, chargedDashDamage);
        damageable.TakeDamage(dmg, transform.position, chargedDashKnockbackForceOnEnemy);
        if (CoreManager.Instance != null)
        {
            CoreManager.Instance.AddCorePoint();
        }
        else if (!_warnedMissingCoreManagerForDashPoints)
        {
            _warnedMissingCoreManagerForDashPoints = true;
            Debug.LogWarning("[PlayerController] CoreManager.Instance is null, so charged dash hits cannot award core points in this scene.");
        }
    }

    void DetectChargedDashTargets()
    {
        if (!_isChargedDashActive) return;

        float radius = Mathf.Max(0.01f, chargedDashHitRadius);
        int hits = Physics2D.OverlapCircleNonAlloc(transform.position, radius, _chargedDashOverlapBuffer, chargedDashDamageLayers.value);
        for (int i = 0; i < hits; i++)
        {
            Collider2D col = _chargedDashOverlapBuffer[i];
            if (col == null) continue;
            TryApplyChargedDashDamage(col);
        }
    }

    void IgnoreChargedDashCollisionWithTarget(Collider2D contactCollider)
    {
        if (contactCollider == null) return;
        if (_playerColliders == null || _playerColliders.Length == 0)
            _playerColliders = GetComponentsInChildren<Collider2D>(true);

        Component rootComponent = contactCollider.GetComponentInParent<IPlayerDamageable>() as Component;
        if (rootComponent == null) return;

        Collider2D[] targetColliders = rootComponent.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < targetColliders.Length; i++)
        {
            Collider2D target = targetColliders[i];
            if (target == null) continue;

            for (int p = 0; p < _playerColliders.Length; p++)
            {
                Collider2D mine = _playerColliders[p];
                if (mine == null) continue;
                Physics2D.IgnoreCollision(mine, target, true);
            }

            _chargedDashIgnoredTargetColliders.Add(target);
        }
    }

    void RestoreChargedDashIgnoredCollisions()
    {
        if (_chargedDashIgnoredTargetColliders.Count == 0) return;
        if (_playerColliders == null || _playerColliders.Length == 0)
            _playerColliders = GetComponentsInChildren<Collider2D>(true);

        foreach (Collider2D target in _chargedDashIgnoredTargetColliders)
        {
            if (target == null) continue;
            for (int p = 0; p < _playerColliders.Length; p++)
            {
                Collider2D mine = _playerColliders[p];
                if (mine == null) continue;
                Physics2D.IgnoreCollision(mine, target, false);
            }
        }
        _chargedDashIgnoredTargetColliders.Clear();
    }
}

/* ============================================
 * VELOCITY EXPLANATION (rb.linearVelocity vs rb.velocity)
 * ============================================
 * 
 * WHAT'S THE DIFFERENCE?
 * - rb.velocity: Standard Unity 2D property (Vector2) - works in all Unity versions
 * - rb.linearVelocity: Newer property from Unity's updated physics system
 * 
 * WHY DOES THIS CODE USE linearVelocity?
 * - Your boss script also uses linearVelocity, so your Unity version supports it
 * - linearVelocity separates linear (straight) movement from angular (rotation) movement
 * - This is useful for 2D games where you typically only care about linear movement
 * 
 * SHOULD YOU CHANGE IT?
 * - If your game compiles and runs fine: NO, keep it as is
 * - If you get errors about "linearVelocity not found": Change all instances to "velocity"
 * - If you want maximum compatibility: Change to "velocity" (works everywhere)
 * 
 * TO CHANGE: Replace all instances of:
 *   rb.linearVelocity
 * with:
 *   rb.velocity
 * 
 * Both do the same thing for 2D movement - linearVelocity is just more explicit.
 */
