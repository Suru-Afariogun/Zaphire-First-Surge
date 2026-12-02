using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bubble Blum Boss expansion: run/dash chase, Android Rush phase, held jaw breakers,
/// special air pattern, playable-style afterimages, and wall-platform turnaround.
/// </summary>
public partial class BubbleBlumBoss
{
    [Header("Run / Dash chase")]
    public bool enableRunDashChase = true;
    public float runChaseSpeed = 13f;
    public float dashSpeed = 25f;
    public float dashDuration = 0.22f;
    public float dashCooldown = 1.1f;
    [Tooltip("If farther than this, dash to catch up before running/jumping.")]
    public float preferDashDistance = 4.5f;
    [Tooltip("Only mega jump-chase when farther than this AND dash is on cooldown.")]
    public float preferJumpChaseDistance = 14f;
    [Range(0f, 1f)] public float jumpChaseChanceWhenFar = 0.2f;
    public string runAnimatorStateName = "Boss Bubble Blum run";
    public string dashAnimatorStateName = "Boss Bubble Blum dash";
    public string jumpAnimatorStateName = "BubbleJump";
    [Tooltip("Fall pose uses the final FireingBubbleShot sprite.")]
    public string fallAnimatorStateName = "Boss Bubble Blum fall";
    public LayerMask wallPlatformLayers;
    public float wallProbeDistance = 0.55f;

    [Header("Android Rush phase")]
    public bool androidRushIsPersistentPhase = true;
    public float androidRushSpeedMultiplier = 2f;
    [Tooltip("Jump force multiplier while Android Rush is active.")]
    public float androidRushJumpMultiplier = 1.65f;
    [Tooltip("Fall gravity multiplier while Android Rush is active.")]
    public float androidRushFallMultiplier = 1.85f;
    public float androidRushExtraInvincibility = 0.2f;
    public float androidRushShortStagger = 0.12f;
    public int androidRushSpecialEveryNAttacks = 5;
    public int bubbleShieldEveryHitsTaken = 9;
    [Range(0f, 1f)] public float shieldSlamChanceWhenReady = 0.12f;

    [Header("Late-phase pressure")]
    [Range(0.05f, 0.5f)] public float latePhaseHealthFraction = 0.2f;
    [Tooltip("Hits between auto bubble-shield activations during late phase.")]
    public int latePhaseBubbleShieldEveryHits = 2;
    [Tooltip("Flat bonus added to move/run speed in late phase.")]
    public float latePhaseOverallSpeedBonus = 3f;
    [Tooltip("Flat bonus added to dash/action speed; also speeds decision timers.")]
    public float latePhaseActionSpeedBonus = 6f;
    [Tooltip("Core Burst-style activation pose when Android Rush first turns on.")]
    public string androidRushActivateStateName = "Boss Bubble Blum Android Rush Activate";
    public float androidRushActivateDuration = 0.55f;
    [Tooltip("Auto bubble fire interval multiplier while Android Rush is active (<1 = faster than normal).")]
    public float androidRushBubbleFireIntervalMultiplier = 0.55f;
    public int androidRushBubbleBurstCount = 2;
    public float androidRushBubbleBurstGap = 0.1f;
    public float androidRushBubbleSpeedMultiplier = 1.7f;

    [Header("Summon / hammer air rules")]
    [Tooltip("Non-special summon jump height (world units).")]
    public float summonHoverHeight = 7f;
    [Tooltip("Boss must be within this many world units of the player before a non-special summon can start.")]
    public float summonMaxHorizontalDistance = 8f;
    [Tooltip("How high above the player regular jaw breakers spawn.")]
    public float summonJawAbovePlayerHeight = 12f;
    [Tooltip("How high above the player regular gum-drop bombs spawn.")]
    public float summonBombAbovePlayerHeight = 7f;
    [Tooltip("Horizontal gap between non-special jaw breakers.")]
    public float summonJawSpacing = 1f;
    [Tooltip("How many jaw breakers a regular (non-special) jaw summon drops.")]
    public int regularJawSummonCount = 3;
    [Tooltip("Horizontal gap between non-special gum-drop bombs.")]
    public float summonBombSpacing = 1f;
    [Tooltip("How many gum-drop bombs a regular (non-special) bomb summon drops.")]
    public int regularBombSummonCount = 7;
    [Tooltip("Compresses non-special jump air time. 1 = floaty default; ~1.75-2.0 = snappier without frantic.")]
    public float nonSpecialJumpGravityMul = 1.85f;
    public float aerialHammerChance = 0.7f;
    public float aerialHammerHoverHeight = 3f;
    [Tooltip("Downward speed when diving into an aerial hammer slam.")]
    public float aerialHammerDropSpeed = 150f;

    [Header("Android Rush special pattern")]
    public float specialHoverLockYOffset = 13f;
    public float specialSideOffset = 13f;
    public float specialFrontOffset = 4f;
    public float specialDashSpeed = 26f;
    [Tooltip("Upward travel speed when rising into the special hover (units/sec).")]
    public float specialRiseSpeed = 110f;
    [Tooltip("Movement + animator speed while dashing/summoning in the special air pattern.")]
    public float specialAirPatternSpeedMultiplier = 6f;

    [Header("Bubble shield slam hops")]
    [Tooltip("Max horizontal distance per shield-slam hop toward the player.")]
    public float shieldSlamMaxHopDistance = 4f;
    [Tooltip("How many jump+slam hops before the shield pops.")]
    public int shieldSlamHopCount = 8;
    [Tooltip("Hop apex height for each shield-slam bounce (clamped by max bounce height).")]
    public float shieldSlamHopHeight = 5f;
    [Tooltip("Hard cap on shield-slam bounce/hop height in world units.")]
    public float shieldSlamMaxBounceHeight = 5f;
    [Tooltip("Speeds horizontal hop travel only. Does not increase jump height or slam fall.")]
    public float shieldSlamSpeedMultiplier = 2.4f;
    [Tooltip("Downward speed for Bubble Shield Slam landings. Keep moderate now that hops are low.")]
    public float shieldSlamFallSpeed = 34f;
    [Tooltip("Peak hang time during shield slam (keep tiny for snappy bounces).")]
    public float shieldSlamPauseAtPeak = 0.02f;
    [Tooltip("How many held jaw breakers to place across the arena during the special.")]
    public int specialJawCount = 6;
    [Tooltip("Minimum world-unit gap between special-pattern jaw breakers.")]
    public float specialJawMinSpacing = 1.5f;
    public int specialHammerCount = 9;
    [Tooltip("How many quick-slam sets in the special hammer finale.")]
    public int specialHammerSets = 3;
    [Tooltip("Quick hammer slams per set.")]
    public int specialHammersPerSet = 3;
    [Tooltip("Dash distance toward the player between quick-slam sets.")]
    public float specialHammerSetDashDistance = 15f;
    [Tooltip("Multiplier vs normal dash speed for between-set hammer dashes.")]
    public float specialHammerSetDashSpeedMultiplier = 6f;
    [Tooltip("Legacy per-slam step (unused by the 3x3 set finale).")]
    public float specialHammerForwardStep = 2f;
    [Tooltip("Gap between consecutive quick hammers inside a set.")]
    public float specialHammerInterval = 0.02f;
    [Tooltip("Animator speed for quick special-pattern hammers.")]
    public float specialHammerAnimSpeed = 4.5f;
    [Tooltip("Height of the finale jump before the triple Bubble Gum Barricade volley.")]
    public float specialFinaleBarricadeJumpHeight = 10f;
    [Tooltip("Vertical rise speed for the finale barricade jump (world units / sec).")]
    public float specialFinaleBarricadeRiseSpeed = 120f;
    [Tooltip("Brief hang after firing the barricade volley before dropping.")]
    public float specialFinaleBarricadeHang = 0.12f;
    public Projectile bossJawbreakerHoldPrefab;

