using System.Collections;
using UnityEngine;

/// <summary>
/// Manages player health. Total health = 100 (10 bars of 10 HP each).
/// Life bar UI uses 10 image variants: image index = bars filled (0–9; 10th image = full).
/// On take damage: white sprite flicker and optional knockback (adjustable for upgrades).
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth Instance;

    /// <summary>Fired when any local player dies (co-op). Argument is the health instance that reached 0 HP.</summary>
    public static event System.Action<PlayerHealth> OnAnyPlayerDeath;

    [Header("Health Settings")]
    [Tooltip("Total health. Life bar shows 10 'bars'; each bar = maxHealth/10.")]
    public int maxHealth = 100;
    [Tooltip("Current health (0 to maxHealth).")]
    public int currentHealth;

    /// <summary>Number of "bars" (each bar = maxHealth/10). Used by life bar UI.</summary>
    public const int HealthBarsCount = 10;

    [Header("Damage Glow (when taking damage)")]
    [Tooltip("How long the damage glow lasts.")]
    public float damageFlickerDuration = 0.12f;
    [Tooltip("Glow color shown when taking damage.")]
    public Color damageFlickerColor = Color.red;

    [Header("HealingCore Glow")]
    [Tooltip("How long the glow lasts when HealingCore activates.")]
    public float healingCoreFlickerDuration = 0.12f;
    [Tooltip("Glow color shown when HealingCore activates.")]
    public Color healingCoreFlickerColor = Color.green;

    [Header("PowerCore Glow")]
    [Tooltip("How long the glow lasts when PowerCore activates.")]
    public float powerCoreFlickerDuration = 0.12f;
    [Tooltip("Glow color shown when PowerCore activates.")]
    public Color powerCoreFlickerColor = Color.cyan;
    [Tooltip("Scale multiplier for the temporary glow sprite.")]
    public float flickerGlowScale = 1.08f;
    [Tooltip("How fast the glow flickers (cycles per second) while active.")]
    public float flickerRate = 12f;
    [Tooltip("Default knockback force when not specified by caller. Upgrades can change this.")]
    public float defaultKnockbackForce = 12f;
    [Tooltip("Optional. Assign if not on same GameObject.")]
    public Rigidbody2D rb;
    [Tooltip("Optional. Assign if not on same GameObject.")]
    public SpriteRenderer spriteRenderer;

    [Header("Events")]
    public System.Action<int> OnHealthChanged;  // Called when health changes (passes new health value)
    public System.Action OnDeath;              // Called when health reaches 0

    private Coroutine _flickerCoroutine;
    private SpriteRenderer _flickerGlowRenderer;
    BasePlayerController _playerController;

    void LateUpdate()
    {
        SyncFlickerGlowSortingWithPlayerSprite();
    }

    int GetFlickerGlowSortingOrderOffset()
    {
        if (_playerController != null)
            return _playerController.visualSorting.flickerGlowSortingOrderOffset;
        return -1;
    }

    /// <summary>
    /// Keeps flicker glow on the player's sorting layer and at the configured order offset every frame,
    /// so animator or scene layer changes do not leave the glow on a stale layer/order.
    /// </summary>
    void SyncFlickerGlowSortingWithPlayerSprite()
    {
        if (_flickerGlowRenderer == null || !_flickerGlowRenderer.enabled) return;
        if (spriteRenderer == null) return;

        _flickerGlowRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
        _flickerGlowRenderer.sortingOrder = spriteRenderer.sortingOrder + GetFlickerGlowSortingOrderOffset();
    }

    private void Awake()
    {
        _playerController = GetComponentInParent<BasePlayerController>();
        int slot = _playerController != null ? _playerController.LocalPlayerSlot : 0;
        if (slot == 0)
        {
            if (Instance == null)
                Instance = this;
        }
    }

    private void Start()
    {
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth);
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Returns how many bars are filled (0–10). Used by life bar to pick the correct image.</summary>
    public int GetBarsFilled()
    {
        if (maxHealth <= 0) return 0;
        // 0–100 health → 0–10 bars; clamp so we never return > 10
        int bars = Mathf.RoundToInt((float)currentHealth / maxHealth * HealthBarsCount);
        return Mathf.Clamp(bars, 0, HealthBarsCount);
    }

    /// <summary>
    /// Reduces health by the specified amount. No knockback or flicker (e.g. pits, hazards).
    /// </summary>
    public void TakeDamage(int damage)
    {
        TakeDamage(damage, default, 0f);
    }

    /// <summary>
    /// Reduces health and applies white-hit flicker. If knockbackForce > 0 and hitFromPosition is set, applies knockback away from hit source (upgradeable via defaultKnockbackForce or per-call).
    /// </summary>
    public void TakeDamage(int damage, Vector2 hitFromPosition, float knockbackForce)
    {
        Debug.Log($"[PlayerHealth] TakeDamage called. damage={damage}, hitFrom={hitFromPosition}, knockbackForce={knockbackForce}");
        if (currentHealth <= 0) return;

        var controllerInvuln = GetComponent<BasePlayerController>();
        if (controllerInvuln != null && controllerInvuln.OnIncomingDamageAttempt(damage, hitFromPosition))
        {
            Debug.Log("[PlayerHealth] Incoming damage was consumed by controller-specific defense.");
            return;
        }

        if (controllerInvuln != null && controllerInvuln.IsInvincible())
        {
            Debug.Log("[PlayerHealth] Damage ignored (player currently invincible).");
            return;
        }

        // Allow CoreManager to modify how much damage actually comes through (Core Burst durability, etc.)
        int finalDamage = damage;
        if (CoreManager.Instance != null)
        {
            float mult = Mathf.Max(0f, CoreManager.Instance.GetIncomingDamageMultiplier());
            finalDamage = Mathf.Max(1, Mathf.RoundToInt(damage * mult));
            CoreManager.Instance.OnPlayerTookHit();
        }

        currentHealth = Mathf.Max(0, currentHealth - finalDamage);
        OnHealthChanged?.Invoke(currentHealth);

        PlayDamageFlicker();

        // Small camera shake when the player is hit
        if (CameraFollow.Instance != null)
            CameraFollow.Instance.ShakeSmall();

        // Knockback away from hit source
        float force = knockbackForce > 0f ? knockbackForce : defaultKnockbackForce;
        bool handledByController = false;
        var controller = GetComponent<BasePlayerController>();
        if (controller != null && hitFromPosition != default)
        {
            controller.ApplyHurtReaction(hitFromPosition);
            handledByController = true;
        }

        if (!handledByController && force > 0f && rb != null && hitFromPosition != default)
        {
            Vector2 dir = ((Vector2)transform.position - hitFromPosition).normalized;
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.left; // fallback
            rb.linearVelocity = dir * force;
        }

        Debug.Log($"Player took {finalDamage} damage. Health: {currentHealth}/{maxHealth}");

        if (currentHealth <= 0)
            Die();
    }

    /// <summary>Damage flicker (used when taking damage).</summary>
    public void PlayDamageFlicker() => PlayFlicker(damageFlickerColor, damageFlickerDuration);

    /// <summary>HealingCore activation flicker.</summary>
    public void PlayHealingCoreFlicker() => PlayFlicker(healingCoreFlickerColor, healingCoreFlickerDuration);

    /// <summary>PowerCore activation flicker.</summary>
    public void PlayPowerCoreFlicker() => PlayFlicker(powerCoreFlickerColor, powerCoreFlickerDuration);

    void PlayFlicker(Color color, float duration)
    {
        if (spriteRenderer == null) return;
        if (_flickerCoroutine != null) StopCoroutine(_flickerCoroutine);
        _flickerCoroutine = StartCoroutine(FlickerTint(color, duration));
    }

    private IEnumerator FlickerTint(Color color, float duration)
    {
        if (spriteRenderer == null) yield break;
        EnsureFlickerGlowRenderer();
        if (_flickerGlowRenderer == null) yield break;

        _flickerGlowRenderer.enabled = true;
        _flickerGlowRenderer.sprite = spriteRenderer.sprite;
        _flickerGlowRenderer.flipX = spriteRenderer.flipX;
        _flickerGlowRenderer.flipY = spriteRenderer.flipY;
        _flickerGlowRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
        // Keep flicker glow on the same sorting layer as player; offset is tunable in inspector.
        _flickerGlowRenderer.sortingOrder = spriteRenderer.sortingOrder + GetFlickerGlowSortingOrderOffset();
        _flickerGlowRenderer.transform.localPosition = Vector3.zero;
        _flickerGlowRenderer.transform.localScale = Vector3.one * Mathf.Max(1f, flickerGlowScale);
        
        float timer = 0f;
        float rate = Mathf.Max(0.1f, flickerRate);
        while (timer < duration)
        {
            // Pulse alpha from bright to dim to create visible flicker at adjustable rate.
            float pulse = Mathf.PingPong(timer * rate, 1f);
            Color c = color;
            c.a = Mathf.Lerp(0.15f, color.a, pulse);
            _flickerGlowRenderer.color = c;

            timer += Time.deltaTime;
            yield return null;
        }

        _flickerGlowRenderer.enabled = false;
        _flickerCoroutine = null;
    }

    void EnsureFlickerGlowRenderer()
    {
        if (_flickerGlowRenderer != null) return;

        Transform child = transform.Find("HitFlickerGlow");
        GameObject glowGO;
        if (child != null)
            glowGO = child.gameObject;
        else
        {
            glowGO = new GameObject("HitFlickerGlow");
            glowGO.transform.SetParent(transform, false);
        }

        _flickerGlowRenderer = glowGO.GetComponent<SpriteRenderer>();
        if (_flickerGlowRenderer == null)
            _flickerGlowRenderer = glowGO.AddComponent<SpriteRenderer>();

        if (spriteRenderer != null)
        {
            _flickerGlowRenderer.sharedMaterial = spriteRenderer.sharedMaterial;
            _flickerGlowRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
            _flickerGlowRenderer.sortingOrder = spriteRenderer.sortingOrder + GetFlickerGlowSortingOrderOffset();
        }
        _flickerGlowRenderer.enabled = false;
    }

    /// <summary>
    /// Restores health by the specified amount (e.g. 20 for 2 bars when using a core).
    /// </summary>
    public void Heal(int amount)
    {
        if (currentHealth >= maxHealth) return;

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth);

        Debug.Log($"Player healed {amount}. Health: {currentHealth}/{maxHealth}");
    }

    /// <summary>
    /// Sets health to a specific value.
    /// </summary>
    public void SetHealth(int health)
    {
        currentHealth = Mathf.Clamp(health, 0, maxHealth);
        OnHealthChanged?.Invoke(currentHealth);
    }

    /// <summary>
    /// Fully restores health.
    /// </summary>
    public void RestoreFullHealth()
    {
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth);
        Debug.Log("Player health fully restored!");
    }

    void Die()
    {
        if (GameManager.Instance != null && GameManager.Instance.currentLives > 0)
            GameManager.Instance.currentLives--;
        Debug.Log("Player died!");
        OnDeath?.Invoke();
        OnAnyPlayerDeath?.Invoke(this);
    }

    /// <summary>
    /// Gets current health as a percentage (0.0 to 1.0).
    /// </summary>
    public float GetHealthPercentage()
    {
        return maxHealth <= 0 ? 0f : (float)currentHealth / maxHealth;
    }
}
