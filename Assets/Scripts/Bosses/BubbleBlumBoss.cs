using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bubble Blum Boss - AI controller for the Bubble Blum boss fight.
/// Updated to use the new CharacterAnimator system with Light/Heavy attacks.
/// </summary>
public partial class BubbleBlumBoss : BaseBossDamageable
{
    [Header("References")]
    public Transform groundCheck;               // small transform at boss feet
    public LayerMask groundLayer;
    public Transform spawnPoint; 
    public CharacterAnimator characterAnimator; // Handles all animation triggers

    [Header("Tuning")]
    public float moveSpeed = 7.5f;
    public float jumpForce = 14f;
    public float jumpHorizontalSpeed = 4f;      // when jumping toward a target
    public float attackCooldown = 1.2f;
    public int maxHealth = 800;
    public int damage = 10;

    // Distances (tweak these)
    [Header("Attack Distances")]
    public float groundLightAttackDistance = 1.5f;  // Light attack: very close
    public float groundHeavyAttackDistance = 3.0f;  // Heavy attack: bit farther (calf kick)
    public float airLightAttackDistance = 2.0f;     // Air light: close in air (forward punch)
    public float airHeavyAttackDistance = 4.0f;    // Air heavy: dive range (aims down)

    [Header("Projectile Attack")]
    public Projectile bossProjectilePrefab;         // projectile the boss fires
    public Transform projectileFirePoint;           // where the projectile comes from
    public float projectileFireInterval = 5f;       // time between automatic shots

    [Header("Retreat Settings")]
    public float retreatDistance = 2f;              // when this close, boss jumps away instead of closing in
    public float retreatJumpHorizontalSpeed = 4f;   // horizontal speed when jumping away
    public float retreatJumpVerticalForce = 12f;    // vertical force when jumping away
    
    [Header("No-damage Jump (reposition)")]
    [Tooltip("Time in seconds since last hit before boss does a big jump away.")]
    public float noDamageJumpDelay = 6f;
    [Tooltip("Horizontal speed when performing the no-damage jump away from the player.")]
    public float noDamageJumpHorizontalSpeed = 6f;
    [Tooltip("Vertical force when performing the no-damage jump.")]
    public float noDamageJumpVerticalForce = 12f;

    [Header("Follow-jump (far)")]
    public float followJumpDelay = 2f;          // wait time when far before jumping to last known pos

    [Header("Demo: Jump-chase & patterns")]
    [Tooltip("Distance (units) left or right of player to land after jump-chase.")]
    public float jumpChaseLandOffset = 6f;
    [Tooltip("Height above player (Y offset) for each slam in the heavy pattern.")]
    public float slamHeightAbovePlayer = 7f;
    [Tooltip("Seconds between each slam in the heavy pattern.")]
    public float slamInterval = 1f;
    [Tooltip("Seconds to pause at the peak of the slam jump before falling (visual hang time).")]
    public float slamPauseAtPeak = 0.25f;
    [Tooltip("Height (units) she jumps for the ActivateBubbleShield intro before the first slam.")]
    public float shieldActivateJumpHeight = 2f;
    [Header("Pattern Cooldowns")]
    [Tooltip("Cooldown (seconds) before the big-bubble light attack can be used again.")]
    public float bigBubbleCooldown = 5f;
    [Tooltip("Cooldown (seconds) before the BubbleShield slam sequence can be used again after it finishes (including pop).")]
    public float slamCooldown = 5f;

    [Header("Pattern Choice")]
    [Tooltip("When both Big Bubble and Slam are off cooldown, chance (0-1) to choose the Slam pattern instead of Big Bubble.")]
        [Range(0f, 1f)] public float slamChanceWhenBothReady = 0.12f;

    [Header("Big Bubble (light pattern)")]
    [Tooltip("Minimum number of BubbleShot attacks the boss can fire in one Big Bubble pattern.")]
    public int minBubbleShotsPerPattern = 1;
    [Tooltip("Maximum number of BubbleShot attacks the boss can fire in one Big Bubble pattern.")]
    public int maxBubbleShotsPerPattern = 3;
    [Tooltip("Telegraph delay (seconds) for each of the two \"blow\" telegraphs before big bubble. Set this to roughly match the BubbleShotCharge animation length.")]
    public float bigBubbleTelegraphDelay = 0.7f;
    [Tooltip("Radius of shockwave on slam impact and shield pop.")]
    public float shockwaveRadius = 2f;
    [Tooltip("Damage dealt by slam/shield pop shockwave.")]
    public int shockwaveDamage = 8;
    [Tooltip("Knockback force used specifically for the final BubbleShieldPop shockwave.")]
    public float popShockwaveKnockbackForce = 12f;
    [Tooltip("How long (seconds) the BubbleShieldPop effect lasts before applying its shockwave damage.")]
    public float bubbleShieldPopDuration = 0.7f;

    [Header("Ground Check")]
    public float groundCheckRadius = 0.12f;

    [Header("Falling")]
    [Tooltip("Extra gravity when falling (1 = normal gravity).")]
    public float fallMultiplier = 3.7f;

    [Header("Damage Response (hit feedback)")]
    [Tooltip("How long the hit flicker lasts.")]
    public float flickerDuration = 0.12f;
    [Tooltip("Color to tint the sprite when hit. Red is visible when default tint is white.")]
    public Color flickerColor = Color.red;
    [Tooltip("Knockback force when hit by projectiles. Adjustable for tuning/upgrades.")]
    public float knockbackForce = 8f;
    [Header("Body contact (no damage)")]
    [Tooltip("When player and boss touch from movement (not an attack), both are pushed apart by this force. No damage.")]
    public float bodyBumpForce = 6f;
    [Tooltip("Player knockback distance when running / regular-dashing into the boss (no damage).")]
    public float playerBodyBumpKnockbackDistance = 5f;
    [Tooltip("Player stun duration when body-bumping the boss (no damage).")]
    public float playerBodyBumpStunDuration = 0.3f;
    [Tooltip("Cooldown before another no-damage body bump can apply to the same player.")]
    public float playerBodyBumpCooldown = 0.35f;
    [Tooltip("Vertical hop force when bumping into the player to avoid getting stuck together.")]
    public float bodyBumpHopForce = 4f;
    [Tooltip("Knockback force when the boss collides with the player mid-slam (before hitting the ground). Tune so it feels like ~4 units of pushback.")]
    public float slamDirectHitKnockbackForce = 10f;

    [Header("Bounce")]
    [Tooltip("Multiplier for the speed of all bounce arcs (bounce off player from slam, bounce up before pop). 1 = normal, >1 = faster, <1 = slower.")]
    public float bounceSpeedMultiplier = 1f;
    [Tooltip("Horizontal distance (units) to bounce away from the player when a slam directly hits them.")]
    public float slamBounceAwayDistance = 4f;
    [Tooltip("Vertical height (units) of the bounce arc when a slam hits the player.")]
    public float slamBounceHeight = 2f;
    [Tooltip("Vertical height (units) of the final bounce after the last slam, before BubbleShieldPop.")]
    public float finalSlamBounceHeight = 3f;

    [Header("Bubble Shield Break")]
    [Tooltip("Number of player projectiles that must hit the bubble shield to break it early.")]
    public int bubbleShieldHitsToBreak = 6;

    [Header("Test Cycle: Playable-style attacks (temporary)")]
    [Tooltip("Enable temporary hammer / jaw / jelly-bean / Android Rush test cycle.")]
    public bool enablePlayableStyleTestCycle = true;
    [Tooltip("Invincibility duration after taking damage.")]
    public float hurtInvincibilityDuration = 0.8f;
    [Tooltip("Hits taken before forcing a hammer slam (resets on hammer).")]
    public int hammerAfterHitsTaken = 3;
    public string hammerSlamStateName = "Boss Bubble Blum candy hammer slam";
    public string gumDropSummonStateName = "Boss Bubble Blum summon gum drop bombs";
    public string jawBreakerSummonStateName = "Boss Bubble Blum Jaw breaker summon";
    public string androidRushCastStateName = "Boss Bubble Blum Android Rush";
    public float hammerSlamDuration = 0.9f;
    public int hammerSlamDamage = 20;
    public float hammerSlamKnockback = 8f;
    public Collider2D hammerSlamHitboxCollider;
    public Projectile gumDropSummonProjectilePrefab;
    public Projectile gumDropSummonProjectilePrefab2;
    public Projectile jawBreakerSummonProjectilePrefab;
    public Projectile jawBreakerSummonProjectilePrefab2;
    [Tooltip("Bubble Gum Barricade trap projectile (shield sprite).")]
    public Projectile bubbleGumBarricadePrefab;
    public string bubbleGumBarricadeAttackStateName = "Boss Bubble Blum FireingBubbleShot";
    public float bubbleGumBarricadeTelegraph = 0.35f;
    public Transform projectileFirePoint3;
    public Transform projectileFirePoint4;
    public Transform projectileFirePoint5;
    public Transform projectileFirePoint6;
    public float summonHoldDuration = 0.55f;
    [Tooltip("Android Rush only when HP is at or below this fraction of max.")]
    [Range(0.05f, 1f)] public float androidRushHealthFraction = 0.5f;
    public float androidRushCooldown = 8f;
    public float androidRushCastDuration = 0.45f;
    public float androidRushDashDuration = 0.55f;
    public float androidRushDashSpeed = 22f;
    public int androidRushContactDamage = 28;
    public float androidRushContactKnockback = 14f;
    public float androidRushInvincibilityDuration = 1.3f;
    public int androidRushBonusProjectileCount = 3;
    public float androidRushBonusProjectileDamageMultiplier = 1.5f;