    [Header("Android Rush afterimages (playable Core Burst style)")]
    public bool showAndroidRushAfterimages = true;
    public Color androidRushAfterimageColor = new Color(1f, 0.92f, 0.2f, 1f);
    public float androidRushAfterimage1Delay = 0.05f;
    public float androidRushAfterimage2Delay = 0.1f;
    public float androidRushAfterimage1Alpha = 0.55f;
    public float androidRushAfterimage2Alpha = 0.3f;
    public float androidRushAfterimage1Brightness = 1.1f;
    public float androidRushAfterimage2Brightness = 0.9f;

    bool _androidRushActive;
    bool _androidRushActivationPlaying;
    int _attacksSinceAndroidRushSpecial;
    int _specialPatternUseCount;
    int _totalHitsTaken;
    int _hitsSincePlayableShield;
    float _dashCooldownTimer;
    bool _hoverLockActive;
    float _hoverLockY;
    bool _playableShieldActive;
    float _cachedAnimatorSpeed = 1f;
    /// <summary>Soft-break for stuck run/dash loops without StopAllCoroutines.</summary>
    bool _softAbortMovement;
    readonly List<Projectile> _heldJawbreakers = new List<Projectile>(8);
    readonly List<AfterimageSnap> _afterimageSnaps = new List<AfterimageSnap>(64);
    SpriteRenderer _afterimage1;
    SpriteRenderer _afterimage2;

    struct AfterimageSnap
    {
        public float time;
        public Vector3 position;
        public Vector3 scale;
        public Sprite sprite;
    }

    bool IsLatePhase =>
        currentHealth <= Mathf.CeilToInt(maxHealth * Mathf.Clamp01(latePhaseHealthFraction));

    float LateMoveBonus => IsLatePhase ? Mathf.Max(0f, latePhaseOverallSpeedBonus) : 0f;
    float LateActionBonus => IsLatePhase ? Mathf.Max(0f, latePhaseActionSpeedBonus) : 0f;
    float DecisionSpeedMul => IsLatePhase ? (1f + LateActionBonus / 10f) : 1f;

    float EffectiveMoveSpeed =>
        (moveSpeed + LateMoveBonus) * (_androidRushActive ? Mathf.Max(1f, androidRushSpeedMultiplier) : 1f);

    float EffectiveRunSpeed =>
        (runChaseSpeed + LateMoveBonus) * (_androidRushActive ? Mathf.Max(1f, androidRushSpeedMultiplier) : 1f)
        + LateActionBonus * 0.35f;

    float EffectiveDashSpeed =>
        dashSpeed * (_androidRushActive ? Mathf.Max(1f, androidRushSpeedMultiplier) : 1f) + LateActionBonus;

    float EffectiveJumpForce =>
        jumpForce
        * (_androidRushActive ? Mathf.Max(1f, androidRushJumpMultiplier) : 1f)
        * (IsLatePhase ? 1.15f : 1f);

    float EffectiveFallMultiplier =>
        fallMultiplier
        * (_androidRushActive ? Mathf.Max(1f, androidRushFallMultiplier) : 1f)
        * (IsLatePhase ? 1.2f : 1f);

    float EffectiveDashCooldown =>
        Mathf.Max(0.05f, dashCooldown / Mathf.Max(1f, DecisionSpeedMul));

    float ScaledDecisionWait(float seconds) =>
        Mathf.Max(0f, seconds) / Mathf.Max(1f, DecisionSpeedMul);

    void UpdateAndroidRushAfterimages()
    {
        if (!showAndroidRushAfterimages || !_androidRushActive || spriteRenderer == null || spriteRenderer.sprite == null)
        {
            if (_afterimage1 != null) _afterimage1.enabled = false;
            if (_afterimage2 != null) _afterimage2.enabled = false;
            _afterimageSnaps.Clear();
            return;
        }

        EnsureAfterimageRenderers();
        float now = Time.time;
        _afterimageSnaps.Add(new AfterimageSnap
        {
            time = now,
            position = transform.position,
            scale = transform.localScale,
            sprite = spriteRenderer.sprite
        });
        float prune = now - Mathf.Max(androidRushAfterimage1Delay, androidRushAfterimage2Delay) - 0.5f;
        while (_afterimageSnaps.Count > 0 && _afterimageSnaps[0].time < prune)
            _afterimageSnaps.RemoveAt(0);

        ApplyAfterimage(_afterimage1, now - androidRushAfterimage1Delay, androidRushAfterimage1Alpha, androidRushAfterimage1Brightness, -2);
        ApplyAfterimage(_afterimage2, now - androidRushAfterimage2Delay, androidRushAfterimage2Alpha, androidRushAfterimage2Brightness, -3);
    }

    void EnsureAfterimageRenderers()
    {
        if (_afterimage1 == null) _afterimage1 = CreateAfterimageRenderer("BossAndroidRushAfterimage_1");
        if (_afterimage2 == null) _afterimage2 = CreateAfterimageRenderer("BossAndroidRushAfterimage_2");
    }

