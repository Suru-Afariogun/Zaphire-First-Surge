using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bubble Blum-specific combat behavior:
/// - 3 heavy variants (hammer slam, gum drop summon, jaw breaker summon)
/// - Bubble shield combo (PowerCore + HeavyAttack)
/// - Bubbled dash state (replaces charged dash semantics for this character)
/// </summary>
public class BubbleBlumPlayerController : PlayerController
{
    enum HeavyVariant
    {
        HammerSlam = 0,
        GumDropSummon = 1,
        JawBreakerSummon = 2,
    }

    [Header("Bubble Blum heavy rotation")]
    [Tooltip("Ground heavy order: Hammer Slam -> Gum Drop Summon -> Jaw Breaker Summon (repeats).")]
    public bool cycleGroundHeavyVariants = true;
    [Tooltip("When enabled, logs the selected heavy variant each time HeavyAttack is pressed.")]
    public bool debugLogHeavyVariantSelection = false;

    [Tooltip("State name used by hammer slam heavy.")]
    public string hammerSlamStateName = "Bubble Blum playable candy hammer slam";

    [Tooltip("State name used by gum drop summon heavy.")]
    public string gumDropSummonStateName = "Bubble Blum playable summon gum drop bombs";

    [Tooltip("State name used by jaw breaker summon heavy.")]
    public string jawBreakerSummonStateName = "Bubble Blum playable Jaw breaker summon";

    [Header("Hammer Slam Tuning")]
    [Tooltip("How long Hammer Slam stays active (also drives IsHammerSlam bool duration).")]
    public float hammerSlamDuration = 0.9f;

    [Tooltip("Damage dealt by Hammer Slam body-hit detection (ground + air).")]
    public int hammerSlamDamage = 20;

    [Tooltip("Downward speed used during air hammer dive (units/sec, applied in FixedUpdate while dive is active).")]
    public float airHammerDiveSpeed = 40f;

    [Tooltip("Knockback force applied by hammer slam body hits.")]
    public float airHammerSlamBodyKnockback = 7f;

    [Tooltip("Layers considered valid for hammer slam body-hit checks.")]
    public LayerMask airHammerDamageLayers = ~0;
    [Tooltip("Same hierarchy as FirePoint 1 / FirePoint 2: a direct child under this character root (no extra container). Trigger Collider2D recommended. If empty, Awake picks a direct child named HammerSlamHitbox or HitBox.")]
    public Collider2D hammerSlamHitboxCollider;
    [Tooltip("Fallback to old behavior (all child colliders) when no dedicated hitbox is assigned.")]
    public bool allowLegacyBodyColliderFallback = true;

    [Tooltip("Tiny end-stop freeze after Hammer Slam ends.")]
    public float hammerSlamEndFreezeDuration = 0.1f;

    [Header("Summon requirements and projectiles")]
    [Tooltip("Power bars required to cast gum drop summon heavy (two colored gum drops use one extra bar vs a single prefab).")]
    [Range(0, 5)] public int gumDropPowerBarsRequired = 3;

    [Tooltip("Power bars required to cast jaw breaker summon heavy.")]
    [Range(0, 5)] public int jawBreakerPowerBarsRequired = 4;

    [Tooltip("Gum drop summon: projectile from Fire Point 5 (forward) when that transform is set; else Fire Point 1. Same gameplay as second prefab slot; use two prefabs only for different visuals.")]
    public Projectile gumDropSummonProjectilePrefab;

    [Tooltip("Gum drop summon: optional second projectile from Fire Point 6 (backward) when set; else Fire Point 2 / first prefab.")]
    public Projectile gumDropSummonProjectilePrefab2;

    [Tooltip("Jaw breaker summon: projectile from Fire Point 3 (forward).")]
    public Projectile jawBreakerSummonProjectilePrefab;
    [Tooltip("Jaw breaker summon: optional second projectile from Fire Point 4 (backward). If empty, Fire Point 4 uses the first jaw breaker prefab.")]
    public Projectile jawBreakerSummonProjectilePrefab2;

    [Tooltip("How many gum drops spawn when delayed heavy spawning runs. If Gum Drop Prefab 2 is assigned, spawn count is at least 2 automatically.")]
    [Range(1, 8)] public int gumDropProjectileCount = 1;