    [Header("Defeat / End-of-demo")]
    [Tooltip("Name of the scene to load after this boss is defeated (e.g., Thank You For Playing screen). Leave empty to stay in the fight scene.")]
    public string thankYouSceneName = "Thank You Screen";
    [Tooltip("Delay in seconds after the boss dies before loading the thank-you scene.")]
    public float thankYouSceneDelay = 2f;

    // internal
    private Transform player;
    private Rigidbody2D rb;
    private Animator anim;
    private SpriteRenderer spriteRenderer;
    private Vector3 originalScale;
    private Color _originalColor;
    private Coroutine _flickerCoroutine;

    private float attackTimer = 0f;
    private float projectileFireTimer = 0f;
    private float timeSinceLastDamage = 0f;
    private int currentHealth;
    private Vector2 playerLastKnownPos;

    // states
    private bool isGrounded = true;
    private bool isRecovering = false;
    private bool isHurt = false;
    private bool isAttacking = false;
    private bool isJumping = false;
    // private Coroutine followJumpCoroutine = null; // for future advanced boss: follow-jump when far
    private bool isPerformingPattern = false;
    private float bigBubbleCooldownTimer = 0f;
    private float slamCooldownTimer = 0f;
    // Shield / pattern state (used so projectiles can bounce off during slam pattern, shield break, and Big Bubble cancel)
    [HideInInspector] public bool isBubbleShieldActive = false;
    private bool isChargingBigBubble = false;
    private bool cancelBigBubbleToSlam = false;
    private int bubbleShieldHitCount = 0;
    private bool isBreakingBubbleShield = false;
    private bool lastSlamShockwaveHitPlayer = false;

    // Temporary playable-style test cycle
    private int _testAttackCount;
    private int _hitsTakenSinceHammer;
    float _nextPlayerBodyBumpTime;
    private float _invincibleUntil;
    private float _androidRushCooldownTimer;
    private bool _hammerDamageActive;
    /// <summary>When &gt; 0, hammer hits force this knockback distance on the player (final arc slam).</summary>
    float _hammerKnockbackDistanceOverride;
    private readonly HashSet<int> _hammerHitPlayerIds = new HashSet<int>();
    private readonly Collider2D[] _hammerOverlapBuffer = new Collider2D[16];

    // Public read-only accessors for UI (boss health bar)
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;
    public bool IsInvincible => Time.time < _invincibleUntil;

