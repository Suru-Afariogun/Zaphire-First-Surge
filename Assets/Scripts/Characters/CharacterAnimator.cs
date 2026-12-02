using UnityEngine;

/// <summary>
/// Thin wrapper around Animator so the rest of the code can stay clean.
/// All combat / movement animation triggers live here.
/// Uses bools (IsInAir, IsAttacking) so the Animator can cleanly transition back to Idle
/// instead of getting stuck in Jump or Attack states.
///
/// ANIMATOR SETUP (in the Animator window):
/// - Parameters: IsMoving (bool), IsGrounded (bool), IsInAir (bool), IsAttacking (bool), IsDashing (bool), IsSprinting (bool),
///   IsChargingHealingCore (bool), HealingCoreChargeProgress (float),
///   IsChargingPowerCore (bool), PowerCoreChargeProgress (float),
///   Jump (trigger), LightAttackGround/Air, HeavyAttackGround/Air, HealingCoreActivated (trigger),
///   PowerCoreActivated (trigger), CoreBurst (trigger), Dash (trigger), etc.
/// - Run -&gt; Idle: condition IsMoving == false, Transition Duration 0, uncheck Exit Time.
/// - Jump -&gt; Idle: condition IsInAir == false, Transition Duration 0, uncheck Exit Time.
/// - Any Attack state -&gt; Idle: condition IsAttacking == false, Transition Duration 0, uncheck Exit Time.
/// </summary>
public class CharacterAnimator : MonoBehaviour
{
    [Header("References")]
    public Animator anim;

    // Track grounded state so attack methods can choose the right animation
    private bool isGrounded = false;

    /// <summary>
    /// Reads animator parameters without throwing during teardown (OnDestroy / scene unload),
    /// when <see cref="Animator.GetParameter"/> can IndexOutOfRange even if parameterCount looks valid.
    /// </summary>
    static bool TryGetParameters(Animator a, out AnimatorControllerParameter[] parameters)
    {
        parameters = null;
        if (a == null || a.runtimeAnimatorController == null)
            return false;
        try
        {
            parameters = a.parameters;
            return parameters != null;
        }
        catch (System.Exception)
        {
            return false;
        }
    }