    [Tooltip("How many projectiles to spawn for jaw breaker summon when delayed heavy spawning is enabled. Jaw breaker summon enforces at least 2 so both Fire Point 3 and 4 are used.")]
    [Range(1, 8)] public int jawBreakerProjectileCount = 2;

    [Header("Summon heavy fire points")]
    [Tooltip("Jaw breaker summon: forward / first alternating spawn (pairs with Fire Point 4 for opposite). Falls back to Fire Point 1 / 2 if unset.")]
    public Transform projectileFirePoint3;
    [Tooltip("Jaw breaker summon: opposite-direction spawn. Falls back to Fire Point 2 if unset.")]
    public Transform projectileFirePoint4;
    [Tooltip("Gum drop summon: forward / first alternating spawn (pairs with Fire Point 6 for opposite). Falls back to Fire Point 1 / 2 if unset.")]
    public Transform projectileFirePoint5;
    [Tooltip("Gum drop summon: opposite-direction spawn. Falls back to Fire Point 2 if unset.")]
    public Transform projectileFirePoint6;

    [Header("Movement")]
    [Tooltip("If true, Bubble Blum can jump again once while airborne.")]
    public bool enableDoubleJump = true;

    [Tooltip("How many extra jumps are allowed after leaving the ground (1 = one double jump).")]
    [Range(0, 3)] public int bonusAirJumpCount = 1;

    [Tooltip("Vertical impulse for bonus air jumps. If 0, uses PlayerController.jumpForce.")]
    public float doubleJumpForce = 0f;

    [Header("Bubble shield")]
    [Tooltip("Any HeavyAttack press while PowerCore is currently held will summon shield instead of heavy.")]
    public bool enablePowerCoreHeavyShieldCombo = true;

    [Tooltip("Trigger fired when shield activates.")]
    public string bubbleShieldActivateTrigger = "ActivateBubbleShield";

    [Tooltip("Trigger fired when shield breaks.")]
    public string bubbleShieldPopTrigger = "BubbleShieldPop";

    [Tooltip("Shield hits gained per power bar at cast time.")]
    public int bubbleShieldHitsPerPowerBar = 3;

    [Tooltip("Shield hits when cast at zero power bars.")]
    public int bubbleShieldHitsAtZeroPower = 1;

    [Tooltip("At or above this power level, shield reflects enemy projectiles.")]
    [Range(1, 5)] public int bubbleShieldReflectPowerThreshold = 5;

    [Header("Bubble shield visuals")]
    [Tooltip("Optional spawner component on Bubble Blum prefab. If assigned, shield visuals spawn through it.")]
    public ShieldSpawner shieldSpawner;

    [Header("Bubbled (shield) charged dash")]
    [Tooltip("How far Bubble Blum is pushed back from the enemy on bubbled dash contact (world units).")]
    public float shieldDashPlayerBounceDistance = 1f;

    [Tooltip("How far the enemy is pushed away from Bubble Blum on bubbled dash contact (world units).")]
    public float shieldDashEnemyKnockbackDistance = 3f;

    int _nextGroundHeavyVariantIndex;
    HeavyVariant _queuedHeavyVariant = HeavyVariant.HammerSlam;
    bool _queuedHeavyIsAir;
    bool _queuedHeavyAdvanceCycle;

    bool _isAirHammerDiveActive;
    bool _isHammerSlamDamageActive;
    Collider2D[] _bodyHitColliders;
    readonly Collider2D[] _bodyHitBuffer = new Collider2D[24];
    readonly HashSet<int> _airHammerHitEnemyIds = new HashSet<int>();
    bool _warnedMissingHammerHitbox;

    bool _isBubbleShieldActive;
    int _bubbleShieldHitsRemaining;
    bool _bubbleShieldCanReflect;
    bool _shieldBurstBonusApplied;

    GameObject _shieldVisualInstance;

    Projectile _defaultHeavyAttackProjectilePrefab;
    Projectile _defaultHeavyAttackStrongProjectilePrefab;
    Projectile _defaultHeavyAttackFirePoint1ProjectilePrefab;
    Projectile _defaultHeavyAttackFirePoint2ProjectilePrefab;
    int _defaultHeavyProjectileCount;