    // player find retry
    private float findRetryInterval = 0.5f;
    private float findRetryTimer = 0f;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null) _originalColor = spriteRenderer.color;
        originalScale = transform.localScale;
        currentHealth = maxHealth;
        EnsurePlayableStyleCombatRefs();
        if (wallPlatformLayers.value == 0)
            wallPlatformLayers = groundLayer;
        if (anim != null)
            _cachedAnimatorSpeed = anim.speed > 0.01f ? anim.speed : 1f;
    }

    void Start()
    {
        TryFindPlayer();
    }

    void FixedUpdate()
    {
        // Hover lock must run even while isAttacking (Update early-outs during patterns).
        ApplyHoverLockIfNeeded();
        if (_hammerDamageActive)
            ApplyHammerSlamDamageToPlayer();
        ClampBossToPlayableWorld();
    }

    bool _skipPlayableFloorClamp;

    void ClampBossToPlayableWorld()
    {
        if (rb == null || CameraFollow.Instance == null)
            return;
        Collider2D body = GetComponent<Collider2D>();
        // During slam dives, skip min-Y clamp so Scene Edge floor padding cannot stop her above the Ground.
        CameraFollow.Instance.ClampRigidbodyToPlayableBounds(rb, body, 0f, !_skipPlayableFloorClamp);
    }

    void Update()
    {
        // re-acquire player if missing
        if (player == null)
        {
            findRetryTimer -= Time.deltaTime;
            if (findRetryTimer <= 0f)
            {
                findRetryTimer = findRetryInterval;
                TryFindPlayer();
            }
            return;
        }

        // update basic timers and states
        if (attackTimer > 0f) attackTimer -= Time.deltaTime;
        if (bigBubbleCooldownTimer > 0f) bigBubbleCooldownTimer -= Time.deltaTime;
        if (slamCooldownTimer > 0f) slamCooldownTimer -= Time.deltaTime;
        if (_androidRushCooldownTimer > 0f) _androidRushCooldownTimer -= Time.deltaTime;
        timeSinceLastDamage += Time.deltaTime;

        // automatic projectile fire on a timer (only when not in a pattern)
        if (bossProjectilePrefab != null && projectileFirePoint != null && !isPerformingPattern)
        {
            projectileFireTimer -= Time.deltaTime;
            if (projectileFireTimer <= 0f && !isRecovering && !isHurt && !isAttacking && !_androidRushActivationPlaying)
            {
                if (_androidRushActive)
                    StartCoroutine(FireAndroidRushBubbleBurst());
                else
                    FireProjectileAtPlayer();
                float interval = projectileFireInterval / Mathf.Max(1f, DecisionSpeedMul);
                if (_androidRushActive)
                    interval *= Mathf.Max(0.05f, androidRushBubbleFireIntervalMultiplier);
                projectileFireTimer = Mathf.Max(0.05f, interval);
            }
        }

        // update grounded state
        if (groundCheck != null)
        {
            isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        }
        else
        {
            isGrounded = false; //Default to false if groundCheck not assigned
            Debug.LogWarning("BubbleBlumBoss: groundCheck is not assigned!");
        }
        
        // Update CharacterAnimator with grounded state (needed for auto ground/air attack selection)
        characterAnimator?.SetGrounded(isGrounded);

        // Keep rush VFX / dash cooldown alive even during attacks/patterns.
        UpdateAndroidRushAfterimages();
        if (_dashCooldownTimer > 0f) _dashCooldownTimer -= Time.deltaTime;

        // apply extra gravity when falling so boss doesn't float (skip while hover-locked)
        float fallMul = EffectiveFallMultiplier;
        if (!_hoverLockActive && rb != null && rb.linearVelocity.y < 0f && fallMul > 1f)
        {
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (fallMul - 1f) * Time.deltaTime;
        }

        // do nothing if recovering/hurt/attacking
        if (isRecovering || isHurt || isAttacking) return;

        // Demo: do nothing while a pattern is running (jump-chase + attack)
        if (isPerformingPattern) return;

        // record player's last known position for jump-based attacks
        playerLastKnownPos = player.position;

        // Always face the player (no matter what state she's in)
        FacePlayer();

        // No-damage jump: commented out for demo so it doesn't block jump-chase. Re-enable for advanced boss.
        // if (isGrounded && !isJumping && timeSinceLastDamage >= noDamageJumpDelay)
        // {
        //     StartCoroutine(NoDamageJumpAway());
        //     timeSinceLastDamage = 0f;
        //     return;
        // }

        // Retreat jump is not in the demo flow (removed from Update); RetreatJumpAndShoot coroutine still exists for later.

        TryEnterAndroidRushPhase();

        // Run/dash chase (Gameoverse-style ground pressure) with optional jump-chase fallback.
        if (isGrounded && !isJumping)
        {
            if (enableRunDashChase)
                StartCoroutine(RunOrDashTowardPlayerThenAct());
            else
                StartCoroutine(JumpChaseThenAttack());
        }
    }

    /// <summary>Turn the boss to face the player (uses originalScale so flipping is consistent).</summary>
    void FacePlayer()
    {
        if (player == null) return;
        float dirXToPlayer = player.position.x - transform.position.x;
        if (Mathf.Abs(dirXToPlayer) > 0.01f)
        {
            float facingSign = Mathf.Sign(dirXToPlayer);
            transform.localScale = new Vector3(facingSign * Mathf.Abs(originalScale.x), originalScale.y, originalScale.z);
        }
    }

    // -----------------------------
    // FIND PLAYER
    // -----------------------------
    void TryFindPlayer()
    {
        GameObject p = GameObject.FindWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            Debug.Log("✅ BubbleBlumBoss: Player found.");
        }
    }

    // -----------------------------
    // CHASE (disabled for demo; movement is jump-chase only)
    // -----------------------------
    void Chase()
    {
        // Linear run chase disabled for demo.
        // if (player == null) return;
        // Vector2 direction = (player.position - transform.position).normalized;
        // characterAnimator?.SetMoving(true);
        // rb.linearVelocity = new Vector2(direction.x * moveSpeed, rb.linearVelocity.y);
        // if (Mathf.Abs(direction.x) > 0.01f) transform.localScale = new Vector3(Mathf.Sign(direction.x) * Mathf.Abs(originalScale.x), originalScale.y, originalScale.z);
    }

    // -----------------------------
    // Demo: Jump-chase then choose one attack
    // -----------------------------
    IEnumerator JumpChaseThenAttack()
    {
        if (player == null) yield break;

        isPerformingPattern = true;
        _softAbortMovement = false;

        try
        {
            // Jump toward a spot ~6 units left or right of player, land there
            yield return StartCoroutine(JumpChaseToPlayer());

            // Always face the player before choosing the next attack
            FacePlayer();
            // Stop movement flags so Any State -> BattleReadyIdle cannot steal the sprite mid-attack.
            characterAnimator?.SetMoving(false);
            characterAnimator?.SetBubbleJumping(false);

            if (enablePlayableStyleTestCycle)
                yield return StartCoroutine(ChooseTestCycleAttackOrFallback());
            else
                yield return StartCoroutine(ChooseLegacyPatternAttack());
        }
        finally
        {
            isPerformingPattern = false;
            isJumping = false;
            characterAnimator?.SetMoving(false);
            characterAnimator?.SetBubbleJumping(false);
            if (!isBubbleShieldActive)
                EndBossExclusiveAttackAnim();
            else
            {
                characterAnimator?.SetAttackActive(false);
                isAttacking = false;
            }
            RestoreBossAnimatorSpeed();
            _softAbortMovement = false;
            if (rb != null)
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
    }

    IEnumerator ChooseLegacyPatternAttack()
    {
        // After landing, choose pattern based on cooldowns:
        // - Big bubble (light) uses bigBubbleCooldownTimer
        // - Slam sequence uses slamCooldownTimer (and BubbleShieldPop)
        bool canBigBubble = bigBubbleCooldownTimer <= 0f;
        bool canSlam = slamCooldownTimer <= 0f;

        if (canBigBubble && !canSlam)
        {
            yield return StartCoroutine(BigBubbleAttack());
        }
        else if (!canBigBubble && canSlam)
        {
            yield return StartCoroutine(ShieldSlamPattern());
        }
        else if (canBigBubble && canSlam)
        {
            float roll = Random.value;
            float slamChance = enablePlayableStyleTestCycle ? shieldSlamChanceWhenReady : slamChanceWhenBothReady;
            bool chooseSlam = roll < slamChance;
            if (chooseSlam)
                yield return StartCoroutine(ShieldSlamPattern());
            else
                yield return StartCoroutine(BigBubbleAttack());
        }
        else
        {
            // Both on cooldown: take a short beat so chase→attack handoff can clear
            // isAttacking instead of freezing her in the last dash pose.
            yield return new WaitForSeconds(ScaledDecisionWait(0.25f));
        }
    }

    /// <summary>
    /// Temporary test cycle priority:
    /// 1) Hammer if hit 3 times
    /// 2) Jelly bean bombs every 4 attacks
    /// 3) Jaw breakers every 3 attacks
    /// 4) Hammer every 2 attacks
    /// 5) Android Rush at half HP (cooldown)
    /// 6) Existing Big Bubble / Shield Slam patterns
    /// </summary>
    IEnumerator ChooseTestCycleAttackOrFallback()
    {
        _testAttackCount++;
        RegisterAttackForAndroidRushRotation();
        int n = _testAttackCount;

        if (ShouldDoAndroidRushSpecialNow())
        {
            yield return StartCoroutine(BossAndroidRushSpecialPattern());
            yield break;
        }

        bool forceHammerFromHits = _hitsTakenSinceHammer >= Mathf.Max(1, hammerAfterHitsTaken);
        bool jellyBeanTurn = n % 4 == 0;
        bool jawBreakerTurn = n % 3 == 0;
        bool barricadeTurn = n % 5 == 0;
        bool hammerEveryTwo = n % 2 == 0;

        if (forceHammerFromHits || (!jellyBeanTurn && !jawBreakerTurn && !barricadeTurn && hammerEveryTwo))
        {
            yield return StartCoroutine(AerialHammerSlamPrefer());
            yield break;
        }
        if (barricadeTurn)
        {
            yield return StartCoroutine(BossBubbleGumBarricadeAttack());
            yield break;
        }
        if (jellyBeanTurn)
        {
            yield return StartCoroutine(JumpHoverThenSummon(BossGumDropSummonAttack, gumDropSummonStateName));
            yield break;
        }
        if (jawBreakerTurn)
        {
            yield return StartCoroutine(JumpHoverThenSummon(BossJawBreakerSummonAttack, jawBreakerSummonStateName));
            yield break;
        }
        if (!_androidRushActive
            && currentHealth <= Mathf.CeilToInt(maxHealth * androidRushHealthFraction)
            && _androidRushCooldownTimer <= 0f)
        {
            // One-shot rush opener still available before persistent phase sticks.
            yield return StartCoroutine(BossAndroidRushAttack());
            TryEnterAndroidRushPhase();
            yield break;
        }

        yield return StartCoroutine(ChooseLegacyPatternAttack());
    }

    IEnumerator JumpChaseToPlayer()
    {
        if (player == null || rb == null) yield break;

        isJumping = true;
        attackTimer = attackCooldown;
        characterAnimator?.SetMoving(true);
        characterAnimator?.SetBubbleJumping(true);

        float side = Mathf.Sign(player.position.x - transform.position.x);
        if (Mathf.Abs(player.position.x - transform.position.x) < 0.5f) side = Random.value > 0.5f ? 1f : -1f;
        float targetX = player.position.x + side * jumpChaseLandOffset;
        float dx = targetX - transform.position.x;
        float hDir = Mathf.Sign(dx);

        float jx = jumpHorizontalSpeed * (_androidRushActive ? androidRushSpeedMultiplier : 1f) + LateActionBonus * 0.15f;
        // Scale launch with snap gravity so chase jumps keep height but spend less time in air.
        float snap = Mathf.Sqrt(Mathf.Max(1f, nonSpecialJumpGravityMul));
        rb.linearVelocity = new Vector2(hDir * jx * Mathf.Lerp(1f, 1.15f, snap - 1f), EffectiveJumpForce * snap);
        if (Mathf.Abs(hDir) > 0.01f)
            transform.localScale = new Vector3(hDir * Mathf.Abs(originalScale.x), originalScale.y, originalScale.z);

        Debug.Log("[BubbleBlumBoss] JumpChase: triggering BubbleJump");
        characterAnimator?.TriggerByName("BubbleJump");
        yield return new WaitForSeconds(ScaledDecisionWait(0.08f));
        characterAnimator?.SetGrounded(false);

        // Wait until we're grounded again (with timeout); switch to fall pose after apex.
        float waitStart = Time.time;
        bool playingFall = false;
        float airTimeout = Mathf.Max(1.6f, 3f / Mathf.Max(1f, nonSpecialJumpGravityMul));
        while (!isGrounded && (Time.time - waitStart) < airTimeout && !_softAbortMovement)
        {
            ApplyNonSpecialJumpArcGravity();
            if (!playingFall && rb != null && rb.linearVelocity.y < -0.05f)
            {
                playingFall = true;
                characterAnimator?.SetMoving(false);
                characterAnimator?.SetBubbleJumping(false);
                characterAnimator?.TryPlayStateByNameIfExists(fallAnimatorStateName, 0f);
            }
            yield return null;
        }

        isJumping = false;
        characterAnimator?.SetBubbleJumping(false);
    }

    IEnumerator BigBubbleAttack()
    {
        if (player == null) yield break;

        isAttacking = true;
        attackTimer = attackCooldown;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        int shots = Mathf.Clamp(Random.Range(minBubbleShotsPerPattern, maxBubbleShotsPerPattern + 1), 1, Mathf.Max(1, maxBubbleShotsPerPattern));
        cancelBigBubbleToSlam = false;
        isChargingBigBubble = true;
        characterAnimator?.SetBubbleShotCharging(true);

        for (int i = 0; i < shots; i++)
        {
            if (cancelBigBubbleToSlam) break;

            // First blow telegraph
            characterAnimator?.TriggerByName("BubbleShotCharge");
            float t = 0f;
            while (t < bigBubbleTelegraphDelay)
            {
                if (cancelBigBubbleToSlam) break;
                t += Time.deltaTime;
                yield return null;
            }
            if (cancelBigBubbleToSlam) break;

            // Second blow telegraph
            characterAnimator?.TriggerByName("BubbleShotCharge");
            t = 0f;
            while (t < bigBubbleTelegraphDelay)
            {
                if (cancelBigBubbleToSlam) break;
                t += Time.deltaTime;
                yield return null;
            }
            if (cancelBigBubbleToSlam) break;

            // Fire the bubble shot
            characterAnimator?.TriggerByName("BubbleShot");
            FireProjectileAtPlayer();

            // Tiny gap between shots (optional) – can be adjusted by changing this value
            if (i < shots - 1)
            {
                float gap = 0.1f;
                t = 0f;
                while (t < gap)
                {
                    if (cancelBigBubbleToSlam) break;
                    t += Time.deltaTime;
                    yield return null;
                }
            }
        }

        bigBubbleCooldownTimer = bigBubbleCooldown;

        // Interrupted mid-charge: end Big Bubble only (do not force Shield Slam).
        if (cancelBigBubbleToSlam)
        {
            cancelBigBubbleToSlam = false;
            isChargingBigBubble = false;
            characterAnimator?.SetBubbleShotCharging(false);
            isAttacking = false;
            yield break;
        }

        // Normal end of Big Bubble pattern
        yield return new WaitForSeconds(0.5f);
        isChargingBigBubble = false;
        characterAnimator?.SetBubbleShotCharging(false);
        isAttacking = false;
    }

    IEnumerator ShieldSlamPattern()
    {
        if (player == null || rb == null) yield break;

        isAttacking = true;
        isJumping = true;
        isBubbleShieldActive = true;
        characterAnimator?.SetBubbleShieldActive(true);
        characterAnimator?.SetGrounded(false);
        bubbleShieldHitCount = 0;
        isBreakingBubbleShield = false;

        // Use Rigidbody gravity so height math matches what Physics2D actually integrates.
        float g = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.01f, rb.gravityScale);
        if (g < 0.1f) g = 20f;
        // speedMul may only speed horizontal travel + slam fall — never vertical launch height.
        float speedMul = Mathf.Max(1f, shieldSlamSpeedMultiplier) * (IsLatePhase ? 1.2f : 1f);
        int hops = Mathf.Max(1, shieldSlamHopCount);
        float maxHop = Mathf.Max(0.5f, shieldSlamMaxHopDistance);
        float heightCap = Mathf.Max(0.5f, shieldSlamMaxBounceHeight);
        float hopHeight = Mathf.Min(heightCap, Mathf.Max(0.5f, shieldSlamHopHeight));

        // Fast intro activate hop, then chained hops toward the player (max maxHop each).
        float activateHeight = Mathf.Min(heightCap, Mathf.Max(0.5f, shieldActivateJumpHeight));
        float activateVy = Mathf.Sqrt(2f * g * activateHeight);
        rb.linearVelocity = new Vector2(0f, activateVy);
        Debug.Log("[BubbleBlumBoss] ShieldSlam: ActivateBubbleShield (intro jump)");
        characterAnimator?.TriggerByName("ActivateBubbleShield");

        float tLand = Time.time;
        while (!isGrounded && (Time.time - tLand) < 3f)
        {
            // Soft ceiling: if anything else boosts Y velocity, kill excess before apex overshoots the cap.
            ClampShieldSlamAscentVelocity(g, activateHeight);
            if (rb.linearVelocity.y < 0f)
                rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (EffectiveFallMultiplier * speedMul - 1f) * Time.deltaTime;
            yield return null;
        }

        isJumping = false;
        characterAnimator?.SetGrounded(true);
        yield return new WaitForSeconds(ScaledDecisionWait(0.04f));

        isJumping = true;
        characterAnimator?.SetGrounded(false);
        characterAnimator?.SetBubbleJumping(true);
        characterAnimator?.TriggerByName("BubbleShieldJump");

        for (int i = 0; i < hops; i++)
        {
            FacePlayer();
            float desiredDx = player.position.x - transform.position.x;
            float hopDx = Mathf.Clamp(desiredDx, -maxHop, maxHop);
            float targetX = ClampDashTargetX(transform.position.x + hopDx, transform.position.x);

            // Exact apex height under current gravity (speedMul must NOT multiply vy).
            float vy = Mathf.Sqrt(2f * g * hopHeight);
            float tApex = vy / g;
            float dx = targetX - transform.position.x;
            // Snappy horizontal only: cover hop X faster without changing jump height.
            float vx = (tApex > 0.001f) ? (dx / tApex) * speedMul : 0f;

            rb.linearVelocity = new Vector2(vx, vy);

            float ascentStart = Time.time;
            while (rb.linearVelocity.y > 0.05f && (Time.time - ascentStart) < 1.6f)
            {
                ClampShieldSlamAscentVelocity(g, hopHeight);
                yield return null;
            }

            Debug.Log($"[BubbleBlumBoss] ShieldSlam: slam {i + 1}/{hops} BubbleShieldSlam (falling)");
            characterAnimator?.TriggerByName("BubbleShieldSlam");

            float pause = Mathf.Max(0f, shieldSlamPauseAtPeak);
            if (pause > 0f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.35f, 0f);
                float savedGravity = rb.gravityScale;
                rb.gravityScale = 0f;
                yield return new WaitForSeconds(ScaledDecisionWait(pause));
                rb.gravityScale = savedGravity;
            }

            // Controlled slam fall — dedicated slower speed (no longer tied to aerial hammer dive).
            float fallSpd = Mathf.Max(12f, Mathf.Abs(shieldSlamFallSpeed));
            float t0 = Time.time;
            while (!isGrounded && (Time.time - t0) < 2.5f)
            {
                // Ease into the slam speed instead of instantly slamming at dive velocity.
                float y = Mathf.MoveTowards(rb.linearVelocity.y, -fallSpd, fallSpd * 3.5f * Time.deltaTime);
                rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.9f, y);
                yield return null;
            }

            SnapBossToGroundSurface();
            isJumping = false;
            characterAnimator?.SetGrounded(true);
            DealSlamShockwaveDamage();

            if (isBreakingBubbleShield)
                yield break;

            // Tiny spring bounce between hops (skip long bounce-away arcs).
            if (lastSlamShockwaveHitPlayer)
            {
                lastSlamShockwaveHitPlayer = false;
                float reboundCap = Mathf.Sqrt(2f * g * heightCap);
                float reboundVy = Mathf.Min(Mathf.Max(bodyBumpHopForce, 6f), reboundCap);
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, reboundVy);
                yield return new WaitForSeconds(ScaledDecisionWait(0.05f));
            }

            if (i < hops - 1)
            {
                isJumping = true;
                characterAnimator?.SetGrounded(false);
                characterAnimator?.SetBubbleJumping(true);
                characterAnimator?.TriggerByName("BubbleShieldJump");
                float gap = slamInterval > 0f ? slamInterval : 0.02f;
                yield return new WaitForSeconds(ScaledDecisionWait(gap));
            }
        }

        yield return StartCoroutine(BounceUpBeforePop());

        if (!isBreakingBubbleShield)
        {
            Debug.Log("[BubbleBlumBoss] ShieldSlam: BubbleShieldPop (final shockwave)");
            characterAnimator?.TriggerByName("BubbleShieldPop");
            yield return new WaitForSeconds(ScaledDecisionWait(bubbleShieldPopDuration));
            DealPopShockwaveDamage();
            slamCooldownTimer = Mathf.Max(0.1f, slamCooldown / Mathf.Max(1f, DecisionSpeedMul));
            isBubbleShieldActive = false;
            characterAnimator?.SetBubbleShieldActive(false);
            characterAnimator?.SetBubbleJumping(false);
            isAttacking = false;
        }
    }

    void DealSlamShockwaveDamage()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, shockwaveRadius);
        bool hitPlayer = false;
        foreach (var c in hits)
        {
            var health = c.GetComponent<PlayerHealth>();
            if (health != null)
            {
                health.TakeDamage(shockwaveDamage, transform.position, knockbackForce);
                hitPlayer = true;
                break;
            }
        }
        lastSlamShockwaveHitPlayer = hitPlayer;
    }

    void DealPopShockwaveDamage()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, shockwaveRadius);
        foreach (var c in hits)
        {
            var health = c.GetComponent<PlayerHealth>();
            if (health != null)
            {
                health.TakeDamage(shockwaveDamage, transform.position, popShockwaveKnockbackForce);
                break;
            }
        }
    }

    public void OnShieldHitByProjectile()
    {
        if (!isBubbleShieldActive || bubbleShieldHitsToBreak <= 0) return;
        bubbleShieldHitCount++;
        if (bubbleShieldHitCount >= bubbleShieldHitsToBreak)
        {
            // Trigger forced shield break if not already breaking
            if (!isBreakingBubbleShield)
            {
                StartCoroutine(BreakBubbleShieldEarly());
            }
        }
    }

    IEnumerator BreakBubbleShieldEarly()
    {
        if (!isBubbleShieldActive || isBreakingBubbleShield) yield break;
        isBreakingBubbleShield = true;

        Debug.Log("[BubbleBlumBoss] Bubble shield broken early by player projectiles. Forcing BubbleShieldPop.");

        // Immediately play BubbleShieldPop from current position
        characterAnimator?.TriggerByName("BubbleShieldPop");

        yield return new WaitForSeconds(bubbleShieldPopDuration);
        DealPopShockwaveDamage();
        slamCooldownTimer = slamCooldown;
        isBubbleShieldActive = false;
        characterAnimator?.SetBubbleShieldActive(false);
        characterAnimator?.SetBubbleJumping(false);
        isAttacking = false;
        isBreakingBubbleShield = false;
    }

    IEnumerator BounceOffPlayerFromSlam()
    {
        if (player == null || rb == null) yield break;

        float g = Mathf.Abs(Physics2D.gravity.y);
        if (g < 0.1f) g = 20f;

        float awaySign = Mathf.Sign(transform.position.x - player.position.x);
        if (Mathf.Abs(awaySign) < 0.01f) awaySign = 1f;
        float targetX = player.position.x + awaySign * slamBounceAwayDistance;

        float heightGain = slamBounceHeight;
        if (heightGain < 0.5f) heightGain = 0.5f;

        float vy = Mathf.Sqrt(2f * g * heightGain);
        float tApex = vy / g;
        float dx = targetX - transform.position.x;
        float totalTime = 2f * tApex;
        float vx = (totalTime > 0.001f) ? (dx / totalTime) : 0f;

        isJumping = true;
        characterAnimator?.SetGrounded(false);
        // Use the same animation as the slam for the bounce-off arc
        characterAnimator?.TriggerByName("BubbleShieldSlam");

        rb.linearVelocity = new Vector2(vx, vy);

        float t0 = Time.time;
        while (!isGrounded && (Time.time - t0) < 4f)
            yield return null;

        isJumping = false;
        characterAnimator?.SetGrounded(true);
    }

    IEnumerator BounceUpBeforePop()
    {
        if (rb == null) yield break;

        float g = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.01f, rb.gravityScale);
        if (g < 0.1f) g = 20f;

        float heightCap = Mathf.Max(0.5f, shieldSlamMaxBounceHeight);
        float heightGain = Mathf.Min(heightCap, Mathf.Max(0.5f, finalSlamBounceHeight));
        // Never multiply launch vy by bounceSpeedMultiplier — that overshoots the height cap.
        float vy = Mathf.Sqrt(2f * g * heightGain);

        isJumping = true;
        characterAnimator?.SetGrounded(false);
        characterAnimator?.SetBubbleJumping(true);
        // Use the same animation as the slam for the bounce off the ground
        characterAnimator?.TriggerByName("BubbleShieldSlam");

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, vy);

        float t0 = Time.time;
        while (!isGrounded && (Time.time - t0) < 2.5f)
        {
            if (rb.linearVelocity.y > 0.05f)
                ClampShieldSlamAscentVelocity(g, heightGain);
            else if (rb.linearVelocity.y < 0f)
                rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (EffectiveFallMultiplier - 1f) * Time.deltaTime;
            yield return null;
        }

        SnapBossToGroundSurface();
        isJumping = false;
        characterAnimator?.SetGrounded(true);
        characterAnimator?.SetBubbleJumping(false);
    }

    /// <summary>
    /// Soft ceiling for shield-slam ascents: caps upward velocity to the remaining height budget.
    /// </summary>
    void ClampShieldSlamAscentVelocity(float gEff, float maxHeight)
    {
        if (rb == null || maxHeight <= 0f) return;
        if (rb.linearVelocity.y <= 0.05f) return;

        float maxVy = Mathf.Sqrt(2f * Mathf.Max(0.01f, gEff) * maxHeight);
        if (rb.linearVelocity.y > maxVy)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, maxVy);
    }

    // Body contact: when player and boss touch from movement (not from an attack), knockback both, no damage.
    void OnCollisionEnter2D(Collision2D collision)
    {
        var playerHealth = collision.gameObject.GetComponent<PlayerHealth>();
        if (playerHealth == null) return;

        Vector2 awayFromBoss = ((Vector2)collision.transform.position - (Vector2)transform.position).normalized;
        if (awayFromBoss.sqrMagnitude < 0.01f) awayFromBoss = Vector2.right;

        // If we're in the middle of a downward slam with the bubble shield active, this counts as a direct hit:
        // push the player back hard and deal damage.
        if (isBubbleShieldActive && isJumping && rb != null && rb.linearVelocity.y < 0f)
        {
            float hitKnock = slamDirectHitKnockbackForce > 0f ? slamDirectHitKnockbackForce : knockbackForce;
            playerHealth.TakeDamage(shockwaveDamage, transform.position, hitKnock);

            // Optional: tiny upward nudge so they don't stick to the player (still under bounce height cap).
            float gEff = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.01f, rb.gravityScale);
            float bumpCap = Mathf.Sqrt(2f * gEff * Mathf.Max(0.5f, shieldSlamMaxBounceHeight));
            float bumpVy = Mathf.Min(Mathf.Max(0f, bodyBumpHopForce), bumpCap);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Max(rb.linearVelocity.y, bumpVy));
            return;
        }

        // Run / regular-dash into boss: player only is knocked back (boss stays put). No damage.
        // Charged / powered dashes keep their own combat path and skip this bump.
        var playerController = collision.gameObject.GetComponent<PlayerController>()
            ?? collision.gameObject.GetComponentInParent<PlayerController>();
        if (playerController != null && playerController.IsChargedDashActive)
            return;

        if (playerController != null && Time.time >= _nextPlayerBodyBumpTime)
        {
            _nextPlayerBodyBumpTime = Time.time + Mathf.Max(0.05f, playerBodyBumpCooldown);
            playerController.ApplyBossBodyBump(
                transform.position,
                Mathf.Max(0.1f, playerBodyBumpKnockbackDistance),
                Mathf.Max(0f, playerBodyBumpStunDuration));
            return;
        }

        // Fallback if no PlayerController: light push on the player only.
        var playerRb = collision.rigidbody ?? collision.gameObject.GetComponent<Rigidbody2D>();
        if (playerRb != null)
            playerRb.linearVelocity += new Vector2(awayFromBoss.x * bodyBumpForce, bodyBumpHopForce * 0.5f);
    }

    // -----------------------------
    // GROUND ATTACKS (legacy; demo uses BigBubbleAttack / ShieldSlamPattern from jump-chase)
    // -----------------------------
    // -----------------------------
    void GroundLightAttack()
    {
        isAttacking = true;
        attackTimer = attackCooldown;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        
        // CharacterAnimator automatically chooses ground animation since isGrounded is true
        characterAnimator?.TriggerLightAttack();

        Debug.Log("Ground Light Attack (very close) triggered.");
        // Attack hitbox should be spawned by an AnimationEvent inside the clip
        StartCoroutine(EndAttackAfter(0.6f));
    }

    void GroundHeavyAttack()
    {
        isAttacking = true;
        attackTimer = attackCooldown;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        
        // CharacterAnimator automatically chooses ground animation since isGrounded is true
        characterAnimator?.TriggerHeavyAttack();

        Debug.Log("Ground Heavy Attack (calf kick) triggered.");
        StartCoroutine(EndAttackAfter(0.8f));
    }

    // -----------------------------
    // AIR ATTACKS helper coroutines
    // -----------------------------
    IEnumerator JumpThenPerformAirLight()
    {
        // Prepare to jump
        isJumping = true;
        isAttacking = true;
        attackTimer = attackCooldown;

        characterAnimator?.SetMoving(true); // transition to jump

        // compute horizontal direction toward player
        float dx = playerLastKnownPos.x - transform.position.x;
        float hdir = Mathf.Sign(dx);
        rb.linearVelocity = new Vector2(hdir * jumpHorizontalSpeed, jumpForce);

        // small delay to become airborne
        yield return new WaitForSeconds(0.12f);

        // Update grounded state (now in air)
        characterAnimator?.SetGrounded(false);
        
        // now perform Air Light - CharacterAnimator will auto-detect air since isGrounded is false
        characterAnimator?.TriggerLightAttack();
        Debug.Log("Air Light Attack triggered (forward air punch).");

        // let the animation/hitbox play out
        yield return new WaitForSeconds(0.6f);

        // recover on landing - let physics handle landing detection elsewhere
        isJumping = false;
        isAttacking = false;
    }

    IEnumerator RetreatJumpAndShoot()
    {
        if (player == null) yield break;

        // set state
        isJumping = true;
        isAttacking = true;
        attackTimer = attackCooldown;

        characterAnimator?.SetMoving(true);

        // figure out which way to jump (away from player)
        float dx = player.position.x - transform.position.x;
        float awayDir = -Mathf.Sign(dx == 0 ? 1f : dx);

        // apply jump velocity away from player
        rb.linearVelocity = new Vector2(awayDir * retreatJumpHorizontalSpeed, retreatJumpVerticalForce);
        Debug.Log($"[BubbleBlumBoss] RetreatJumpAndShoot started. awayDir={awayDir}, vel={rb.linearVelocity}");

        // short delay so we're clearly in the air before shooting
        yield return new WaitForSeconds(0.12f);

        characterAnimator?.SetGrounded(false);

        // fire a projectile while jumping away
        FireProjectileAtPlayer();

        // let the jump arc play out a bit
        yield return new WaitForSeconds(0.6f);

        isJumping = false;
        isAttacking = false;
        Debug.Log("[BubbleBlumBoss] RetreatJumpAndShoot finished.");
    }

    IEnumerator NoDamageJumpAway()
    {
        if (player == null) yield break;

        isJumping = true;
        isAttacking = true;
        attackTimer = attackCooldown;

        characterAnimator?.SetMoving(true);

        // jump away from player horizontally
        float dx = player.position.x - transform.position.x;
        float awayDir = -Mathf.Sign(dx == 0 ? 1f : dx);

        rb.linearVelocity = new Vector2(awayDir * noDamageJumpHorizontalSpeed, noDamageJumpVerticalForce);

        // small delay to let us get airborne
        yield return new WaitForSeconds(0.12f);

        characterAnimator?.SetGrounded(false);

        // let the jump arc play out a bit
        yield return new WaitForSeconds(0.6f);

        isJumping = false;
        isAttacking = false;
    }

    // delayed follow-jump (far) - record last known pos at delay start
    IEnumerator DelayedFollowJump(Vector2 startingPlayerPos, float delay)
    {
        // ensure only one follow-jump coroutine runs
        Vector2 targetPos = startingPlayerPos;
        float timer = 0f;
        while (timer < delay)
        {
            // keep updating targetPos to player's latest position while waiting
            if (player != null) targetPos = player.position;
            timer += Time.deltaTime;
            yield return null;
        }

        // followJumpCoroutine = null; // clear reference (when re-enabling followJumpCoroutine)
        // After delay, perform a jump toward targetPos
        StartCoroutine(JumpThenPerformAirLightOrHeavyDependingOnPosition(targetPos));
        yield break;
    }

    IEnumerator JumpThenPerformAirLightOrHeavyDependingOnPosition(Vector2 targetPos)
    {
        // similar logic as JumpThenPerformAirLight: choose Light based on airborne/grounded position
        isJumping = true;
        isAttacking = true;
        attackTimer = attackCooldown;

        characterAnimator?.SetMoving(true);

        float dx = targetPos.x - transform.position.x;
        float hSign = Mathf.Sign(dx);
        rb.linearVelocity = new Vector2(hSign * jumpHorizontalSpeed, jumpForce);

        yield return new WaitForSeconds(0.12f);

        // Update grounded state (now in air)
        characterAnimator?.SetGrounded(false);

        // choose based on whether target is airborne near us or on ground near us
        float horDist = Mathf.Abs(targetPos.x - transform.position.x);
        float vertDiff = targetPos.y - transform.position.y;

        if (vertDiff > 0.5f && horDist <= airLightAttackDistance)
        {
            // CharacterAnimator will auto-detect air since isGrounded is false
            characterAnimator?.TriggerLightAttack();
            Debug.Log("Follow-jump: performed Air Light on target.");
        }
        // otherwise default to Air Light
        else
        {
            characterAnimator?.TriggerLightAttack();
            Debug.Log("Follow-jump defaulted to Air Light.");
        }

        yield return new WaitForSeconds(0.6f);

        isJumping = false;
        isAttacking = false;
        yield break;
    }

    // -----------------------------
    // RECOVER
    // -----------------------------
    public void Recover()
    {
        if (isRecovering) return;
        isRecovering = true;
        rb.linearVelocity = Vector2.zero;
        
        // Recover trigger is commented out in CharacterAnimator for snappy feel
        // Uncomment if you want to add recovery animations later
        // characterAnimator?.TriggerRecover();
        
        Debug.Log("Recover triggered.");
        Invoke(nameof(EndRecover), 0.5f);
    }

    void EndRecover()
    {
        isRecovering = false;
    }

    // -----------------------------
    // HURT & DIE (sprite flicker + adjustable knockback)
    // -----------------------------
    public void TakeDamage(int amount)
    {
        TakeDamage(amount, default, 0f);
    }

    public override void TakeDamage(int amount, Vector2 hitFromPosition, float knockbackForceOverride)
    {
        Debug.Log($"[BubbleBlumBoss] TakeDamage called. amount={amount}, hitFrom={hitFromPosition}, knockbackOverride={knockbackForceOverride}");
        if (currentHealth <= 0) return;
        if (IsInvincible)
        {
            Debug.Log("[BubbleBlumBoss] Damage ignored (invincible).");
            return;
        }

        // No longer force-start shield slam from bubble-shot cancels; slam is just another rare pattern.
        currentHealth -= amount;
        _hitsTakenSinceHammer++;
        _totalHitsTaken++;
        _hitsSincePlayableShield++;
        Debug.Log("Boss takes " + amount + " damage. HP left: " + currentHealth);

        timeSinceLastDamage = 0f;
        float iFrame = hurtInvincibilityDuration + (_androidRushActive ? androidRushExtraInvincibility : 0f);
        GrantInvincibility(iFrame);
        TryEnterAndroidRushPhase();
        TryActivatePlayableStyleBubbleShieldFromHits();

        if (spriteRenderer != null)
        {
            if (_flickerCoroutine != null) StopCoroutine(_flickerCoroutine);
            _flickerCoroutine = StartCoroutine(FlickerTint());
        }

        // Soft-break stuck dash/run loops without StopAllCoroutines (preserves slam/summon/special).
        SoftAbortMovementLocksFromHit();

        // Android Rush: short stagger only (tougher pressure). Otherwise normal hurt reaction.
        float stagger = _androidRushActive ? Mathf.Max(0.05f, androidRushShortStagger) : 0.25f;
        isHurt = true;
        float force = knockbackForceOverride > 0f ? knockbackForceOverride : knockbackForce;
        if (_androidRushActive)
            force *= 0.35f;
        if (force > 0f && rb != null && hitFromPosition != default)
        {
            Vector2 dir = ((Vector2)transform.position - hitFromPosition).normalized;
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.left;
            rb.linearVelocity = dir * force;
        }
        else if (rb != null)
            rb.linearVelocity = Vector2.zero;
        CancelInvoke(nameof(EndHurt));
        Invoke(nameof(EndHurt), stagger);

        if (currentHealth <= 0)
            Die();
    }

    IEnumerator FlickerTint()
    {
        if (spriteRenderer == null) yield break;
        spriteRenderer.color = flickerColor;
        yield return new WaitForSeconds(flickerDuration);
        spriteRenderer.color = _originalColor;
        _flickerCoroutine = null;
    }

    void EndHurt() { isHurt = false; }

    void Die()
    {
        // Record that this boss was beaten so the save slot can show their profile as beaten (darker)
        if (GameManager.Instance != null)
        {
            string bossName = !string.IsNullOrEmpty(GameManager.Instance.selectedBoss)
                ? GameManager.Instance.selectedBoss
                : "BubbleBlum";
            GameManager.Instance.RecordBossDefeated(bossName);
        }
        rb.linearVelocity = Vector2.zero;
        Debug.Log("Boss died!");
        StartCoroutine(HandleBossDefeatSequence());
        Destroy(gameObject, 1f);
    }

    IEnumerator HandleBossDefeatSequence()
    {
        if (thankYouSceneDelay > 0f)
            yield return new WaitForSeconds(thankYouSceneDelay);

        if (!string.IsNullOrEmpty(thankYouSceneName))
        {
            ScreenFader.LoadScene(thankYouSceneName);
        }
    }

    // -----------------------------
    // Small helpers
    // -----------------------------
    void GrantInvincibility(float duration)
    {
        float until = Time.time + Mathf.Max(0f, duration);
        if (until > _invincibleUntil)
            _invincibleUntil = until;
    }

    void EnsurePlayableStyleCombatRefs()
    {
        if (projectileFirePoint == null)
        {
            Transform existing = transform.Find("FirePoint");
            if (existing != null) projectileFirePoint = existing;
        }

        projectileFirePoint3 = EnsureChildPoint(projectileFirePoint3, "FirePoint 3", new Vector3(2.2f, 0.05f, 0f));
        projectileFirePoint4 = EnsureChildPoint(projectileFirePoint4, "FirePoint 4", new Vector3(-2.2f, 0.25f, 0f));
        projectileFirePoint5 = EnsureChildPoint(projectileFirePoint5, "FirePoint 5", new Vector3(1.8f, 1.2f, 0f));
        projectileFirePoint6 = EnsureChildPoint(projectileFirePoint6, "FirePoint 6", new Vector3(-1.8f, 1.2f, 0f));

        if (hammerSlamHitboxCollider == null)
        {
            Transform hit = transform.Find("HitBox");
            if (hit == null) hit = transform.Find("HammerSlamHitbox");
            if (hit != null)
                hammerSlamHitboxCollider = hit.GetComponent<Collider2D>();
        }
        if (hammerSlamHitboxCollider == null)
        {
            GameObject hitGo = new GameObject("HitBox");
            hitGo.transform.SetParent(transform, false);
            hitGo.transform.localPosition = new Vector3(0.8f, 0.6f, 0f);
            BoxCollider2D box = hitGo.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(1.6f, 1.4f);
            hammerSlamHitboxCollider = box;
        }
        hammerSlamHitboxCollider.enabled = false;
    }

    Transform EnsureChildPoint(Transform current, string childName, Vector3 localPos)
    {
        if (current != null) return current;
        Transform existing = transform.Find(childName);
        if (existing != null) return existing;
        GameObject go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    void BeginBossExclusiveAttackAnim(string stateName)
    {
        isAttacking = true;
        characterAnimator?.SetMoving(false);
        characterAnimator?.SetBubbleJumping(false);
        characterAnimator?.SetAttackActive(true);
        bool played = characterAnimator != null
            && characterAnimator.TryPlayStateByNameIfExists(stateName, 0f);
        if (!played)
            Debug.LogWarning($"[BubbleBlumBoss] Attack state missing on boss animator: '{stateName}'");
    }

    void EndBossExclusiveAttackAnim()
    {
        characterAnimator?.SetHammerSlamActive(false);
        characterAnimator?.SetAttackActive(false);
        isAttacking = false;
    }

    IEnumerator BossHammerSlamAttack()
    {
        _hitsTakenSinceHammer = 0;
        BeginBossExclusiveAttackAnim(hammerSlamStateName);
        characterAnimator?.SetHammerSlamActive(true);

        _hammerHitPlayerIds.Clear();
        _hammerDamageActive = true;
        if (hammerSlamHitboxCollider != null)
            hammerSlamHitboxCollider.enabled = true;

        float duration = Mathf.Max(0.05f, hammerSlamDuration);
        yield return new WaitForSeconds(duration);

        _hammerDamageActive = false;
        if (hammerSlamHitboxCollider != null)
            hammerSlamHitboxCollider.enabled = false;
        EndBossExclusiveAttackAnim();
    }

    IEnumerator BossGumDropSummonAttack()
    {
        BeginBossExclusiveAttackAnim(gumDropSummonStateName);
        yield return new WaitForSeconds(0.05f);
        SpawnRegularBombLineAbovePlayer();
        // Hold/end owned by JumpHoverThenSummon so the summon sprite stays correct.
        yield break;
    }

    IEnumerator BossJawBreakerSummonAttack()
    {
        BeginBossExclusiveAttackAnim(jawBreakerSummonStateName);
        yield return new WaitForSeconds(0.05f);
        SpawnRegularJawLineAbovePlayer();
        // Hold/end owned by JumpHoverThenSummon so the summon sprite stays correct.
        yield break;
    }

    Transform projectileFirePoint2OrFallback()
    {
        Transform fp2 = transform.Find("FirePoint 2");
        return fp2 != null ? fp2 : projectileFirePoint;
    }

    Vector3 GetSummonAnchorAbovePlayer(float heightAbovePlayer)
    {
        float h = Mathf.Max(0.5f, heightAbovePlayer);
        Vector3 anchor = transform.position + Vector3.up * h;
        if (player != null)
            anchor = new Vector3(player.position.x, player.position.y + h, 0f);
        return anchor;
    }

    /// <summary>
    /// Regular jaw summon: odd count centered on the player, spaced evenly, held then dropped by JumpHoverThenSummon.
    /// </summary>
    void SpawnRegularJawLineAbovePlayer()
    {
        Projectile prefab = bossJawbreakerHoldPrefab != null
            ? bossJawbreakerHoldPrefab
            : (jawBreakerSummonProjectilePrefab != null
                ? jawBreakerSummonProjectilePrefab
                : jawBreakerSummonProjectilePrefab2);
        if (prefab == null)
        {
            Debug.LogWarning("[BubbleBlumBoss] Regular jaw summon skipped: prefab not assigned.");
            return;
        }

        int count = Mathf.Max(1, regularJawSummonCount);
        if ((count % 2) == 0) count++; // keep a true middle over the player
        float spacing = Mathf.Max(0.1f, summonJawSpacing);
        Vector3 mid = GetSummonAnchorAbovePlayer(summonJawAbovePlayerHeight);
        int half = count / 2;
        for (int i = 0; i < count; i++)
        {
            float xOff = (i - half) * spacing;
            SpawnHeldJaw(prefab, mid + Vector3.right * xOff);
        }
    }

    /// <summary>
    /// Regular bomb summon: odd count centered on the player, spaced evenly above the player.
    /// </summary>
    void SpawnRegularBombLineAbovePlayer()
    {
        Projectile prefabA = gumDropSummonProjectilePrefab;
        Projectile prefabB = gumDropSummonProjectilePrefab2 != null ? gumDropSummonProjectilePrefab2 : gumDropSummonProjectilePrefab;
        if (prefabA == null && prefabB == null)
        {
            Debug.LogWarning("[BubbleBlumBoss] Regular bomb summon skipped: prefabs not assigned.");
            return;
        }

        int count = Mathf.Max(1, regularBombSummonCount);
        if ((count % 2) == 0) count++; // keep a true middle over the player
        float spacing = Mathf.Max(0.1f, summonBombSpacing);
        Vector3 mid = GetSummonAnchorAbovePlayer(summonBombAbovePlayerHeight);
        int half = count / 2;
        for (int i = 0; i < count; i++)
        {
            Projectile prefab = ((i & 1) == 0 ? prefabA : prefabB) ?? prefabA ?? prefabB;
            float xOff = (i - half) * spacing;
            SpawnBossProjectile(prefab, mid + Vector3.right * xOff, Vector2.down);
        }
    }

    void SpawnBossSummonPair(Projectile prefabA, Projectile prefabB, Transform pointA, Transform pointB)
    {
        if (prefabA == null && prefabB == null)
        {
            Debug.LogWarning("[BubbleBlumBoss] Summon skipped: projectile prefabs not assigned on boss.");
            return;
        }

        float face = Mathf.Sign(transform.localScale.x);
        if (Mathf.Abs(face) < 0.01f) face = 1f;

        if (prefabA != null && pointA != null)
            SpawnBossProjectile(prefabA, pointA.position, new Vector2(face, 0f));
        if (prefabB != null && pointB != null)
            SpawnBossProjectile(prefabB, pointB.position, new Vector2(-face, 0f));
    }

    void SpawnBossProjectile(Projectile prefab, Vector3 position, Vector2 direction, float damageMultiplier = 1f)
    {
        if (prefab == null) return;
        Projectile proj = Instantiate(prefab, position, Quaternion.identity);
        proj.isPlayerProjectile = false;
        proj.owner = transform;
        proj.IgnoreCollisionsWithOwner();
        if (damageMultiplier > 0f && !Mathf.Approximately(damageMultiplier, 1f))
            proj.damage = Mathf.Max(1, Mathf.RoundToInt(proj.damage * damageMultiplier));
        proj.SetDirection(direction.sqrMagnitude > 0.01f ? direction.normalized : Vector2.right);
    }

    IEnumerator BossAndroidRushAttack()
    {
        _androidRushCooldownTimer = Mathf.Max(0.1f, androidRushCooldown);
        GrantInvincibility(androidRushInvincibilityDuration);
        BeginBossExclusiveAttackAnim(androidRushCastStateName);
        yield return new WaitForSeconds(Mathf.Max(0.05f, androidRushCastDuration));

        FacePlayer();
        float face = player != null ? Mathf.Sign(player.position.x - transform.position.x) : Mathf.Sign(transform.localScale.x);
        if (Mathf.Abs(face) < 0.01f) face = 1f;
        transform.localScale = new Vector3(face * Mathf.Abs(originalScale.x), originalScale.y, originalScale.z);

        // Stronger-than-playable rush: dash through the player with contact damage + bonus shots.
        _hammerHitPlayerIds.Clear();
        float elapsed = 0f;
        float dashTime = Mathf.Max(0.05f, androidRushDashDuration);
        while (elapsed < dashTime)
        {
            if (rb != null)
                rb.linearVelocity = new Vector2(face * androidRushDashSpeed, 0f);
            TryAndroidRushContactHit();
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        int bonus = Mathf.Max(0, androidRushBonusProjectileCount);
        for (int i = 0; i < bonus; i++)
        {
            Transform fp = projectileFirePoint != null ? projectileFirePoint : transform;
            Vector2 dir = player != null
                ? ((Vector2)player.position - (Vector2)fp.position).normalized
                : new Vector2(face, 0f);
            Projectile prefab = bossProjectilePrefab;
            if (prefab != null)
                SpawnBossProjectile(prefab, fp.position, dir, androidRushBonusProjectileDamageMultiplier);
            yield return new WaitForSeconds(0.08f);
        }

        EndBossExclusiveAttackAnim();
    }

    void TryAndroidRushContactHit()
    {
        if (player == null) return;
        PlayerHealth health = player.GetComponent<PlayerHealth>();
        if (health == null) health = player.GetComponentInParent<PlayerHealth>();
        if (health == null) return;

        int id = health.GetInstanceID();
        if (_hammerHitPlayerIds.Contains(id)) return;

        float reach = 1.35f;
        if (Vector2.Distance(transform.position, player.position) > reach) return;

        _hammerHitPlayerIds.Add(id);
        health.TakeDamage(Mathf.Max(1, androidRushContactDamage), transform.position, androidRushContactKnockback);
    }

    void ApplyHammerSlamDamageToPlayer()
    {
        if (player == null) return;
        Collider2D source = hammerSlamHitboxCollider;
        if (source == null || !source.enabled) return;

        ContactFilter2D filter = new ContactFilter2D();
        filter.NoFilter();
        filter.useTriggers = true;
        int count = source.Overlap(filter, _hammerOverlapBuffer);
        for (int i = 0; i < count; i++)
        {
            Collider2D col = _hammerOverlapBuffer[i];
            if (col == null) continue;
            PlayerHealth health = col.GetComponentInParent<PlayerHealth>();
            if (health == null) continue;
            int id = health.GetInstanceID();
            if (_hammerHitPlayerIds.Contains(id)) continue;
            _hammerHitPlayerIds.Add(id);
            health.TakeDamage(Mathf.Max(1, hammerSlamDamage), transform.position, hammerSlamKnockback);
            if (_hammerKnockbackDistanceOverride > 0.01f)
            {
                var pc = health.GetComponent<PlayerController>();
                if (pc == null)
                    pc = health.GetComponentInParent<PlayerController>();
                pc?.ApplyHurtKnockbackDistance(transform.position, _hammerKnockbackDistanceOverride);
            }
        }
    }

    void FireProjectileAtPlayer(float speedMultiplier = 1f)
    {
        if (bossProjectilePrefab == null || projectileFirePoint == null || player == null) return;

        Projectile proj = Instantiate(bossProjectilePrefab, projectileFirePoint.position, Quaternion.identity);

        Vector2 dir = (player.position - projectileFirePoint.position).normalized;
        proj.isPlayerProjectile = false;
        proj.owner = transform; // so the projectile does not hit the boss when it spawns inside their collider
        float spd = proj.speed * Mathf.Max(0.1f, speedMultiplier);
        proj.Initialize(dir, null, spd);
        Debug.Log($"[BubbleBlumBoss] Fired projectile toward player. dir={dir}, prefab={bossProjectilePrefab.name}, speed={spd}");
    }

    IEnumerator BossBubbleGumBarricadeAttack()
    {
        if (bubbleGumBarricadePrefab == null || projectileFirePoint == null || player == null)
        {
            Debug.LogWarning("[BubbleBlumBoss] Bubble Gum Barricade skipped: prefab/firePoint/player missing.");
            yield break;
        }

        FacePlayer();
        string pose = !string.IsNullOrEmpty(bubbleGumBarricadeAttackStateName)
            ? bubbleGumBarricadeAttackStateName
            : "Boss Bubble Blum FireingBubbleShot";
        BeginBossExclusiveAttackAnim(pose);
        characterAnimator?.TriggerByName("BubbleShot");
        yield return new WaitForSeconds(ScaledDecisionWait(Mathf.Max(0.05f, bubbleGumBarricadeTelegraph)));

        FacePlayer();
        Vector2 dir = (player.position - projectileFirePoint.position).normalized;
        if (dir.sqrMagnitude < 0.01f)
            dir = new Vector2(Mathf.Sign(transform.localScale.x), 0f);
        // Prefer mostly-horizontal travel so the up/down hover reads clearly.
        dir = new Vector2(Mathf.Sign(dir.x == 0f ? transform.localScale.x : dir.x), 0f);

        Projectile proj = Instantiate(bubbleGumBarricadePrefab, projectileFirePoint.position, Quaternion.identity);
        proj.isPlayerProjectile = false;
        proj.owner = transform;
        proj.IgnoreCollisionsWithOwner();
        proj.travelType = Projectile.ProjectileTravelType.BubbleGumBarricade;
        proj.Initialize(dir, 0, proj.speed);
        Debug.Log("[BubbleBlumBoss] Fired Bubble Gum Barricade.");

        yield return new WaitForSeconds(ScaledDecisionWait(0.15f));
        EndBossExclusiveAttackAnim();
    }

    IEnumerator FireAndroidRushBubbleBurst()
    {
        int count = Mathf.Max(1, androidRushBubbleBurstCount);
        for (int i = 0; i < count; i++)
        {
            FireProjectileAtPlayer(androidRushBubbleSpeedMultiplier);
            if (i < count - 1)
                yield return new WaitForSeconds(Mathf.Max(0.01f, androidRushBubbleBurstGap));
        }
    }

    IEnumerator EndAttackAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        isAttacking = false;
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }

       // Optional: show attack ranges as debug spheres
       Gizmos.color = Color.red;
       Gizmos.DrawWireSphere(transform.position, groundLightAttackDistance);
       Gizmos.color = Color.magenta;
       Gizmos.DrawWireSphere(transform.position, groundHeavyAttackDistance);
       Gizmos.color = Color.cyan;
       Gizmos.DrawWireSphere(transform.position, airHeavyAttackDistance);
       Gizmos.color = Color.green;
       Gizmos.DrawWireSphere(transform.position, airLightAttackDistance);
    }
}