    /// <summary>Only set a bool if the Animator has that parameter (avoids errors when boss uses a different controller).</summary>
    static bool SetBoolSafe(Animator a, string name, bool value)
    {
        if (!TryGetParameters(a, out var parameters)) return false;
        for (int i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            if (p.name == name && p.type == AnimatorControllerParameterType.Bool)
            {
                a.SetBool(name, value);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Tells the animator whether the character is running horizontally.
    /// Animator: Idle and Run use bool "IsMoving". Use transition conditions only (no Exit Time),
    /// and transition duration 0, so stopping input immediately returns to Idle.
    /// </summary>
    public void SetMoving(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsMoving", value);
    }

    /// <summary>
    /// Updates grounded state for jump/fall and clears IsInAir when we land so Jump state can exit.
    /// Also used internally to choose ground vs air attack animations.
    /// </summary>
    public void SetGrounded(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsGrounded", value);
        isGrounded = value;
        if (value)
            SetBoolSafe(anim, "IsInAir", false);
        else
            // Any State air-attack transitions (e.g. LightAttackAir) often require IsInAir; walking off a ledge
            // never fired Jump, so IsInAir would stay false unless we sync it here.
            SetBoolSafe(anim, "IsInAir", true);
    }

    /// <summary>
    /// Triggers the jump animation and sets IsInAir so we can exit Jump when we land.
    /// Animator: add transition Jump -> Idle when IsInAir == false (no Exit Time).
    /// </summary>
    public void TriggerJump()
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsInAir", true);
        SetTriggerSafe(anim, "Jump");
    }

    /// <summary>
    /// Clears jump trigger/state so other actions can immediately interrupt jump animations
    /// (used by Bubble Blum right after bonus air jump follow-up windows).
    /// </summary>
    public void ClearJumpStateForActionCancel()
    {
        if (anim == null) return;
        ResetTriggerSafe(anim, "Jump");
        SetBoolSafe(anim, "IsBubbleJumping", false);
        SetBoolSafe(anim, "IsInAir", true);
    }

    /// <summary>
    /// Triggers the dash animation. Animator should have a trigger parameter named \"Dash\"
    /// and a transition from Any State (or appropriate state) to Dash when this trigger is set.
    /// Also sets IsDashing so the Animator can stay in Dash state until the dash finishes.
    /// </summary>
    static bool SetTriggerSafe(Animator a, string name)
    {
        if (!TryGetParameters(a, out var parameters)) return false;
        for (int i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            if (p.name == name && p.type == AnimatorControllerParameterType.Trigger)
            {
                a.SetTrigger(name);
                return true;
            }
        }
        return false;
    }

    static bool ResetTriggerSafe(Animator a, string name)
    {
        if (!TryGetParameters(a, out var parameters)) return false;
        for (int i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            if (p.name == name && p.type == AnimatorControllerParameterType.Trigger)
            {
                a.ResetTrigger(name);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Fire a trigger by name. Used by bosses (e.g. Bubble Blum) for custom animation triggers
    /// like BubbleShotCharge, BubbleShieldSlam, etc. No-op if the Animator has no parameter with that name.
    /// </summary>
    public void TriggerByName(string triggerName)
    {
        if (anim == null)
        {
            Debug.LogWarning($"[CharacterAnimator] TriggerByName(\"{triggerName}\"): Animator is null.");
            return;
        }
        bool found = false;
        if (TryGetParameters(anim, out var parameters))
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                if (p.type != AnimatorControllerParameterType.Trigger) continue;
                if (!string.Equals(p.name, triggerName, System.StringComparison.OrdinalIgnoreCase)) continue;
                anim.SetTrigger(p.name);
                found = true;
                break;
            }
        }
        if (found)
            Debug.Log($"[CharacterAnimator] Trigger set: \"{triggerName}\" (case-insensitive match supported)");
        else
            Debug.LogWarning($"[CharacterAnimator] TriggerByName(\"{triggerName}\"): No Trigger parameter with this name on Animator. Add \"{triggerName}\" (Trigger) to the Animator.");
    }

    public void TriggerDash()
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsDashing", true);
        SetTriggerSafe(anim, "Dash");
    }

    /// <summary>
    /// Triggers dash with explicit charged-vs-regular intent.
    /// - If charged and a "ChargedDash" trigger exists, that trigger is used.
    /// - Otherwise, falls back to "Dash" and relies on IsCharged bool conditions.
    /// </summary>
    public void TriggerDashVariant(bool charged)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsDashing", true);
        SetBoolSafe(anim, "IsCharged", charged);

        // Clear both triggers first so we don't accidentally reuse stale trigger state.
        ResetTriggerSafe(anim, "Dash");
        ResetTriggerSafe(anim, "ChargedDash");

        if (charged && SetTriggerSafe(anim, "ChargedDash"))
            return;

        SetTriggerSafe(anim, "Dash");
    }

    /// <summary>
    /// Sets the IsDashing bool. PlayerController calls this when the dash starts and ends so
    /// the Animator can hold Dash state while dashing and exit cleanly when finished.
    /// </summary>
    public void SetDashing(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsDashing", value);
    }

    /// <summary>
    /// Sets the IsSprinting bool. Use this for a separate sprint animation when the player
    /// is holding movement + dash together (faster running animation).
    /// </summary>
    public void SetSprinting(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsSprinting", value);
    }

    /// <summary>
    /// Sets IsCharged (used by charged-dash animation variants).
    /// </summary>
    public void SetCharged(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsCharged", value);
    }

    /// <summary>
    /// Sets IsBubbled (Bubble Blum empowered state). Safe no-op if parameter does not exist.
    /// </summary>
    public void SetBubbled(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsBubbled", value);
    }

    /// <summary>
    /// Sets the IsDucking bool. PlayerController calls this when crouch/duck input is pressed or released.
    /// </summary>
    public void SetDucking(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsDucking", value);
    }

    /// <summary>
    /// Sets IsFalling (airborne and moving downward). Safe no-op if the Animator has no such parameter.
    /// </summary>
    public void SetFalling(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsFalling", value);
    }

    /// <summary>
    /// Sets IsSliding (grounded slide). Safe no-op if the Animator has no such parameter.
    /// </summary>
    public void SetSliding(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsSliding", value);
    }

    /// <summary>
    /// Sets IsWallCling (Mega Man X-style wall cling). Safe no-op if missing.
    /// </summary>
    public void SetWallCling(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsWallCling", value);
    }

    /// <summary>
    /// Sets IsWeakened (post Core Burst fatigue pose). Safe no-op if missing.
    /// </summary>
    public void SetWeakened(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsWeakened", value);
    }

    /// <summary>
    /// Sets IsHurtStunned so hurt animation/state can persist for the full stun duration.
    /// </summary>
    public void SetHurtStunned(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsHurtStunned", value);
    }

    /// <summary>
    /// Force-plays an animator state if it exists (useful when transition conditions block triggers).
    /// Returns true if a matching state was found and played.
    /// </summary>
    public bool TryPlayStateByNameIfExists(string stateName, float normalizedTime = 0f)
    {
        if (anim == null || string.IsNullOrEmpty(stateName)) return false;

        // Try exact name first (e.g. "Base Layer.State"), then base-layer shorthand ("State").
        int hashExact = Animator.StringToHash(stateName);
        if (anim.HasState(0, hashExact))
        {
            anim.Play(hashExact, 0, normalizedTime);
            return true;
        }

        string baseLayerName = $"Base Layer.{stateName}";
        int hashBaseLayer = Animator.StringToHash(baseLayerName);
        if (anim.HasState(0, hashBaseLayer))
        {
            anim.Play(hashBaseLayer, 0, normalizedTime);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Call when an attack/ability finishes so the Animator can leave Attack state.
    /// PlayerController calls this from EndAttack(). Animator: add transition Attack -> Idle when IsAttacking == false.
    /// </summary>
    public void SetAttackActive(bool value)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsAttacking", value);
    }

    // -----------------------------
    // ATTACK / ABILITY TRIGGERS
    // -----------------------------

    /// <summary>
    /// Light attack - uses ground or air animation and sets IsAttacking so we can exit when EndAttack runs.
    /// </summary>
    public void TriggerLightAttack()
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsAttacking", true);
        if (isGrounded)
            SetTriggerSafe(anim, "LightAttackGround");
        else
            SetTriggerSafe(anim, "LightAttackAir");
    }

    /// <summary>
    /// Re-triggers light attack so a new swing can start mid-chain.
    /// If useAirVariant is true, force LightAttackAir even if grounded state still reads true.
    /// If false, force grounded light flags so stale IsInAir cannot steal Jump Shoot.
    /// </summary>
    public void RestartLightAttack(bool useAirVariant = false)
    {
        if (anim == null) return;
        anim.ResetTrigger("LightAttackGround");
        anim.ResetTrigger("LightAttackAir");
        SetBoolSafe(anim, "IsAttacking", true);
        if (useAirVariant)
        {
            // Bubble Blum controller Any State -> air light requires !IsGrounded + IsInAir + trigger.
            SetBoolSafe(anim, "IsGrounded", false);
            SetBoolSafe(anim, "IsInAir", true);
            isGrounded = false;
            SetTriggerSafe(anim, "LightAttackAir");
        }
        else
        {
            SetBoolSafe(anim, "IsGrounded", true);
            SetBoolSafe(anim, "IsInAir", false);
            isGrounded = true;
            SetTriggerSafe(anim, "LightAttackGround");
        }

        // Consume trigger immediately so input timing doesn't delay state change.
        anim.Update(0f);
    }

    /// <summary>
    /// Heavy attack - uses ground or air animation and sets IsAttacking so we can exit when EndAttack runs.
    /// </summary>
    public void TriggerHeavyAttack()
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsAttacking", true);
        if (isGrounded)
            SetTriggerSafe(anim, "HeavyAttackGround");
        else
            SetTriggerSafe(anim, "HeavyAttackAir");
    }