    protected override void Awake()
    {
        base.Awake();
        CacheDefaultHeavyProjectileProfile();
        if (shieldSpawner == null)
            shieldSpawner = GetComponentInChildren<ShieldSpawner>(true);
        TryResolveHammerSlamHitboxFromHierarchy();
        if (hammerSlamHitboxCollider != null)
            hammerSlamHitboxCollider.enabled = false;
    }

    /// <summary>
    /// Hammer slam uses a dedicated trigger collider. There is no special prefab "container" — use the same pattern as
    /// <see cref="PlayerController.projectileFirePoint"/>: a direct child under the character root. If the inspector slot is empty,
    /// we pick a direct child named HammerSlamHitbox or HitBox so existing prefabs wire up without hunting the field.
    /// </summary>
    void TryResolveHammerSlamHitboxFromHierarchy()
    {
        if (hammerSlamHitboxCollider != null)
            return;

        Transform t = transform.Find("HammerSlamHitbox");
        if (t == null)
            t = transform.Find("HitBox");
        if (t != null)
            hammerSlamHitboxCollider = t.GetComponent<Collider2D>();
    }

    protected override void OnDestroy()
    {
        CancelInvoke(nameof(StopHammerSlamDamageWindow));
        CancelInvoke(nameof(ResetHammerSlamAnimatorBool));
        StopHammerSlamDamageWindow();
        characterAnimator?.SetHammerSlamActive(false);
        DestroyShieldVisualInstance();
        base.OnDestroy();
    }

    protected override int GetMaxBonusAirJumps()
    {
        return enableDoubleJump ? Mathf.Max(0, bonusAirJumpCount) : 0;
    }

    protected override float GetBonusAirJumpImpulse()
    {
        if (doubleJumpForce > 0.01f)
            return doubleJumpForce;
        return jumpForce;
    }

    protected override void TryJump()
    {
        bool wasGrounded = isGrounded;
        int bonusBefore = _bonusAirJumpsRemaining;

        base.TryJump();

        bool usedBonusJump = !wasGrounded && bonusBefore > _bonusAirJumpsRemaining;
        if (!usedBonusJump)
            return;

        // After a double jump, Bubble Blum should immediately be able to act again.
        CancelInvoke(nameof(EndLightAttackWindow));
        CancelInvoke(nameof(EndHeavyAttackWindow));
        EndLightAttackWindow();
        EndHeavyAttackWindow();
        StopAirHammerDive();
        StopHammerSlamDamageWindow();
        ResetHammerSlamAnimatorBool();
        characterAnimator?.ClearJumpStateForActionCancel();
    }

    protected override bool ShouldLockMovementDuringProjectileAttacks()
    {
        return true;
    }

    protected override void FixedUpdate()
    {
        SyncShieldCoreBurstBonusState();

        if (rb != null && _isAirHammerDiveActive)
            rb.linearVelocity = new Vector2(0f, -Mathf.Abs(airHammerDiveSpeed));

        if (_isHammerSlamDamageActive)
        {
            ApplyHammerSlamBodyDamage();
            if (ComputeGroundedNow())
                StopAirHammerDive();
        }

        base.FixedUpdate();
    }

    protected override void TryHeavyAttack()
    {
        if (enablePowerCoreHeavyShieldCombo && controls != null && controls.Player.PowerCore.IsPressed())
        {
            ToggleBubbleShieldFromCombo();
            return;
        }

        if (_isBubbleShieldActive)
            return;

        QueueHeavyVariantForNextHeavy();
        LogQueuedHeavyVariantSelection();
        base.TryHeavyAttack();
    }

    protected override void TryLightAttack()
    {
        if (_isBubbleShieldActive)
            return;
        base.TryLightAttack();
    }

    protected override bool CanUseOffensiveAbilities()
    {
        return !_isBubbleShieldActive;
    }

    protected override bool CanUseCoreBurstAbility()
    {
        // Bubble Blum can still trigger Core Burst while shielded.
        return true;
    }

    protected override bool TryConsumeHeavyAttackResource()
    {
        if (_queuedHeavyVariant == HeavyVariant.GumDropSummon)
        {
            if (CoreManager.Instance == null || !CoreManager.Instance.TrySpendPowerBars(Mathf.Max(0, gumDropPowerBarsRequired)))
                return false;
        }
        else if (_queuedHeavyVariant == HeavyVariant.JawBreakerSummon)
        {
            if (CoreManager.Instance == null || !CoreManager.Instance.TrySpendPowerBars(Mathf.Max(0, jawBreakerPowerBarsRequired)))
                return false;
        }

        if (_queuedHeavyAdvanceCycle && cycleGroundHeavyVariants)
            _nextGroundHeavyVariantIndex = (_nextGroundHeavyVariantIndex + 1) % 3;

        return true;
    }

