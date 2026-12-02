using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Manages core points (0–10) and power level (0–5).
/// 1 point per enemy hit; 2 points = 1 core charged. 5 cores = 10 points max.
/// Cores can be spent to: heal 2 bars (20 HP) or power up (+15% attack, max 5 times).
/// Assign the 5 CoreChargeUI components so they show filled when corePoints >= 2 per core.
/// </summary>
public class CoreManager : MonoBehaviour
{
    public static CoreManager Instance;

    public enum CoreBurstMoveSpeedMode
    {
        Multiply = 0,
        Add = 1
    }

    [Header("Core UI References")]
    [Tooltip("Assign all 5 core UI components in order (left to right).")]
    public CoreChargeUI[] cores = new CoreChargeUI[5];

    [Header("Core UI Auto-Link")]
    [Tooltip("Automatically find CoreChargeUI objects in the scene if references are missing.")]
    public bool autoFindCoreUI = true;
    [Tooltip("Logs one message when Core UI gets auto-linked.")]
    public bool logCoreUIAutoLink = true;

    [Header("Core Settings")]
    [Tooltip("Max core points. 2 points = 1 core; 5 cores = 10 points.")]
    public const int MaxCorePoints = 10;
    [Tooltip("HP restored when spending one core to heal (2 bars = 20 HP if maxHealth 100).")]
    public int healPerCore = 20;
    [Tooltip("How much each Power Gear (PowerCore) multiplies damage. 1.5 = +50% per power bar.")]
    public float powerDamageStepMultiplier = 1.5f;
    [Tooltip("Max number of power bars (each PowerCore activation adds one bar, up to this limit).")]
    public const int MaxPowerLevel = 5;

    [Header("Core Shake Settings")]
    [Tooltip("Horizontal/vertical shake amplitude for a core icon while it is being charged.")]
    public float coreShakeAmplitude = 5f;
    [Tooltip("Frequency of the shake motion for a charging core icon.")]
    public float coreShakeFrequency = 25f;

    [Header("Power Risk Settings")]
    [Tooltip("Shots allowed at 5 power bars before losing 1 bar.")]
    public int shotsPerBarAt5 = 2;
    [Tooltip("Shots allowed at 4 power bars before losing 1 bar.")]
    public int shotsPerBarAt4 = 4;
    [Tooltip("Shots allowed per bar at 3 power bars (risk mode for lower bars).")]
    public int shotsPerBarLow = 10;
    [Tooltip("Hits taken at >2 power bars before losing 1 bar.")]
    public int hitsToLoseBarHigh = 3;
    [Tooltip("Hits taken at 2 or 1 power bars before losing 1 bar.")]
    public int hitsToLoseBarLow = 5;

    [Header("Core Burst Settings")]
    [Tooltip("How many charged cores are required to activate Core Burst.")]
    [Range(1, 5)] public int coreBurstRequiredChargedCores = 5;
    [Tooltip("Damage multiplier while Core Burst is active (e.g. 9 = 9x damage).")]
    public float coreBurstDamageMultiplier = 9f;
    [Tooltip("Choose whether Core Burst movement bonus multiplies or adds to base move speed.")]
    public CoreBurstMoveSpeedMode coreBurstMoveSpeedMode = CoreBurstMoveSpeedMode.Multiply;
    [Tooltip("Move speed multiplier while Core Burst is active when mode is Multiply (e.g. 3 = 3x faster).")]
    public float coreBurstMoveSpeedMultiplier = 3f;
    [Tooltip("Flat move speed added while Core Burst is active when mode is Add.")]
    public float coreBurstMoveSpeedAdd = 3f;
    [Tooltip("Incoming damage multiplier while Core Burst is active (e.g. 0.5 = 2x durable).")]
    public float coreBurstIncomingDamageMultiplier = 0.5f;
    [Tooltip("Duration of Core Burst in seconds.")]
    public float coreBurstDuration = 10f;
    [Tooltip("If true, apply the post-burst core/power override values below when Core Burst ends.")]
    public bool overrideResourcesAfterCoreBurst = true;
    [Tooltip("Core points after Core Burst ends when override is enabled.")]
    [Range(0, MaxCorePoints)] public int corePointsAfterCoreBurst = 0;
    [Tooltip("Power level after Core Burst ends when override is enabled.")]
    [Range(0, MaxPowerLevel)] public int powerLevelAfterCoreBurst = 0;
    [Tooltip("How much slower movement is during weakened state after Core Burst (e.g. 0.66 ≈ 1.5x slower).")]
    public float weakenedMoveSpeedMultiplier = 0.66f;
    [Tooltip("Damage multiplier during weakened state after Core Burst (e.g. 0.5 = half damage).")]
    public float weakenedDamageMultiplier = 0.5f;
    [Tooltip("Duration of weakened state (seconds) after Core Burst ends.")]
    public float weakenedDuration = 4f;