    SpriteRenderer CreateAfterimageRenderer(string objectName)
    {
        GameObject go = new GameObject(objectName);
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            r.sharedMaterial = spriteRenderer.sharedMaterial;
            r.sortingLayerID = spriteRenderer.sortingLayerID;
            r.sortingOrder = spriteRenderer.sortingOrder - 2;
        }
        r.enabled = false;
        return r;
    }

    void ApplyAfterimage(SpriteRenderer target, float targetTime, float alpha, float brightness, int sortOffset)
    {
        if (target == null) return;
        if (!TryGetAfterimageSnap(targetTime, out AfterimageSnap snap))
        {
            target.enabled = false;
            return;
        }
        target.enabled = true;
        target.sprite = snap.sprite;
        target.flipX = false;
        target.sortingLayerID = spriteRenderer.sortingLayerID;
        target.sortingOrder = spriteRenderer.sortingOrder + sortOffset;
        target.transform.position = snap.position;
        target.transform.localScale = snap.scale;
        Color c = androidRushAfterimageColor * brightness;
        c.a = Mathf.Clamp01(alpha);
        target.color = c;
    }

    bool TryGetAfterimageSnap(float targetTime, out AfterimageSnap snap)
    {
        for (int i = _afterimageSnaps.Count - 1; i >= 0; i--)
        {
            if (_afterimageSnaps[i].time <= targetTime)
            {
                snap = _afterimageSnaps[i];
                return true;
            }
        }
        snap = default;
        return false;
    }

    void ApplyHoverLockIfNeeded()
    {
        if (!_hoverLockActive || rb == null) return;
        Vector2 p = rb.position;
        p.y = _hoverLockY;
        rb.position = p;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
    }

    void BeginHoverLockAt(float worldY)
    {
        _hoverLockActive = true;
        _hoverLockY = worldY;
        if (rb != null)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
    }

    void EndHoverLock()
    {
        _hoverLockActive = false;
    }

    bool ProbeWallInDirection(float dirX)
    {
        if (rb == null) return false;
        LayerMask mask = wallPlatformLayers.value != 0 ? wallPlatformLayers : groundLayer;
        Vector2 origin = rb.position + Vector2.up * 0.6f;
        RaycastHit2D hit = Physics2D.Raycast(origin, new Vector2(Mathf.Sign(dirX), 0f), Mathf.Max(0.1f, wallProbeDistance), mask);
        if (hit.collider == null) return false;
        // Treat steep/near-vertical contacts as wall platforms (stacked ground walls).
        return Mathf.Abs(hit.normal.x) >= 0.55f;
    }

    float ClampDashTargetX(float desiredX, float fromX)
    {
        float dir = Mathf.Sign(desiredX - fromX);
        if (Mathf.Abs(dir) < 0.01f) return desiredX;
        if (!ProbeWallInDirection(dir)) return desiredX;
        // Cut trip short: stop just before the wall.
        Vector2 origin = new Vector2(fromX, (rb != null ? rb.position.y : transform.position.y) + 0.6f);
        LayerMask mask = wallPlatformLayers.value != 0 ? wallPlatformLayers : groundLayer;
        RaycastHit2D hit = Physics2D.Raycast(origin, new Vector2(dir, 0f), 40f, mask);
        if (hit.collider == null) return desiredX;
        return hit.point.x - dir * 0.4f;
    }

    IEnumerator RunOrDashTowardPlayerThenAct()
    {
        if (player == null || rb == null) yield break;
        if (_androidRushActivationPlaying) yield break;
        isPerformingPattern = true;
        _softAbortMovement = false;

        try
        {
            FacePlayer();
            float dist = Mathf.Abs(player.position.x - transform.position.x);
            bool doDash = dist >= preferDashDistance && _dashCooldownTimer <= 0f;
            bool doMegaJump = !doDash
                && dist >= preferJumpChaseDistance
                && Random.value < jumpChaseChanceWhenFar;

            if (doDash)
                yield return StartCoroutine(BossDashTowardPlayer());
            else if (doMegaJump)
                yield return StartCoroutine(JumpChaseToPlayer());
            else
                yield return StartCoroutine(BossRunTowardPlayer(2.1f));

            FacePlayer();
            // Keep attack lock through chase→attack handoff so BattleReadyIdle cannot flash.
            characterAnimator?.SetMoving(false);
            characterAnimator?.SetBubbleJumping(false);
            isAttacking = true;
            characterAnimator?.SetAttackActive(true);

            if (enablePlayableStyleTestCycle)
                yield return StartCoroutine(ChooseTestCycleAttackOrFallback());
            else
                yield return StartCoroutine(ChooseLegacyPatternAttack());
        }
        finally
        {
            // Always release chase/attack locks so an empty attack choice or aborted dash
            // cannot freeze her in dash pose until a lucky shield-break path clears flags.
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

    /// <summary>
    /// Called from TakeDamage to unstick run/dash loops without killing pattern coroutines.
    /// </summary>
    void SoftAbortMovementLocksFromHit()
    {
        _softAbortMovement = true;
        // Only clear hover if she is not mid exclusive air summon/special hover ownership;
        // stuck dash-in-place cases are ground chase loops, which do not need hover.
        if (_hoverLockActive && !isPerformingPattern)
            EndHoverLock();
    }

    void SetBossAnimatorSpeed(float speed)
    {
        if (anim == null) return;
        anim.speed = Mathf.Max(0.01f, speed);
    }

    void RestoreBossAnimatorSpeed()
    {
        if (anim == null) return;
        anim.speed = Mathf.Max(0.01f, _cachedAnimatorSpeed);
    }

    void PlayAirSafeAnim(string stateName)
    {
        // While airborne: only jump / dash / summon / attack — never idle/charge.
        isAttacking = true;
        characterAnimator?.SetMoving(false);
        characterAnimator?.SetBubbleJumping(false);
        characterAnimator?.SetAttackActive(true);
        characterAnimator?.SetGrounded(false);
        characterAnimator?.TryPlayStateByNameIfExists(stateName, 0f);
    }

    IEnumerator HoldAirPoseUntil(string stateName, System.Func<bool> done, float timeout = 2.5f)
    {
        float elapsed = 0f;
        float reassert = 0f;
        PlayAirSafeAnim(stateName);
        while (elapsed < timeout && (done == null || !done()))
        {
            reassert -= Time.deltaTime;
            if (reassert <= 0f)
            {
                PlayAirSafeAnim(stateName);
                reassert = 0.1f;
            }
            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    IEnumerator BossRunTowardPlayer(float seconds)
    {
        float t = 0f;
        characterAnimator?.SetMoving(true);
        characterAnimator?.TryPlayStateByNameIfExists(runAnimatorStateName, 0f);
        while (t < seconds && player != null && !_softAbortMovement)
        {
            FacePlayer();
            float dir = Mathf.Sign(player.position.x - transform.position.x);
            // Never flip into the wall every frame — that causes dash/run-in-place jitter.
            if (ProbeWallInDirection(dir))
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                break;
            }
            float speed = EffectiveRunSpeed;
            rb.linearVelocity = new Vector2(dir * speed, rb.linearVelocity.y);
            if (Mathf.Abs(player.position.x - transform.position.x) <= 1.8f)
                break;
            t += Time.deltaTime;
            yield return null;
        }
        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        characterAnimator?.SetMoving(false);
    }

    IEnumerator BossDashTowardPlayer()
    {
        _dashCooldownTimer = EffectiveDashCooldown;
        FacePlayer();
        float dir = player != null ? Mathf.Sign(player.position.x - transform.position.x) : Mathf.Sign(transform.localScale.x);
        if (Mathf.Abs(dir) < 0.01f)
            dir = transform.localScale.x >= 0f ? 1f : -1f;

        // Skip zero-travel "dash in place" when already blocked.
        if (ProbeWallInDirection(dir))
        {
            characterAnimator?.SetAttackActive(true);
            isAttacking = true;
            yield break;
        }

        BeginBossExclusiveAttackAnim(dashAnimatorStateName);
        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, dashDuration / Mathf.Max(1f, DecisionSpeedMul));
        float traveled = 0f;
        while (elapsed < dur && !_softAbortMovement)
        {
            if (ProbeWallInDirection(dir))
                break;
            float spd = EffectiveDashSpeed;
            float dt = Time.deltaTime;
            rb.linearVelocity = new Vector2(dir * spd, _hoverLockActive ? 0f : rb.linearVelocity.y);
            traveled += Mathf.Abs(spd * dt);
            elapsed += dt;
            yield return null;
        }
        if (rb != null)
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        // Leave IsAttacking on so the following attack starts without an idle flicker.
        // RunOrDash finally clears this if the next attack is a no-op.
        characterAnimator?.SetAttackActive(true);
        isAttacking = true;
    }

    void TryEnterAndroidRushPhase()
    {
        if (!androidRushIsPersistentPhase) return;
        if (_androidRushActive || _androidRushActivationPlaying) return;
        if (currentHealth > Mathf.CeilToInt(maxHealth * androidRushHealthFraction)) return;
        StartCoroutine(ActivateAndroidRushPhaseRoutine());
    }

    IEnumerator ActivateAndroidRushPhaseRoutine()
    {
        if (_androidRushActive || _androidRushActivationPlaying) yield break;
        _androidRushActivationPlaying = true;
        isAttacking = true;
        isPerformingPattern = true;

        // Same role as playable Core Burst activation pose.
        string activate = !string.IsNullOrEmpty(androidRushActivateStateName)
            ? androidRushActivateStateName
            : androidRushCastStateName;
        BeginBossExclusiveAttackAnim(activate);
        GrantInvincibility(hurtInvincibilityDuration + androidRushExtraInvincibility);
        yield return new WaitForSeconds(Mathf.Max(0.05f, androidRushActivateDuration));

        _androidRushActive = true;
        _attacksSinceAndroidRushSpecial = Mathf.Max(1, androidRushSpecialEveryNAttacks);
        Debug.Log("[BubbleBlumBoss] Android Rush phase ACTIVE (activation anim finished).");

        EndBossExclusiveAttackAnim();
        _androidRushActivationPlaying = false;
        isPerformingPattern = false;
    }

    bool ShouldDoAndroidRushSpecialNow()
    {
        if (!_androidRushActive) return false;
        return _attacksSinceAndroidRushSpecial >= Mathf.Max(1, androidRushSpecialEveryNAttacks);
    }

    void RegisterAttackForAndroidRushRotation()
    {
        if (_androidRushActive)
            _attacksSinceAndroidRushSpecial++;
    }

    /// <summary>1 on first special, then +1 each later use (2, 3, …).</summary>
    float SpecialPatternUseSpeedBonus => Mathf.Max(1f, _specialPatternUseCount);

    IEnumerator BossAndroidRushSpecialPattern()
    {
        _attacksSinceAndroidRushSpecial = 0;
        _specialPatternUseCount = Mathf.Max(0, _specialPatternUseCount) + 1;
        if (player == null || rb == null) yield break;

        GrantInvincibility(hurtInvincibilityDuration + androidRushExtraInvincibility);
        isAttacking = true;
        characterAnimator?.SetAttackActive(true);
        characterAnimator?.SetMoving(false);

        // Base air pattern speed (6x) grows +1 each time the special is used.
        float airMul = Mathf.Max(1f, specialAirPatternSpeedMultiplier) + (SpecialPatternUseSpeedBonus - 1f);
        SetBossAnimatorSpeed(airMul);

        // Shoot upward fast into hover (no slow jump arc).
        PlayAirSafeAnim(jumpAnimatorStateName);
        characterAnimator?.TriggerByName("BubbleJump");
        float hoverY = player.position.y + specialHoverLockYOffset;
        float riseSpeed = Mathf.Max(40f, specialRiseSpeed) * Mathf.Max(1f, airMul * 0.35f);
        float riseWait = 0f;
        float reassert = 0f;
        _skipPlayableFloorClamp = true;
        try
        {
            while (riseWait < 1.0f && transform.position.y < hoverY - 0.15f)
            {
                reassert -= Time.deltaTime;
                if (reassert <= 0f)
                {
                    PlayAirSafeAnim(jumpAnimatorStateName);
                    reassert = 0.08f;
                }
                Vector2 p = rb.position;
                p.y = Mathf.MoveTowards(p.y, hoverY, riseSpeed * Time.deltaTime);
                rb.MovePosition(p);
                rb.linearVelocity = new Vector2(0f, riseSpeed);
                riseWait += Time.deltaTime;
                yield return null;
            }
        }
        finally
        {
            _skipPlayableFloorClamp = false;
        }
        BeginHoverLockAt(hoverY);
        PlayAirSafeAnim(dashAnimatorStateName);

        yield return StartCoroutine(SpecialAirDashAndSummon(new Vector2(player.position.x, hoverY), airMul, spawnJaws: false));
        float leftX = ClampDashTargetX(player.position.x - specialSideOffset, transform.position.x);
        yield return StartCoroutine(SpecialAirDashAndSummon(new Vector2(leftX, hoverY), airMul, spawnJaws: false));
        float rightX = ClampDashTargetX(player.position.x + specialSideOffset, transform.position.x);
        yield return StartCoroutine(SpecialAirDashAndSummon(new Vector2(rightX, hoverY), airMul, spawnJaws: false));

        // Place jaws across the arena with >= specialJawMinSpacing between each.
        SpawnHeldJawsSpacedAcrossArena(hoverY);

        float face = Mathf.Sign(player.position.x - transform.position.x);
        if (Mathf.Abs(face) < 0.01f) face = 1f;
        float frontX = ClampDashTargetX(player.position.x + face * specialFrontOffset, transform.position.x);
        EndHoverLock();
        // Snap X at altitude, then hard slam-dive down (no slow float).
        PlayAirSafeAnim(dashAnimatorStateName);
        yield return StartCoroutine(DashToWorldPoint(new Vector2(frontX, transform.position.y), airMul));
        yield return StartCoroutine(SlamDiveToGround(aerialHammerDropSpeed));
        SnapBossToGroundSurface();

        // Consecutive hammers: 3×3 quick planted slams with fast 15-unit dashes between sets,
        // then a fast jump + triple Bubble Gum Barricade volley (no final hammer).
        yield return StartCoroutine(SpecialConsecutiveHammerFinale(face));

        _hitsTakenSinceHammer = 0;
        ReleaseAllRemainingHeldJaws();
        RestoreBossAnimatorSpeed();
        EndBossExclusiveAttackAnim();
    }

    IEnumerator SpecialConsecutiveHammerFinale(float fallbackFace)
    {
        float hammerAnimSpeed = Mathf.Max(1f, specialHammerAnimSpeed) + (SpecialPatternUseSpeedBonus - 1f);
        SetBossAnimatorSpeed(hammerAnimSpeed);
        int jaws = _heldJawbreakers.Count;
        int jawIndex = 0;
        int sets = Mathf.Max(1, specialHammerSets);
        int perSet = Mathf.Max(1, specialHammersPerSet);
        float hammerWait = Mathf.Max(0.05f, hammerSlamDuration / hammerAnimSpeed);
        float setDash = Mathf.Max(0.1f, specialHammerSetDashDistance);
        // 6x normal dash on first special, then +1 each later use (7x, 8x, …).
        float dashSpeedMul = Mathf.Max(1f, specialHammerSetDashSpeedMultiplier) + (SpecialPatternUseSpeedBonus - 1f);

        isAttacking = true;
        characterAnimator?.SetAttackActive(true);
        characterAnimator?.SetHammerSlamActive(true);

        for (int set = 0; set < sets; set++)
        {
            for (int h = 0; h < perSet; h++)
            {
                if (jawIndex < jaws)
                    ReleaseHeldJawAt(jawIndex++);

                FacePlayer();
                yield return StartCoroutine(SpecialQuickPlantedHammerSlam(hammerWait));

                float gap = Mathf.Max(0f, specialHammerInterval);
                if (gap > 0f && h < perSet - 1)
                    yield return new WaitForSeconds(gap);
            }

            // Dashes only between sets — no trailing dash after the last set.
            if (set >= sets - 1)
                break;

            FacePlayer();
            float stepDir = Mathf.Sign(player.position.x - transform.position.x);
            if (Mathf.Abs(stepDir) < 0.01f) stepDir = fallbackFace;
            yield return StartCoroutine(SpecialHammerDashToward(stepDir, setDash, dashSpeedMul));
        }

        yield return StartCoroutine(SpecialFinaleBarricadeVolley());
    }

    IEnumerator SpecialQuickPlantedHammerSlam(float hammerWait)
    {
        characterAnimator?.TryPlayStateByNameIfExists(hammerSlamStateName, 0f);
        characterAnimator?.SetHammerSlamActive(true);
        _hammerHitPlayerIds.Clear();
        _hammerKnockbackDistanceOverride = 0f;
        _hammerDamageActive = true;
        if (hammerSlamHitboxCollider != null)
            hammerSlamHitboxCollider.enabled = true;

        float elapsed = 0f;
        while (elapsed < hammerWait && !_softAbortMovement)
        {
            if (!isGrounded)
                SnapBossToGroundSurface();
            rb.linearVelocity = Vector2.zero;
            elapsed += Time.deltaTime;
            yield return null;
        }

        _hammerDamageActive = false;
        if (hammerSlamHitboxCollider != null)
            hammerSlamHitboxCollider.enabled = false;
        characterAnimator?.SetHammerSlamActive(false);
        characterAnimator?.SetAttackActive(true);
    }

    IEnumerator SpecialHammerDashToward(float dir, float distance, float speedMultiplier = 1f)
    {
        characterAnimator?.SetHammerSlamActive(false);
        PlayAirSafeAnim(dashAnimatorStateName);
        float dashSpeedStep = EffectiveDashSpeed * Mathf.Max(1f, speedMultiplier);
        float traveled = 0f;
        float dashTime = 0f;
        float dashTimeout = Mathf.Max(0.12f, distance / Mathf.Max(1f, dashSpeedStep) + 0.2f);
        float stepDir = Mathf.Abs(dir) > 0.01f ? Mathf.Sign(dir) : 1f;
        if (ProbeWallInDirection(stepDir))
            stepDir = -stepDir;

        while (traveled < distance && dashTime < dashTimeout && !_softAbortMovement)
        {
            // Keep steering toward the player so the 15-unit dash still tracks them.
            if (player != null)
            {
                float toward = Mathf.Sign(player.position.x - transform.position.x);
                if (Mathf.Abs(toward) > 0.01f)
                    stepDir = toward;
            }
            if (ProbeWallInDirection(stepDir))
                break;
            float dt = Time.deltaTime;
            float move = dashSpeedStep * dt;
            if (traveled + move > distance)
                move = distance - traveled;
            Vector2 p = rb.position;
            float desiredX = ClampDashTargetX(p.x + stepDir * move, p.x);
            float stepX = Mathf.Abs(desiredX - p.x);
            if (stepX <= 0.0005f)
                break;
            rb.MovePosition(new Vector2(desiredX, p.y));
            rb.linearVelocity = Vector2.zero;
            traveled += stepX;
            dashTime += dt;
            if (!isGrounded)
                SnapBossToGroundSurface();
            yield return null;
        }

        characterAnimator?.SetAttackActive(true);
    }

    /// <summary>
    /// After the 3×3 hammers: jump up 10 fast, fire 3 Bubble Gum Barricades
    /// (straight, 45° down, 75° down), then drop back to the ground.
    /// </summary>
    IEnumerator SpecialFinaleBarricadeVolley()
    {
        if (rb == null) yield break;

        characterAnimator?.SetHammerSlamActive(false);
        FacePlayer();

        float height = Mathf.Max(1f, specialFinaleBarricadeJumpHeight);
        float startY = rb.position.y;
        float apexY = startY + height;
        float riseSpeed = Mathf.Max(60f, specialFinaleBarricadeRiseSpeed)
            * (1f + 0.2f * (SpecialPatternUseSpeedBonus - 1f));

        PlayAirSafeAnim(jumpAnimatorStateName);
        characterAnimator?.TriggerByName("BubbleJump");
        characterAnimator?.SetBubbleJumping(true);
        characterAnimator?.SetGrounded(false);
        isJumping = true;

        _skipPlayableFloorClamp = true;
        try
        {
            float riseTime = 0f;
            float riseTimeout = Mathf.Max(0.2f, height / Mathf.Max(1f, riseSpeed) + 0.2f);
            while (riseTime < riseTimeout && !_softAbortMovement)
            {
                riseTime += Time.deltaTime;
                Vector2 p = rb.position;
                float nextY = Mathf.Min(apexY, p.y + riseSpeed * Time.deltaTime);
                rb.MovePosition(new Vector2(p.x, nextY));
                rb.linearVelocity = new Vector2(0f, riseSpeed);
                PlayAirSafeAnim(jumpAnimatorStateName);
                characterAnimator?.SetBubbleJumping(true);
                characterAnimator?.SetGrounded(false);
                if (nextY >= apexY - 0.02f)
                    break;
                yield return null;
            }

            FacePlayer();
            FireSpecialFinaleBarricadeVolley();

            float hang = Mathf.Max(0f, specialFinaleBarricadeHang);
            float hung = 0f;
            while (hung < hang && !_softAbortMovement)
            {
                rb.linearVelocity = Vector2.zero;
                PlayAirSafeAnim(bubbleGumBarricadeAttackStateName);
                hung += Time.deltaTime;
                yield return null;
            }

            // Drop back down quickly so the pattern can end cleanly.
            float dropSpeed = Mathf.Max(EffectiveDashSpeed * 2f, 50f)
                * (1f + 0.2f * (SpecialPatternUseSpeedBonus - 1f));
            float dropTime = 0f;
            while (dropTime < 1.2f && !isGrounded && !_softAbortMovement)
            {
                Vector2 p = rb.position;
                p.y -= dropSpeed * Time.deltaTime;
                rb.MovePosition(p);
                rb.linearVelocity = new Vector2(0f, -dropSpeed);
                PlayAirSafeAnim(jumpAnimatorStateName);
                dropTime += Time.deltaTime;
                yield return null;
            }

            SnapBossToGroundSurface();
        }
        finally
        {
            _skipPlayableFloorClamp = false;
        }

        rb.linearVelocity = Vector2.zero;
        characterAnimator?.SetBubbleJumping(false);
        isJumping = false;
        characterAnimator?.SetGrounded(true);
        characterAnimator?.SetAttackActive(true);
        RestoreBossAnimatorSpeed();
    }

    void FireSpecialFinaleBarricadeVolley()
    {
        if (bubbleGumBarricadePrefab == null)
        {
            Debug.LogWarning("[BubbleBlumBoss] Finale barricade volley skipped: prefab missing.");
            return;
        }

        Vector3 spawn = projectileFirePoint != null
            ? projectileFirePoint.position
            : transform.position + Vector3.up * 0.5f;

        FacePlayer();
        float face = Mathf.Sign(player != null ? (player.position.x - transform.position.x) : transform.localScale.x);
        if (Mathf.Abs(face) < 0.01f)
            face = Mathf.Sign(transform.localScale.x);
        if (Mathf.Abs(face) < 0.01f)
            face = 1f;

        string pose = !string.IsNullOrEmpty(bubbleGumBarricadeAttackStateName)
            ? bubbleGumBarricadeAttackStateName
            : "Boss Bubble Blum FireingBubbleShot";
        BeginBossExclusiveAttackAnim(pose);
        characterAnimator?.TriggerByName("BubbleShot");

        // Straight forward, 45° downward, 75° downward (relative to facing).
        float[] downAngles = { 0f, 45f, 75f };
        for (int i = 0; i < downAngles.Length; i++)
        {
            float rad = downAngles[i] * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(face * Mathf.Cos(rad), -Mathf.Sin(rad));
            if (dir.sqrMagnitude < 0.0001f)
                dir = new Vector2(face, 0f);
            else
                dir.Normalize();

            Projectile proj = Instantiate(bubbleGumBarricadePrefab, spawn, Quaternion.identity);
            proj.isPlayerProjectile = false;
            proj.owner = transform;
            proj.IgnoreCollisionsWithOwner();
            proj.travelType = Projectile.ProjectileTravelType.BubbleGumBarricade;
            proj.Initialize(dir, 0, proj.speed);
        }

        Debug.Log("[BubbleBlumBoss] Finale Bubble Gum Barricade volley fired (0° / 45° / 75°).");
    }

    IEnumerator SpecialAirDashAndSummon(Vector2 target, float speedMul, bool spawnJaws = true)
    {
        PlayAirSafeAnim(dashAnimatorStateName);
        yield return StartCoroutine(DashToWorldPoint(target, speedMul));
        PlayAirSafeAnim(jawBreakerSummonStateName);
        if (spawnJaws)
            SpawnHeldJawPairAt(transform.position + Vector3.up * 0.2f);
        // Hold summon/dash pose briefly so the clip cannot drop into idle mid-air.
        float hold = 0.05f / Mathf.Max(1f, speedMul);
        float t = 0f;
        while (t < hold)
        {
            PlayAirSafeAnim(jawBreakerSummonStateName);
            t += Time.deltaTime;
            yield return null;
        }
        PlayAirSafeAnim(dashAnimatorStateName);
    }

    void SpawnHeldJawPairAt(Vector3 worldPos)
    {
        Projectile prefab = bossJawbreakerHoldPrefab != null ? bossJawbreakerHoldPrefab : jawBreakerSummonProjectilePrefab;
        if (prefab == null)
        {
            Debug.LogWarning("[BubbleBlumBoss] Boss jawbreaker hold prefab missing.");
            return;
        }
        SpawnHeldJaw(prefab, worldPos + Vector3.left * 0.35f);
        SpawnHeldJaw(prefab, worldPos + Vector3.right * 0.35f);
    }

    bool TryGetArenaXRange(out float minX, out float maxX)
    {
        minX = maxX = 0f;
        if (CameraFollow.Instance != null && CameraFollow.Instance.TryGetPlayableBounds(out Bounds playable))
        {
            minX = playable.min.x;
            maxX = playable.max.x;
            return maxX > minX + 0.01f;
        }

        SceneEdge.GetCameraLimits(
            out _, out _, out _, out _,
            out bool hasLeft, out float leftX,
            out bool hasRight, out float rightX);
        if (hasLeft && hasRight && rightX > leftX + 0.01f)
        {
            minX = leftX;
            maxX = rightX;
            return true;
        }
        return false;
    }

    void SpawnHeldJawsSpacedAcrossArena(float worldY)
    {
        Projectile prefab = bossJawbreakerHoldPrefab != null ? bossJawbreakerHoldPrefab : jawBreakerSummonProjectilePrefab;
        if (prefab == null)
        {
            Debug.LogWarning("[BubbleBlumBoss] Boss jawbreaker hold prefab missing.");
            return;
        }

        float minGap = Mathf.Max(0.1f, specialJawMinSpacing);
        int desired = Mathf.Max(1, specialJawCount);
        float minX;
        float maxX;
        if (!TryGetArenaXRange(out minX, out maxX))
        {
            // Fallback: local pair if arena bounds are unavailable.
            SpawnHeldJawPairAt(new Vector3(transform.position.x, worldY, 0f));
            return;
        }

        // Keep a little inset so jaws are not clipped into the side edges/walls.
        float inset = 0.75f;
        minX += inset;
        maxX -= inset;
        float width = maxX - minX;
        if (width < 0.1f)
        {
            SpawnHeldJaw(prefab, new Vector3((minX + maxX) * 0.5f, worldY, 0f));
            return;
        }

        int n = desired;
        while (n > 1 && (width / (n - 1f)) < minGap)
            n--;
        n = Mathf.Max(1, n);

        for (int i = 0; i < n; i++)
        {
            float t = n == 1 ? 0.5f : i / (float)(n - 1);
            float x = Mathf.Lerp(minX, maxX, t);
            SpawnHeldJaw(prefab, new Vector3(x, worldY, 0f));
        }
    }

    void SpawnHeldJaw(Projectile prefab, Vector3 worldPos)
    {
        Projectile p = Instantiate(prefab, worldPos, Quaternion.identity);
        p.isPlayerProjectile = false;
        p.owner = transform;
        p.IgnoreCollisionsWithOwner();
        p.HoldInAir(true);
        _heldJawbreakers.Add(p);
    }

    /// <summary>
    /// Raycast to Ground and plant the boss so hammer slams cannot end floating above the floor.
    /// </summary>
    bool SnapBossToGroundSurface()
    {
        if (rb == null) return false;
        Collider2D body = GetComponent<Collider2D>();
        float feetOffset = 0.05f;
        if (body != null)
            feetOffset = Mathf.Max(0.05f, body.bounds.extents.y);

        Vector2 origin = rb.position + Vector2.up * 0.2f;
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, 40f, groundLayer);
        if (hit.collider == null)
            return false;

        float targetY = hit.point.y + feetOffset;
        Vector2 p = rb.position;
        p.y = targetY;
        rb.position = p;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
        isGrounded = true;
        return true;
    }

    IEnumerator SlamDiveToGround(float dropSpeed)
    {
        if (rb == null) yield break;
        float spd = Mathf.Max(40f, Mathf.Abs(dropSpeed));
        BeginBossExclusiveAttackAnim(hammerSlamStateName);
        characterAnimator?.SetHammerSlamActive(true);
        _hammerHitPlayerIds.Clear();
        _hammerDamageActive = true;
        if (hammerSlamHitboxCollider != null)
            hammerSlamHitboxCollider.enabled = true;

        _skipPlayableFloorClamp = true;
        try
        {
            float dropTime = 0f;
            while (dropTime < 1.15f && !isGrounded)
            {
                PlayAirSafeAnim(hammerSlamStateName);
                characterAnimator?.SetHammerSlamActive(true);
                Vector2 p = rb.position;
                p.y -= spd * Time.deltaTime;
                rb.MovePosition(p);
                rb.linearVelocity = new Vector2(0f, -spd);
                dropTime += Time.deltaTime;
                yield return null;
            }

            SnapBossToGroundSurface();
        }
        finally
        {
            _skipPlayableFloorClamp = false;
        }
        rb.linearVelocity = Vector2.zero;
        // Keep slam active briefly on impact for emphasis; caller may continue consecutive hammers.
        yield return new WaitForSeconds(0.04f);
        _hammerDamageActive = false;
        if (hammerSlamHitboxCollider != null)
            hammerSlamHitboxCollider.enabled = false;
        characterAnimator?.SetHammerSlamActive(true);
        characterAnimator?.SetAttackActive(true);
        isAttacking = true;
    }

    void ReleaseHeldJawAt(int index)
    {
        if (index < 0 || index >= _heldJawbreakers.Count) return;
        Projectile p = _heldJawbreakers[index];
        if (p == null) return;
        p.ReleaseFastDrop(95f);
    }

    void ReleaseAllRemainingHeldJaws()
    {
        for (int i = 0; i < _heldJawbreakers.Count; i++)
        {
            Projectile p = _heldJawbreakers[i];
            if (p != null && p.IsHeldInAir)
                p.ReleaseFastDrop(95f);
        }
        _heldJawbreakers.Clear();
    }

    IEnumerator DashToWorldPoint(Vector2 target, float speedMul = 1f)
    {
        if (rb == null) yield break;
        target.x = ClampDashTargetX(target.x, rb.position.x);
        float timeout = 1.25f / Mathf.Max(1f, speedMul);
        float start = Time.time;
        float moveSpeed = specialDashSpeed * Mathf.Max(1f, speedMul);
        float reassert = 0f;
        int stalledFrames = 0;
        while ((Time.time - start) < timeout && !_softAbortMovement)
        {
            reassert -= Time.deltaTime;
            if (reassert <= 0f)
            {
                // Keep dash pose alive for the whole travel so exit-time can't dump into idle mid-air.
                PlayAirSafeAnim(dashAnimatorStateName);
                reassert = 0.12f;
            }
            Vector2 pos = rb.position;
            Vector2 delta = target - pos;
            if (delta.magnitude <= 0.15f) break;
            float dirX = Mathf.Sign(delta.x);
            if (Mathf.Abs(delta.x) > 0.05f && ProbeWallInDirection(dirX))
            {
                // Cut short if a wall platform blocks the path (do not flip/oscillate).
                break;
            }
            Vector2 step = Vector2.MoveTowards(pos, target, moveSpeed * Time.deltaTime);
            if (_hoverLockActive)
                step.y = _hoverLockY;
            if ((step - pos).sqrMagnitude <= 0.000001f)
            {
                stalledFrames++;
                if (stalledFrames >= 3)
                    break;
            }
            else
            {
                stalledFrames = 0;
            }
            rb.MovePosition(step);
            rb.linearVelocity = Vector2.zero;
            yield return null;
        }
    }

    float NonSpecialJumpGravity()
    {
        float g = Mathf.Abs(Physics2D.gravity.y) * Mathf.Max(0.01f, rb != null ? rb.gravityScale : 1f);
        if (g < 0.1f) g = 20f;
        return g * Mathf.Max(1f, nonSpecialJumpGravityMul);
    }

    /// <summary>
    /// Extra gravity during non-special jump arcs so rise/fall feel less floaty.
    /// </summary>
    void ApplyNonSpecialJumpArcGravity()
    {
        if (rb == null) return;
        float mul = Mathf.Max(1f, nonSpecialJumpGravityMul);
        if (mul <= 1.001f) return;
        rb.linearVelocity += Vector2.up * Physics2D.gravity.y * (mul - 1f) * Time.deltaTime;
    }

    /// <summary>
    /// Non-special summons require the boss to be within summonMaxHorizontalDistance of the player.
    /// If too far after landing the decision, chase until in range, then jump+summon immediately.
    /// </summary>
    IEnumerator EnsureSummonHorizontalSpacing()
    {
        if (player == null || rb == null) yield break;

        float maxDist = Mathf.Max(0.5f, summonMaxHorizontalDistance);
        if (Mathf.Abs(player.position.x - transform.position.x) <= maxDist)
            yield break;

        float timeout = 4.5f;
        float t = 0f;
        characterAnimator?.SetMoving(true);
        characterAnimator?.SetBubbleJumping(false);
        characterAnimator?.TryPlayStateByNameIfExists(runAnimatorStateName, 0f);

        while (player != null && t < timeout && !_softAbortMovement)
        {
            float dx = player.position.x - transform.position.x;
            float abs = Mathf.Abs(dx);
            if (abs <= maxDist)
                break;

            // Too far: chase toward the player until within summon range.
            float dir = abs > 0.01f ? Mathf.Sign(dx) : (transform.localScale.x >= 0f ? 1f : -1f);
            if (ProbeWallInDirection(dir))
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                FacePlayer();
                t += Time.deltaTime;
                yield return null;
                continue;
            }

            FacePlayer();
            rb.linearVelocity = new Vector2(dir * EffectiveRunSpeed, rb.linearVelocity.y);
            t += Time.deltaTime;
            yield return null;
        }

        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        characterAnimator?.SetMoving(false);
        FacePlayer();
    }

    IEnumerator JumpHoverThenSummon(System.Func<IEnumerator> summonBody, string summonStateName)
    {
        if (rb == null)
        {
            yield return StartCoroutine(summonBody());
            yield break;
        }

        // Gate: chase/reposition until player is far enough, then jump+summon immediately.
        yield return StartCoroutine(EnsureSummonHorizontalSpacing());

        string summonPose = !string.IsNullOrEmpty(summonStateName) ? summonStateName : jawBreakerSummonStateName;
        float jumpHeight = Mathf.Max(7f, summonHoverHeight);
        // Use boosted gravity so the same height is reached in less air time.
        float gSnap = NonSpecialJumpGravity();
        float launchVy = Mathf.Sqrt(2f * gSnap * jumpHeight);

        PlayAirSafeAnim(jumpAnimatorStateName);
        characterAnimator?.TriggerByName("BubbleJump");
        characterAnimator?.SetBubbleJumping(true);
        characterAnimator?.SetGrounded(false);
        isJumping = true;

        float startY = transform.position.y;
        float targetY = startY + jumpHeight;
        rb.linearVelocity = new Vector2(0f, launchVy);

        float maxRiseTime = Mathf.Max(0.85f, (launchVy / gSnap) + 0.2f);
        float wait = 0f;
        float reassert = 0f;
        while (wait < maxRiseTime && transform.position.y < targetY - 0.15f)
        {
            ApplyNonSpecialJumpArcGravity();
            // Keep upward intent if something dampens the launch.
            if (rb.linearVelocity.y < launchVy * 0.35f && transform.position.y < startY + jumpHeight * 0.85f)
                rb.linearVelocity = new Vector2(0f, Mathf.Max(rb.linearVelocity.y, launchVy * 0.65f));

            reassert -= Time.deltaTime;
            if (reassert <= 0f)
            {
                PlayAirSafeAnim(jumpAnimatorStateName);
                reassert = 0.1f;
            }
            wait += Time.deltaTime;
            yield return null;
        }
        BeginHoverLockAt(Mathf.Max(transform.position.y, targetY));

        // Clear jump flags so Any State jump transitions cannot steal the summon sprite.
        characterAnimator?.ClearJumpStateForActionCancel();
        characterAnimator?.SetBubbleJumping(false);
        isJumping = false;
        BeginBossExclusiveAttackAnim(summonPose);
        PlayAirSafeAnim(summonPose);
        yield return StartCoroutine(summonBody());

        float hold = Mathf.Max(0.05f, summonHoldDuration);
        float held = 0f;
        float poseTick = 0f;
        while (held < hold)
        {
            poseTick -= Time.deltaTime;
            if (poseTick <= 0f)
            {
                PlayAirSafeAnim(summonPose);
                poseTick = 0.08f;
            }
            held += Time.deltaTime;
            yield return null;
        }

        // Drop any jaws held above the player from this non-special summon.
        ReleaseAllRemainingHeldJaws();
        EndHoverLock();

        // Hold fall pose while descending so idle/jump never plays in air after summon.
        yield return StartCoroutine(HoldAirPoseUntil(fallAnimatorStateName, () => isGrounded, 2.5f));
        EndBossExclusiveAttackAnim();
    }

    IEnumerator AerialHammerSlamPrefer()
    {
        if (Random.value > aerialHammerChance || rb == null)
        {
            yield return StartCoroutine(BossHammerSlamAttack());
            yield break;
        }

        PlayAirSafeAnim(jumpAnimatorStateName);
        characterAnimator?.TriggerByName("BubbleJump");
        float targetY = (player != null ? player.position.y : transform.position.y) + aerialHammerHoverHeight;
        float snap = Mathf.Sqrt(Mathf.Max(1f, nonSpecialJumpGravityMul));
        rb.linearVelocity = new Vector2(0f, EffectiveJumpForce * 1.15f * snap);
        float wait = 0f;
        float reassert = 0f;
        float maxRise = Mathf.Max(0.55f, 0.9f / Mathf.Max(1f, nonSpecialJumpGravityMul));
        while (wait < maxRise && transform.position.y < targetY - 0.2f)
        {
            ApplyNonSpecialJumpArcGravity();
            reassert -= Time.deltaTime;
            if (reassert <= 0f)
            {
                PlayAirSafeAnim(jumpAnimatorStateName);
                reassert = 0.1f;
            }
            wait += Time.deltaTime;
            yield return null;
        }

        yield return StartCoroutine(SlamDiveToGround(aerialHammerDropSpeed));
        yield return new WaitForSeconds(Mathf.Max(0.05f, hammerSlamDuration * 0.45f));
        _hitsTakenSinceHammer = 0;
        EndBossExclusiveAttackAnim();
    }

    void TryActivatePlayableStyleBubbleShieldFromHits()
    {
        int hitsNeeded = IsLatePhase
            ? Mathf.Max(1, latePhaseBubbleShieldEveryHits)
            : Mathf.Max(1, bubbleShieldEveryHitsTaken);
        if (_hitsSincePlayableShield < hitsNeeded)
            return;
        _hitsSincePlayableShield = 0;
        if (_playableShieldActive) return;
        _playableShieldActive = true;
        isBubbleShieldActive = true;
        characterAnimator?.SetBubbleShieldActive(true);
        characterAnimator?.TriggerByName("ActivateBubbleShield");
        Debug.Log($"[BubbleBlumBoss] Bubble shield activated after {hitsNeeded} hits (latePhase={IsLatePhase}).");
    }

    public void NotifyPlayableStyleShieldBroken()
    {
        _playableShieldActive = false;
        // Keep slam-pattern shield flag semantics separate when not in slam.
        if (!isPerformingPattern)
            isBubbleShieldActive = false;
        characterAnimator?.SetBubbleShieldActive(false);
        characterAnimator?.TriggerByName("BubbleShieldPop");
    }
}