    protected override void PlayHeavyAttackAnimation(bool useAirHeavy)
    {
        ConfigureHeavyProjectilesForVariant(_queuedHeavyVariant);

        string stateName = GetVariantStateName(_queuedHeavyVariant);
        // Direct state play bypasses RestartHeavyAttack(), so IsAttacking must be set or the Animator can reject / exit the slam.
        characterAnimator?.SetAttackActive(true);
        bool playedVariantState = characterAnimator != null && characterAnimator.TryPlayStateByNameIfExists(stateName);
        if (!playedVariantState)
            base.PlayHeavyAttackAnimation(useAirHeavy);

        if (_queuedHeavyVariant == HeavyVariant.HammerSlam && useAirHeavy)
            StartAirHammerDive();
        else
            StopAirHammerDive();

        if (_queuedHeavyVariant == HeavyVariant.HammerSlam)
            StartHammerSlamAnimatorWindow();
        else
            StopHammerSlamDamageWindow();
        
        if (_queuedHeavyVariant == HeavyVariant.HammerSlam)
            StartHammerSlamDamageWindow();
        else
            ResetHammerSlamAnimatorBool();
    }

    protected override float GetHeavyAttackWindowDuration()
    {
        if (_queuedHeavyVariant == HeavyVariant.HammerSlam)
            return Mathf.Max(0.05f, hammerSlamDuration);
        return base.GetHeavyAttackWindowDuration();
    }

    protected override bool ShouldFreezeDuringHeavyAttack(bool useAirHeavy)
    {
        // Bubble Blum: Gum Drop + Jaw Breaker keep full heavy freeze.
        return _queuedHeavyVariant == HeavyVariant.GumDropSummon
            || _queuedHeavyVariant == HeavyVariant.JawBreakerSummon;
    }

    protected override float GetPostHeavyEndFreezeDuration(bool useAirHeavy)
    {
        // Hammer slam gets a tiny end-stop freeze for impact feel.
        if (_queuedHeavyVariant == HeavyVariant.HammerSlam)
            return Mathf.Max(0f, hammerSlamEndFreezeDuration);
        return 0f;
    }

    protected override void GetHeavyAttackFirePointPair(out Transform point1, out Transform point2)
    {
        if (_queuedHeavyVariant == HeavyVariant.GumDropSummon)
        {
            point1 = projectileFirePoint5 != null ? projectileFirePoint5 : projectileFirePoint;
            point2 = projectileFirePoint6 != null ? projectileFirePoint6 : projectileFirePoint2;
            return;
        }

        if (_queuedHeavyVariant == HeavyVariant.JawBreakerSummon)
        {
            point1 = projectileFirePoint3 != null ? projectileFirePoint3 : projectileFirePoint;
            point2 = projectileFirePoint4 != null ? projectileFirePoint4 : projectileFirePoint2;
            return;
        }

        base.GetHeavyAttackFirePointPair(out point1, out point2);
    }

    protected override bool IsEmpoweredDashAvailable()
    {
        return _isBubbleShieldActive;
    }

    protected override void SetEmpoweredDashAnimatorState(bool value)
    {
        characterAnimator?.SetBubbled(value);
        characterAnimator?.SetCharged(false);
    }

    protected override void TriggerEmpoweredDashAnimation(bool empowered)
    {
        characterAnimator?.TriggerDash();
    }

    protected override string GetEmpoweredDashLabel()
    {
        return "bubbled";
    }

    protected override bool ShouldChargedDashPhaseThroughEnemyLayers()
    {
        return false;
    }