    /// <summary>
    /// Re-triggers heavy attack for rapid same-button presses.
    /// Mirrors light: sync grounded/air flags before the trigger so Volt Bang cannot miss its Any State edge.
    /// </summary>
    public void RestartHeavyAttack(bool useAirVariant = false)
    {
        if (anim == null) return;
        anim.ResetTrigger("HeavyAttackGround");
        anim.ResetTrigger("HeavyAttackAir");
        SetBoolSafe(anim, "IsAttacking", true);
        if (useAirVariant)
        {
            SetBoolSafe(anim, "IsGrounded", false);
            SetBoolSafe(anim, "IsInAir", true);
            isGrounded = false;
            SetTriggerSafe(anim, "HeavyAttackAir");
        }
        else
        {
            SetBoolSafe(anim, "IsGrounded", true);
            SetBoolSafe(anim, "IsInAir", false);
            isGrounded = true;
            SetTriggerSafe(anim, "HeavyAttackGround");
        }

        anim.Update(0f);
    }

    // -----------------------------
    // SUPPORT ABILITIES (Single animation, works in air and on ground)
    // -----------------------------

    /// <summary>
    /// HealingCore ability - sets IsAttacking so we can exit when EndAttack runs.
    /// </summary>
    public void TriggerHealingCore()
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsAttacking", true);
        SetTriggerSafe(anim, "HealingCoreActivated");
    }

    /// <summary>
    /// PowerCore ability - sets IsAttacking so we can exit when EndAttack runs.
    /// </summary>
    public void TriggerPowerCore()
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsAttacking", true);
        SetTriggerSafe(anim, "PowerCoreActivated");
    }

    /// <summary>
    /// Core Burst ability - sets IsAttacking so we can exit when EndAttack runs.
    /// </summary>
    public void TriggerCoreBurst()
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsAttacking", true);
        SetTriggerSafe(anim, "CoreBurst");
    }

    // -----------------------------
    // CORE ABILITY CHARGING PARAMETERS
    // -----------------------------

    /// <summary>
    /// Sets the HealingCore charging state and progress.
    /// Call this every frame while charging to update the animator.
    /// </summary>
    /// <param name="isCharging">Whether currently charging HealingCore</param>
    /// <param name="chargeProgress">Charge progress from 0.0 to 1.0</param>
    public void SetHealingCoreCharging(bool isCharging, float chargeProgress = 0f)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsChargingHealingCore", isCharging);
        SetFloatSafe(anim, "HealingCoreChargeProgress", Mathf.Clamp01(chargeProgress));
    }

    static bool SetFloatSafe(Animator a, string name, float value)
    {
        if (!TryGetParameters(a, out var parameters)) return false;
        for (int i = 0; i < parameters.Length; i++)
        {
            var p = parameters[i];
            if (p.name == name && p.type == AnimatorControllerParameterType.Float)
            {
                a.SetFloat(name, value);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Sets the PowerCore charging state and progress.
    /// Call this every frame while charging to update the animator.
    /// Animator parameter name: <b>IsChargingPowerCore</b> (bool) and PowerCoreChargeProgress (float).
    /// </summary>
    /// <param name="isCharging">Whether currently charging PowerCore</param>
    /// <param name="chargeProgress">Charge progress from 0.0 to 1.0</param>
    public void SetPowerCoreCharging(bool isCharging, float chargeProgress = 0f)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsChargingPowerCore", isCharging);
        SetFloatSafe(anim, "PowerCoreChargeProgress", Mathf.Clamp01(chargeProgress));
    }

    // -----------------------------
    // BOSS-SPECIFIC (Bubble Blum) HELPERS
    // -----------------------------

    /// <summary>Sets IsChargingBubbleShot (used while BubbleShotCharge is playing).</summary>
    public void SetBubbleShotCharging(bool isCharging)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsChargingBubbleShot", isCharging);
    }

    /// <summary>Sets IsBubbleShieldActive (true during the full shield slam pattern).</summary>
    public void SetBubbleShieldActive(bool isActive)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsBubbleShieldActive", isActive);
    }

    /// <summary>Optional: sets IsBubbleJumping for bubble-style jumps (jump-chase, shield jumps).</summary>
    public void SetBubbleJumping(bool isJumpingBubble)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsBubbleJumping", isJumpingBubble);
    }

    /// <summary>
    /// Sets IsHammerSlam (Bubble Blum heavy-slam hold bool).
    /// Safe no-op if the parameter does not exist on this Animator.
    /// </summary>
    public void SetHammerSlamActive(bool isActive)
    {
        if (anim == null) return;
        SetBoolSafe(anim, "IsHammerSlam", isActive);
    }

        // Commented out for now - going for snappy, instant recovery rather than smooth recovery animations
    // Uncomment if you want to add recovery animations later
    // public void TriggerRecover() => anim?.SetTrigger("Recover");
}