    [Header("Per-character shields (registry)")]
    [Tooltip("Used when GameManager has no selected id (e.g. menus).")]
    public string fallbackPlayableCharacterId = "Zaphire";

    [Tooltip("Add one entry per playable character. Assign shieldVisualPrefab when ready (Volt can stay empty until unlock).")]
    public CharacterShieldDefinition[] characterShields = new CharacterShieldDefinition[0];

    [Header("Per-character core mechanics (registry)")]
    [Tooltip("Add one entry per playable character. Mechanics dropdown + optional numeric overrides.")]
    public CharacterCoreMechanicsDefinition[] characterCoreMechanics = new CharacterCoreMechanicsDefinition[0];

    private int corePoints = 0;
    private int powerLevel = 0;
    private int _shakingCoreIndex = -1;

    // Risk system state
    private int _shotsSinceLastPowerDrop = 0;
    private int _hitsSinceLastPowerDrop = 0;

    // Core Burst state
    private bool _isInCoreBurst = false;
    private bool _isInWeakenedState = false;
    private bool _loggedCoreUIAutoLink;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        EnsureCoreUIReferences();
        RefreshCoreUI();
    }

    void OnSceneLoaded(Scene _, LoadSceneMode __)
    {
        _loggedCoreUIAutoLink = false;
        EnsureCoreUIReferences();
        RefreshCoreUI();
    }

    /// <summary>
    /// Resolves the current playable character id from GameManager, or <see cref="fallbackPlayableCharacterId"/>.
    /// </summary>
    public string GetResolvedPlayableCharacterId()
    {
        if (GameManager.Instance != null && !string.IsNullOrEmpty(GameManager.Instance.selectedPlayableCharacterId))
            return GameManager.Instance.selectedPlayableCharacterId;
        return fallbackPlayableCharacterId ?? "";
    }

    /// <summary>
    /// Finds a shield definition for this character (case-insensitive id match).
    /// </summary>
    public bool TryGetCharacterShieldDefinition(string playableCharacterId, out CharacterShieldDefinition entry)
    {
        entry = null;
        if (string.IsNullOrEmpty(playableCharacterId) || characterShields == null) return false;

        for (int i = 0; i < characterShields.Length; i++)
        {
            CharacterShieldDefinition d = characterShields[i];
            if (string.IsNullOrEmpty(d?.playableCharacterId)) continue;
            if (string.Equals(d.playableCharacterId, playableCharacterId, System.StringComparison.OrdinalIgnoreCase))
            {
                entry = d;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Finds core mechanics row for the active character (case-insensitive).
    /// </summary>
    public bool TryGetCharacterCoreMechanicsDefinition(string playableCharacterId, out CharacterCoreMechanicsDefinition entry)
    {
        entry = null;
        if (string.IsNullOrEmpty(playableCharacterId) || characterCoreMechanics == null) return false;

        for (int i = 0; i < characterCoreMechanics.Length; i++)
        {
            CharacterCoreMechanicsDefinition d = characterCoreMechanics[i];
            if (string.IsNullOrEmpty(d?.playableCharacterId)) continue;
            if (string.Equals(d.playableCharacterId, playableCharacterId, System.StringComparison.OrdinalIgnoreCase))
            {
                entry = d;
                return true;
            }
        }

        return false;
    }

    float GetEffectivePowerDamageStepMultiplier()
    {
        if (TryGetCharacterCoreMechanicsDefinition(GetResolvedPlayableCharacterId(), out CharacterCoreMechanicsDefinition def))
        {
            if (def.powerDamageStepMultiplier > 0f)
                return def.powerDamageStepMultiplier;
        }

        return powerDamageStepMultiplier;
    }

    int GetEffectiveShotsPerBarAt5()
    {
        if (TryGetCharacterCoreMechanicsDefinition(GetResolvedPlayableCharacterId(), out CharacterCoreMechanicsDefinition def) && def.shotsPerBarAt5 >= 0)
            return def.shotsPerBarAt5;
        return shotsPerBarAt5;
    }

    int GetEffectiveShotsPerBarAt4()
    {
        if (TryGetCharacterCoreMechanicsDefinition(GetResolvedPlayableCharacterId(), out CharacterCoreMechanicsDefinition def) && def.shotsPerBarAt4 >= 0)
            return def.shotsPerBarAt4;
        return shotsPerBarAt4;
    }

    int GetEffectiveShotsPerBarLow()
    {
        if (TryGetCharacterCoreMechanicsDefinition(GetResolvedPlayableCharacterId(), out CharacterCoreMechanicsDefinition def) && def.shotsPerBarLow >= 0)
            return def.shotsPerBarLow;
        return shotsPerBarLow;
    }

    int GetEffectiveHitsToLoseBarHigh()
    {
        if (TryGetCharacterCoreMechanicsDefinition(GetResolvedPlayableCharacterId(), out CharacterCoreMechanicsDefinition def) && def.hitsToLoseBarHigh >= 0)
            return def.hitsToLoseBarHigh;
        return hitsToLoseBarHigh;
    }

    int GetEffectiveHitsToLoseBarLow()
    {
        if (TryGetCharacterCoreMechanicsDefinition(GetResolvedPlayableCharacterId(), out CharacterCoreMechanicsDefinition def) && def.hitsToLoseBarLow >= 0)
            return def.hitsToLoseBarLow;
        return hitsToLoseBarLow;
    }

    /// <summary>
    /// Call when the player hits an enemy. Adds 1 point (max 10).
    /// </summary>
    public void AddCorePoint()
    {
        if (corePoints >= MaxCorePoints) return;
        corePoints++;
        RefreshCoreUI();
        Debug.Log($"Core point +1. Points: {corePoints}/{MaxCorePoints}");
    }

    /// <summary>
    /// Current core points (0–10). 2 points = one charged core.
    /// </summary>
    public int GetCorePoints()
    {
        return corePoints;
    }

    /// <summary>
    /// Number of charged cores (0–5). Each core = 2 points.
    /// </summary>
    public int GetChargedCores()
    {
        return corePoints / 2;
    }

    /// <summary>
    /// Whether the player has at least one charged core (2+ points).
    /// </summary>
    public bool HasChargedCore()
    {
        return corePoints >= 2;
    }

    /// <summary>
    /// Spend one core (2 points) to heal 2 bars. Returns true if spent.
    /// </summary>
    public bool UseCoreForHeal()
    {
        return UseCoreForHeal(PlayerHealth.Instance);
    }

    /// <summary>
    /// Spend one core (2 points) to heal the given local player. Falls back to <see cref="PlayerHealth.Instance"/> when null.
    /// </summary>
    public bool UseCoreForHeal(PlayerHealth targetHealth)
    {
        if (corePoints < 2) return false;
        corePoints -= 2;
        RefreshCoreUI();
        PlayerHealth h = targetHealth != null ? targetHealth : PlayerHealth.Instance;
        if (h != null)
            h.Heal(healPerCore);
        Debug.Log($"Used 1 core to heal {healPerCore} HP. Points left: {corePoints}");
        return true;
    }

    /// <summary>
    /// Spend one core (2 points) to power up (+15% attack, max 5). Returns true if spent.
    /// </summary>
    public bool UseCoreForPowerUp()
    {
        if (corePoints < 2 || powerLevel >= MaxPowerLevel) return false;
        corePoints -= 2;
        powerLevel++;
        RefreshCoreUI();
        Debug.Log($"Used 1 core to power up. Power level: {powerLevel}/{MaxPowerLevel}. Points left: {corePoints}");
        return true;
    }

    /// <summary>
    /// Spend N charged cores (2 points each). Returns true if enough cores were available.
    /// </summary>
    public bool UseChargedCores(int coresToSpend)
    {
        int safeCores = Mathf.Max(1, coresToSpend);
        int pointsToSpend = safeCores * 2;
        if (corePoints < pointsToSpend) return false;

        corePoints -= pointsToSpend;
        RefreshCoreUI();
        Debug.Log($"Used {safeCores} charged cores ({pointsToSpend} points). Points left: {corePoints}");
        return true;
    }

    /// <summary>
    /// Current power level (0–5). Each bar multiplies damage by powerDamageStepMultiplier.
    /// </summary>
    public int GetPowerLevel()
    {
        return powerLevel;
    }

    /// <summary>
    /// Spend N power bars. Returns true if enough power was available.
    /// </summary>
    public bool TrySpendPowerBars(int barsToSpend)
    {
        int safeBars = Mathf.Max(0, barsToSpend);
        if (safeBars == 0) return true;
        if (powerLevel < safeBars) return false;

        powerLevel -= safeBars;
        powerLevel = Mathf.Clamp(powerLevel, 0, MaxPowerLevel);
        _shotsSinceLastPowerDrop = 0;
        _hitsSinceLastPowerDrop = 0;
        Debug.Log($"[CoreManager] Spent {safeBars} power bar(s). Remaining: {powerLevel}/{MaxPowerLevel}");
        return true;
    }

    /// <summary>
    /// Attack multiplier from power level and Core Burst / weakened state.
    /// Example: at 3 bars with 1.5x per bar → 1.5^3, then x9 during Core Burst, then x0.5 in weakened.
    /// </summary>
    public float GetAttackMultiplier()
    {
        float step = Mathf.Max(1f, GetEffectivePowerDamageStepMultiplier());
        float powerMult = Mathf.Pow(step, powerLevel);
        float burstMult = _isInCoreBurst ? coreBurstDamageMultiplier : 1f;
        float weakenedMult = _isInWeakenedState ? weakenedDamageMultiplier : 1f;
        return powerMult * burstMult * weakenedMult;
    }

    /// <summary>Multiplier applied to incoming damage (e.g. 0.5 during Core Burst, 1 otherwise).</summary>
    public float GetIncomingDamageMultiplier()
    {
        return _isInCoreBurst ? coreBurstIncomingDamageMultiplier : 1f;
    }

    /// <summary>Overall movement speed multiplier from Core Burst / weakened state.</summary>
    public float GetMoveSpeedMultiplier()
    {
        float mult = 1f;
        if (_isInCoreBurst && coreBurstMoveSpeedMode == CoreBurstMoveSpeedMode.Multiply)
            mult *= coreBurstMoveSpeedMultiplier;
        if (_isInWeakenedState) mult *= weakenedMoveSpeedMultiplier;
        return mult;
    }

    /// <summary>
    /// Returns final movement speed after applying Core Burst mode (multiply/add) and weakened multiplier.
    /// </summary>
    public float GetAdjustedMoveSpeed(float baseSpeed)
    {
        float speed = Mathf.Max(0f, baseSpeed);

        if (_isInCoreBurst)
        {
            if (coreBurstMoveSpeedMode == CoreBurstMoveSpeedMode.Add)
                speed += coreBurstMoveSpeedAdd;
            else
                speed *= coreBurstMoveSpeedMultiplier;
        }

        if (_isInWeakenedState)
            speed *= weakenedMoveSpeedMultiplier;

        return Mathf.Max(0f, speed);
    }

    /// <summary>
    /// Updates the 5 core UIs: core i is charged if corePoints >= 2*(i+1) equivalent (points 2,4,6,8,10).
    /// Core 0 charged at 2+, core 1 at 4+, ... core 4 at 10.
    /// </summary>
    void RefreshCoreUI()
    {
        EnsureCoreUIReferences();
        for (int i = 0; i < cores.Length && i < 5; i++)
        {
            if (cores[i] == null) continue;
            int pointsNeededForThisCore = (i + 1) * 2;
            cores[i].SetCharged(corePoints >= pointsNeededForThisCore);
        }
    }

    // =========================================================
    // RISKY POWER SYSTEM (shots & hits drain power bars)
    // =========================================================

    /// <summary>
    /// Call from player shooting logic whenever a player projectile is fired.
    /// Applies risk rules: at high power bars, fewer shots are allowed before losing a bar.
    /// </summary>
    public void OnPlayerShotFired()
    {
        if (powerLevel <= 0) return;

        // At 5 bars: very few shots; at 4 bars: a few more; at 3 bars: low-risk mode.
        int threshold = 0;
        if (powerLevel == 5)
            threshold = Mathf.Max(1, GetEffectiveShotsPerBarAt5());
        else if (powerLevel == 4)
            threshold = Mathf.Max(1, GetEffectiveShotsPerBarAt4());
        else if (powerLevel == 3)
            threshold = Mathf.Max(1, GetEffectiveShotsPerBarLow());
        else
        {
            // At 2 or fewer bars, shots alone don't drain power; risk is handled via hits taken.
            return;
        }

        _shotsSinceLastPowerDrop++;
        if (_shotsSinceLastPowerDrop >= threshold)
        {
            DropOnePowerBar("shots");
        }
    }

    /// <summary>
    /// Call from player health logic whenever the player takes damage.
    /// Applies risk rules: at high power bars, 3 hits lose a bar; at low power, 5 hits lose a bar.
    /// </summary>
    public void OnPlayerTookHit()
    {
        if (powerLevel <= 0) return;

        int threshold = powerLevel > 2 ? GetEffectiveHitsToLoseBarHigh() : GetEffectiveHitsToLoseBarLow();
        threshold = Mathf.Max(1, threshold);

        _hitsSinceLastPowerDrop++;
        if (_hitsSinceLastPowerDrop >= threshold)
        {
            DropOnePowerBar("hits");
        }
    }

    private void DropOnePowerBar(string reason)
    {
        if (powerLevel <= 0) return;

        powerLevel = Mathf.Max(0, powerLevel - 1);
        _shotsSinceLastPowerDrop = 0;
        _hitsSinceLastPowerDrop = 0;

        Debug.Log($"[CoreManager] Power bar lost due to {reason}. New power level: {powerLevel}/{MaxPowerLevel}");
    }

    public bool IsInCoreBurst => _isInCoreBurst;
    public bool IsInWeakenedState => _isInWeakenedState;

    // =========================================================
    // CORE BURST LIFECYCLE
    // =========================================================

    /// <summary>
    /// Returns true if a Core Burst can be started (requires 5 charged cores and not already in burst/weakened).
    /// </summary>
    public bool CanStartCoreBurst()
    {
        int required = Mathf.Clamp(coreBurstRequiredChargedCores, 1, MaxCorePoints / 2);
        return !_isInCoreBurst && !_isInWeakenedState && GetChargedCores() >= required;
    }

    /// <summary>
    /// Starts the Core Burst sequence: 10s buff then 4s weakened state.
    /// Core depletion and visuals are handled automatically.
    /// </summary>
    public void StartCoreBurst()
    {
        if (!CanStartCoreBurst()) return;
        StartCoroutine(CoreBurstRoutine());
    }

    private System.Collections.IEnumerator CoreBurstRoutine()
    {
        Debug.Log("[CoreManager] Core Burst started.");
        _isInCoreBurst = true;

        // Stronger shaking & visuals can be hooked up here later (e.g. core icons / power bar flicker).

        float t = 0f;
        while (t < coreBurstDuration)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        // End burst, apply adjustable post-burst resource state.
        _isInCoreBurst = false;
        if (overrideResourcesAfterCoreBurst)
        {
            corePoints = Mathf.Clamp(corePointsAfterCoreBurst, 0, MaxCorePoints);
            powerLevel = Mathf.Clamp(powerLevelAfterCoreBurst, 0, MaxPowerLevel);
        }
        RefreshCoreUI();
        _shotsSinceLastPowerDrop = 0;
        _hitsSinceLastPowerDrop = 0;
        Debug.Log($"[CoreManager] Core Burst ended. Resources -> corePoints={corePoints}, powerLevel={powerLevel}");

        // Weakened state
        _isInWeakenedState = true;
        float tw = 0f;
        while (tw < weakenedDuration)
        {
            tw += Time.unscaledDeltaTime;
            yield return null;
        }

        _isInWeakenedState = false;
        Debug.Log("[CoreManager] Weakened state ended. Player back to normal.");
    }

    /// <summary>
    /// Enables or disables shaking on the core that is effectively being "used" (rightmost charged core).
    /// Called while a core-based ability is charging (HealingCore or PowerCore).
    /// </summary>
    public void SetActiveCoreShaking(bool shaking)
    {
        EnsureCoreUIReferences();

        if (shaking)
        {
            int chargedCores = GetChargedCores();
            if (chargedCores <= 0) return;

            int activeIndex = chargedCores - 1; // rightmost charged core
            if (activeIndex < 0 || activeIndex >= cores.Length) return;

            var coreUI = cores[activeIndex];
            if (coreUI != null)
            {
                coreUI.SetShaking(true, coreShakeAmplitude, coreShakeFrequency);
                _shakingCoreIndex = activeIndex;
            }
        }
        else
        {
            if (_shakingCoreIndex >= 0 && _shakingCoreIndex < cores.Length)
            {
                var coreUI = cores[_shakingCoreIndex];
                if (coreUI != null)
                    coreUI.SetShaking(false, coreShakeAmplitude, coreShakeFrequency);
            }
            _shakingCoreIndex = -1;
        }
    }

    void EnsureCoreUIReferences()
    {
        if (!autoFindCoreUI) return;
        if (cores == null || cores.Length != 5)
            cores = new CoreChargeUI[5];

        bool allAssigned = true;
        for (int i = 0; i < 5; i++)
        {
            if (cores[i] == null)
            {
                allAssigned = false;
                break;
            }
        }
        if (allAssigned) return;

        CoreChargeUI[] found = FindObjectsByType<CoreChargeUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (found == null || found.Length == 0) return;

        // First pass: assign by explicit coreIndex (0..4).
        for (int i = 0; i < found.Length; i++)
        {
            CoreChargeUI ui = found[i];
            if (ui == null) continue;
            int idx = ui.coreIndex;
            if (idx < 0 || idx >= 5) continue;
            if (cores[idx] == null)
                cores[idx] = ui;
        }

        // Second pass fallback: fill remaining slots in discovery order.
        for (int i = 0; i < 5; i++)
        {
            if (cores[i] != null) continue;
            for (int j = 0; j < found.Length; j++)
            {
                CoreChargeUI ui = found[j];
                if (ui == null) continue;
                bool alreadyUsed = false;
                for (int k = 0; k < 5; k++)
                {
                    if (cores[k] == ui)
                    {
                        alreadyUsed = true;
                        break;
                    }
                }
                if (alreadyUsed) continue;
                cores[i] = ui;
                break;
            }
        }

        if (logCoreUIAutoLink && !_loggedCoreUIAutoLink)
        {
            int assigned = 0;
            for (int i = 0; i < 5; i++)
                if (cores[i] != null) assigned++;
            Debug.Log($"[CoreManager] Auto-linked CoreChargeUI refs: {assigned}/5.");
            _loggedCoreUIAutoLink = true;
        }
    }
}