    protected override void PrepareChargedDashHit(Collider2D hitCollider, Component damageableRoot)
    {
        if (!_isBubbleShieldActive || rb == null || hitCollider == null || damageableRoot == null)
            return;

        Vector2 playerPos = rb.position;
        Vector2 awayFromPlayer = ((Vector2)damageableRoot.transform.position - playerPos);
        if (awayFromPlayer.sqrMagnitude < 0.0001f)
        {
            int d = GetDashDirectionSign();
            awayFromPlayer = new Vector2(d >= 0 ? 1f : -1f, 0f);
        }
        awayFromPlayer.Normalize();

        float playerBack = Mathf.Max(0f, shieldDashPlayerBounceDistance);
        float enemyPush = Mathf.Max(0f, shieldDashEnemyKnockbackDistance);

        rb.MovePosition(rb.position - awayFromPlayer * playerBack);

        Rigidbody2D enemyRb = damageableRoot.GetComponentInParent<Rigidbody2D>();
        if (enemyRb != null && enemyRb.bodyType != RigidbodyType2D.Static)
            enemyRb.MovePosition(enemyRb.position + awayFromPlayer * enemyPush);
        else
            damageableRoot.transform.position += (Vector3)(awayFromPlayer * enemyPush);
    }

    public override bool OnIncomingDamageAttempt(int damage, Vector2 hitFromPosition)
    {
        if (!_isBubbleShieldActive)
            return false;

        ConsumeBubbleShieldHit();
        return true;
    }

    public override bool OnIncomingProjectile(Projectile projectile, Collider2D hitCollider)
    {
        if (!_isBubbleShieldActive || projectile == null)
            return false;

        bool reflectThisHit = _bubbleShieldCanReflect;
        ConsumeBubbleShieldHit();

        if (reflectThisHit)
        {
            if (CoreManager.Instance != null && CoreManager.Instance.IsInCoreBurst)
                projectile.damage = Mathf.Max(1, projectile.damage * 2);

            projectile.owner = transform;
            projectile.isPlayerProjectile = true;
            projectile.SetDirection(-projectile.moveDirection);
        }
        else
        {
            Destroy(projectile.gameObject);
        }

        return true;
    }

    void QueueHeavyVariantForNextHeavy()
    {
        _queuedHeavyIsAir = ComputeUseAirCombatMoves();
        _queuedHeavyAdvanceCycle = false;

        // Bubble Blum heavy priority is power-tier based (not alternating cycle):
        // - 4+ bars: Jaw Breaker
        // - 3 bars: Gum Drop
        // - below 3: Hammer Slam
        _queuedHeavyVariant = ResolveHeavyVariantByPowerTier();
    }

    HeavyVariant ResolveHeavyVariantByPowerTier()
    {
        int powerLevel = CoreManager.Instance != null ? CoreManager.Instance.GetPowerLevel() : 0;
        int jawCost = Mathf.Max(0, jawBreakerPowerBarsRequired);
        int gumCost = Mathf.Max(0, gumDropPowerBarsRequired);

        if (powerLevel >= jawCost)
            return HeavyVariant.JawBreakerSummon;
        if (powerLevel >= gumCost)
            return HeavyVariant.GumDropSummon;
        return HeavyVariant.HammerSlam;
    }

    HeavyVariant ResolveGroundHeavyByPower(HeavyVariant requested, out bool shouldAdvanceOnSuccess)
    {
        shouldAdvanceOnSuccess = true;
        int powerLevel = CoreManager.Instance != null ? CoreManager.Instance.GetPowerLevel() : 0;

        if (requested == HeavyVariant.GumDropSummon && powerLevel < Mathf.Max(0, gumDropPowerBarsRequired))
        {
            shouldAdvanceOnSuccess = false;
            return HeavyVariant.HammerSlam;
        }

        if (requested == HeavyVariant.JawBreakerSummon && powerLevel < Mathf.Max(0, jawBreakerPowerBarsRequired))
        {
            shouldAdvanceOnSuccess = false;
            return HeavyVariant.HammerSlam;
        }

        return requested;
    }

    void LogQueuedHeavyVariantSelection()
    {
        if (!debugLogHeavyVariantSelection)
            return;

        int powerLevel = CoreManager.Instance != null ? CoreManager.Instance.GetPowerLevel() : 0;
        Debug.Log($"[BubbleBlum] Heavy queued: variant={_queuedHeavyVariant}, air={_queuedHeavyIsAir}, power={powerLevel}, cycleIndex={_nextGroundHeavyVariantIndex}");
    }

    string GetVariantStateName(HeavyVariant variant)
    {
        switch (variant)
        {
            case HeavyVariant.HammerSlam:
                return hammerSlamStateName;
            case HeavyVariant.GumDropSummon:
                return gumDropSummonStateName;
            case HeavyVariant.JawBreakerSummon:
                return jawBreakerSummonStateName;
            default:
                return "";
        }
    }

    void StartAirHammerDive()
    {
        _isAirHammerDiveActive = true;
        _airHammerHitEnemyIds.Clear();
    }

    void StopAirHammerDive()
    {
        _isAirHammerDiveActive = false;
        _airHammerHitEnemyIds.Clear();
    }

    void ApplyHammerSlamBodyDamage()
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.useLayerMask = true;
        filter.layerMask = airHammerDamageLayers;
        filter.useTriggers = true;

        if (hammerSlamHitboxCollider != null)
        {
            ProcessHammerSlamColliderOverlap(hammerSlamHitboxCollider, filter);
            return;
        }

        if (!allowLegacyBodyColliderFallback)
        {
            if (!_warnedMissingHammerHitbox)
            {
                _warnedMissingHammerHitbox = true;
                Debug.LogWarning("[BubbleBlum] Hammer Slam hitbox is not assigned. Assign hammerSlamHitboxCollider to apply slam damage.");
            }
            return;
        }

        if (_bodyHitColliders == null || _bodyHitColliders.Length == 0)
            _bodyHitColliders = GetComponentsInChildren<Collider2D>();

        for (int i = 0; i < _bodyHitColliders.Length; i++)
        {
            Collider2D body = _bodyHitColliders[i];
            if (body == null || !body.enabled) continue;
            ProcessHammerSlamColliderOverlap(body, filter);
        }
    }

    void ProcessHammerSlamColliderOverlap(Collider2D sourceCollider, ContactFilter2D filter)
    {
        if (sourceCollider == null || !sourceCollider.enabled) return;

        int hits = sourceCollider.Overlap(filter, _bodyHitBuffer);
        for (int h = 0; h < hits; h++)
        {
            Collider2D targetCol = _bodyHitBuffer[h];
            if (targetCol == null) continue;

            IPlayerDamageable damageable = targetCol.GetComponentInParent<IPlayerDamageable>();
            if (damageable == null) continue;

            Component damageableComponent = damageable as Component;
            if (damageableComponent == null) continue;

            int id = damageableComponent.gameObject.GetInstanceID();
            if (_airHammerHitEnemyIds.Contains(id)) continue;
            _airHammerHitEnemyIds.Add(id);

            int finalDamage = Mathf.Max(1, hammerSlamDamage);
            if (CoreManager.Instance != null)
            {
                float mult = Mathf.Max(0f, CoreManager.Instance.GetAttackMultiplier());
                finalDamage = Mathf.Max(1, Mathf.RoundToInt(finalDamage * mult));
            }

            damageable.TakeDamage(finalDamage, transform.position, airHammerSlamBodyKnockback);
            if (CoreManager.Instance != null)
                CoreManager.Instance.AddCorePoint();
        }
    }

    bool TryActivateBubbleShield()
    {
        if (_isBubbleShieldActive)
            return false;

        int hits = GetShieldHitsForCurrentPowerLevel();

        _isBubbleShieldActive = true;
        _bubbleShieldHitsRemaining = hits;
        _shieldBurstBonusApplied = CoreManager.Instance != null && CoreManager.Instance.IsInCoreBurst;

        int powerLevel = CoreManager.Instance != null ? CoreManager.Instance.GetPowerLevel() : 0;
        _bubbleShieldCanReflect = powerLevel >= Mathf.Max(1, bubbleShieldReflectPowerThreshold);

        characterAnimator?.SetBubbleShieldActive(true);
        characterAnimator?.SetBubbled(true);
        if (!string.IsNullOrEmpty(bubbleShieldActivateTrigger))
            characterAnimator?.TriggerByName(bubbleShieldActivateTrigger);

        SpawnShieldVisualFromRegistry();

        Debug.Log($"[BubbleBlum] Bubble shield activated. hits={_bubbleShieldHitsRemaining}, reflect={_bubbleShieldCanReflect}");
        return true;
    }

    void ToggleBubbleShieldFromCombo()
    {
        if (_isBubbleShieldActive)
        {
            DeactivateBubbleShield();
            return;
        }

        TryActivateBubbleShield();
    }

    void SpawnShieldVisualFromRegistry()
    {
        DestroyShieldVisualInstance();
        if (CoreManager.Instance == null) return;

        string id = CoreManager.Instance.GetResolvedPlayableCharacterId();
        if (!CoreManager.Instance.TryGetCharacterShieldDefinition(id, out CharacterShieldDefinition def))
            return;

        if (def.shieldKind != CharacterShieldKind.BubbleShield)
            return;

        if (def.shieldVisualPrefab == null)
            return;

        if (shieldSpawner != null)
        {
            _shieldVisualInstance = shieldSpawner.SpawnShield(def.shieldVisualPrefab);
            return;
        }

        _shieldVisualInstance = Instantiate(def.shieldVisualPrefab, transform);
        _shieldVisualInstance.name = def.shieldVisualPrefab.name + " (instance)";
    }

    void DestroyShieldVisualInstance()
    {
        if (shieldSpawner != null)
            shieldSpawner.DespawnShield();

        if (_shieldVisualInstance == null) return;
        Destroy(_shieldVisualInstance);
        _shieldVisualInstance = null;
    }

    void ConsumeBubbleShieldHit()
    {
        if (!_isBubbleShieldActive) return;

        _bubbleShieldHitsRemaining = Mathf.Max(0, _bubbleShieldHitsRemaining - 1);
        if (_bubbleShieldHitsRemaining > 0) return;

        DeactivateBubbleShield(playPopAnimation: true);
        Debug.Log("[BubbleBlum] Bubble shield broke.");
    }

    void DeactivateBubbleShield(bool playPopAnimation = false)
    {
        _isBubbleShieldActive = false;
        _bubbleShieldCanReflect = false;
        _bubbleShieldHitsRemaining = 0;
        _shieldBurstBonusApplied = false;
        characterAnimator?.SetBubbleShieldActive(false);
        characterAnimator?.SetBubbled(false);
        if (playPopAnimation && !string.IsNullOrEmpty(bubbleShieldPopTrigger))
            characterAnimator?.TriggerByName(bubbleShieldPopTrigger);
        DestroyShieldVisualInstance();
    }

    void StartHammerSlamAnimatorWindow()
    {
        float duration = Mathf.Max(0.05f, hammerSlamDuration);
        characterAnimator?.SetHammerSlamActive(true);
        CancelInvoke(nameof(ResetHammerSlamAnimatorBool));
        Invoke(nameof(ResetHammerSlamAnimatorBool), duration);
    }

    void StartHammerSlamDamageWindow()
    {
        float duration = Mathf.Max(0.05f, hammerSlamDuration);
        _isHammerSlamDamageActive = true;
        _airHammerHitEnemyIds.Clear();
        if (hammerSlamHitboxCollider != null)
            hammerSlamHitboxCollider.enabled = true;
        CancelInvoke(nameof(StopHammerSlamDamageWindow));
        Invoke(nameof(StopHammerSlamDamageWindow), duration);
    }

    void StopHammerSlamDamageWindow()
    {
        _isHammerSlamDamageActive = false;
        _airHammerHitEnemyIds.Clear();
        if (hammerSlamHitboxCollider != null)
            hammerSlamHitboxCollider.enabled = false;
    }

    void ResetHammerSlamAnimatorBool()
    {
        characterAnimator?.SetHammerSlamActive(false);
    }

    void CacheDefaultHeavyProjectileProfile()
    {
        _defaultHeavyAttackProjectilePrefab = heavyAttackProjectilePrefab;
        _defaultHeavyAttackStrongProjectilePrefab = heavyAttackStrongProjectilePrefab;
        _defaultHeavyAttackFirePoint1ProjectilePrefab = heavyAttackFirePoint1ProjectilePrefab;
        _defaultHeavyAttackFirePoint2ProjectilePrefab = heavyAttackFirePoint2ProjectilePrefab;
        _defaultHeavyProjectileCount = heavyProjectileCount;
    }

    void RestoreDefaultHeavyProjectileProfile()
    {
        heavyAttackProjectilePrefab = _defaultHeavyAttackProjectilePrefab;
        heavyAttackStrongProjectilePrefab = _defaultHeavyAttackStrongProjectilePrefab;
        heavyAttackFirePoint1ProjectilePrefab = _defaultHeavyAttackFirePoint1ProjectilePrefab;
        heavyAttackFirePoint2ProjectilePrefab = _defaultHeavyAttackFirePoint2ProjectilePrefab;
        heavyProjectileCount = _defaultHeavyProjectileCount;
    }

    void ConfigureHeavyProjectilesForVariant(HeavyVariant variant)
    {
        if (variant == HeavyVariant.HammerSlam)
        {
            heavyAttackProjectilePrefab = null;
            heavyAttackStrongProjectilePrefab = null;
            heavyAttackFirePoint1ProjectilePrefab = null;
            heavyAttackFirePoint2ProjectilePrefab = null;
            heavyProjectileCount = 1;
            return;
        }

        if (variant == HeavyVariant.GumDropSummon)
        {
            SetGumDropSummonProjectileProfile();
            return;
        }

        if (variant == HeavyVariant.JawBreakerSummon)
        {
            SetJawBreakerSummonProjectileProfile();
            return;
        }
    void SetJawBreakerSummonProjectileProfile()
    {
        Projectile p1 = jawBreakerSummonProjectilePrefab != null
            ? jawBreakerSummonProjectilePrefab
            : _defaultHeavyAttackProjectilePrefab;
        Projectile p2 = jawBreakerSummonProjectilePrefab2 != null
            ? jawBreakerSummonProjectilePrefab2
            : p1;

        heavyAttackProjectilePrefab = p1;
        heavyAttackStrongProjectilePrefab = p1;
        heavyAttackFirePoint1ProjectilePrefab = p1;
        heavyAttackFirePoint2ProjectilePrefab = p2;
        heavyProjectileCount = Mathf.Max(2, jawBreakerProjectileCount);
    }


        RestoreDefaultHeavyProjectileProfile();
    }

    void SetGumDropSummonProjectileProfile()
    {
        Projectile p1 = gumDropSummonProjectilePrefab != null
            ? gumDropSummonProjectilePrefab
            : _defaultHeavyAttackProjectilePrefab;
        Projectile p2 = gumDropSummonProjectilePrefab2 != null
            ? gumDropSummonProjectilePrefab2
            : p1;

        heavyAttackProjectilePrefab = p1;
        heavyAttackStrongProjectilePrefab = p1;
        heavyAttackFirePoint1ProjectilePrefab = p1;
        heavyAttackFirePoint2ProjectilePrefab = p2;

        int count = Mathf.Max(1, gumDropProjectileCount);
        if (gumDropSummonProjectilePrefab2 != null)
            count = Mathf.Max(count, 2);
        heavyProjectileCount = count;
    }

    void SetSummonProjectileProfile(Projectile summonProjectile, int projectileCount)
    {
        Projectile resolved = summonProjectile != null ? summonProjectile : _defaultHeavyAttackProjectilePrefab;
        heavyAttackProjectilePrefab = resolved;
        heavyAttackStrongProjectilePrefab = resolved;
        heavyAttackFirePoint1ProjectilePrefab = resolved;
        heavyAttackFirePoint2ProjectilePrefab = resolved;
        heavyProjectileCount = Mathf.Max(1, projectileCount);
    }

    int GetShieldHitsForCurrentPowerLevel()
    {
        int powerLevel = CoreManager.Instance != null ? CoreManager.Instance.GetPowerLevel() : 0;
        int baseHits = powerLevel <= 0
            ? Mathf.Max(1, bubbleShieldHitsAtZeroPower)
            : Mathf.Max(1, powerLevel * Mathf.Max(1, bubbleShieldHitsPerPowerBar));

        if (CoreManager.Instance != null && CoreManager.Instance.IsInCoreBurst)
            baseHits *= 2;

        return Mathf.Max(1, baseHits);
    }

    void SyncShieldCoreBurstBonusState()
    {
        if (!_isBubbleShieldActive || CoreManager.Instance == null)
            return;

        bool burstActive = CoreManager.Instance.IsInCoreBurst;
        if (burstActive == _shieldBurstBonusApplied)
            return;

        if (burstActive)
            _bubbleShieldHitsRemaining = Mathf.Max(1, _bubbleShieldHitsRemaining * 2);
        else
            _bubbleShieldHitsRemaining = Mathf.Max(1, Mathf.CeilToInt(_bubbleShieldHitsRemaining * 0.5f));

        _shieldBurstBonusApplied = burstActive;
    }
}
