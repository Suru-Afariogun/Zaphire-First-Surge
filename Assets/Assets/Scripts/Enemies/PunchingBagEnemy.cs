using UnityEngine;

/// <summary>
/// Test dummy that always heals after each hit, hovers in place,
/// and gets diagonal knockback that scales with incoming damage.
/// </summary>
public class PunchingBagEnemy : BaseEnemyDamageable
{
    [Header("Health (testing)")]
    public int maxHealth = 9999;

    [Header("Hover")]
    [Tooltip("Vertical hover distance above/below the placed Y position.")]
    public float hoverAmplitude = 2f;
    [Tooltip("How fast the hover oscillates.")]
    public float hoverFrequency = 1f;

    [Header("Knockback")]
    [Tooltip("How long the knockback push-out takes (smaller = snappier).")]
    public float knockbackOutDuration = 0.12f;
    [Tooltip("Delay before the bag starts moving back to its original position.")]
    public float knockbackRecoveryDelay = 0.5f;
    [Tooltip("How long the return-to-origin movement takes once recovery starts.")]
    public float knockbackReturnDuration = 0.35f;

    [Header("Debug Overlay")]
    [Tooltip("Shows testing text + a simple health-style bar over the bag in play mode.")]
    public bool showDebugOverlay = true;
    [Tooltip("Vertical screen offset for the overlay.")]
    public float debugOverlayYOffset = 80f;
    [Tooltip("How long (seconds) to show the red recent-hit bar segment.")]
    public float hitBarFlashDuration = 0.6f;

    private int _currentHealth;
    private Rigidbody2D _rb;
    private Vector3 _originPosition;
    private Vector2 _knockbackOffset;
    private Vector2 _targetKnockbackOffset;
    private Vector2 _knockbackOffsetVelocity;
    private Vector2 _knockbackOffsetAtRecoveryStart;
    private float _recoveryDelayTimer;
    private float _recoveryLerpTimer;
    private bool _isRecoveringPosition;
    private int _lastHitDamage;
    private float _lastKnockbackDistance;
    private float _lastHitTime;
    private GUIStyle _overlayTextStyle;

    void Awake()
    {
        _currentHealth = maxHealth;
        _originPosition = transform.position;
        _rb = GetComponent<Rigidbody2D>();
        if (_rb != null)
        {
            _rb.gravityScale = 0f;
            _rb.linearVelocity = Vector2.zero;
        }
    }

    void Update()
    {
        UpdateKnockbackRecovery();

        float hoverY = Mathf.Sin(Time.time * hoverFrequency * Mathf.PI * 2f) * hoverAmplitude;
        Vector3 finalPos = _originPosition + new Vector3(_knockbackOffset.x, hoverY, 0f);
        transform.position = finalPos;

        if (_rb != null)
            _rb.linearVelocity = Vector2.zero;
    }

    public override void TakeDamage(int amount, Vector2 hitFromPosition, float knockbackForceOverride)
    {
        int safeDamage = Mathf.Max(0, amount);
        _currentHealth = Mathf.Max(0, _currentHealth - safeDamage);

        float knockbackDistance = ApplyScaledDiagonalKnockback(safeDamage, hitFromPosition);
        _lastHitDamage = safeDamage;
        _lastKnockbackDistance = knockbackDistance;
        _lastHitTime = Time.time;

        // Test bag behavior: heal immediately after every hit.
        _currentHealth = maxHealth;
    }

    private float ApplyScaledDiagonalKnockback(int damageAmount, Vector2 hitFromPosition)
    {
        int multiplesOfFive = Mathf.FloorToInt(damageAmount / 5f);
        float knockbackDistance = 1f + multiplesOfFive;

        float horizontalDirection = transform.position.x >= hitFromPosition.x ? 1f : -1f;
        Vector2 diagonalDirection = new Vector2(horizontalDirection, 1f).normalized;

        _targetKnockbackOffset += diagonalDirection * knockbackDistance;
        _recoveryDelayTimer = Mathf.Max(0f, knockbackRecoveryDelay);
        _isRecoveringPosition = false;
        _recoveryLerpTimer = 0f;
        _knockbackOffsetAtRecoveryStart = _targetKnockbackOffset;
        return knockbackDistance;
    }

    private void UpdateKnockbackRecovery()
    {
        if (_targetKnockbackOffset.sqrMagnitude <= 0.000001f && _knockbackOffset.sqrMagnitude <= 0.000001f)
        {
            _targetKnockbackOffset = Vector2.zero;
            _knockbackOffset = Vector2.zero;
            return;
        }

        if (_recoveryDelayTimer > 0f)
        {
            _recoveryDelayTimer -= Time.deltaTime;
            // Smoothly move toward the pushed position during the active knockback phase.
            float outSmooth = Mathf.Max(0.01f, knockbackOutDuration);
            _knockbackOffset = Vector2.SmoothDamp(_knockbackOffset, _targetKnockbackOffset, ref _knockbackOffsetVelocity, outSmooth);
            if (_recoveryDelayTimer <= 0f)
            {
                _isRecoveringPosition = true;
                _recoveryLerpTimer = 0f;
                _knockbackOffsetAtRecoveryStart = _targetKnockbackOffset;
            }
            return;
        }

        if (!_isRecoveringPosition)
        {
            _isRecoveringPosition = true;
            _recoveryLerpTimer = 0f;
            _knockbackOffsetAtRecoveryStart = _targetKnockbackOffset;
        }

        if (knockbackReturnDuration <= 0f)
        {
            _targetKnockbackOffset = Vector2.zero;
            _knockbackOffset = Vector2.zero;
            _isRecoveringPosition = false;
            return;
        }

        _recoveryLerpTimer += Time.deltaTime;
        float t = Mathf.Clamp01(_recoveryLerpTimer / knockbackReturnDuration);
        float easedT = t * t * (3f - 2f * t); // SmoothStep easing for softer return.
        _targetKnockbackOffset = Vector2.Lerp(_knockbackOffsetAtRecoveryStart, Vector2.zero, easedT);
        float returnSmooth = Mathf.Max(0.01f, knockbackOutDuration * 0.8f);
        _knockbackOffset = Vector2.SmoothDamp(_knockbackOffset, _targetKnockbackOffset, ref _knockbackOffsetVelocity, returnSmooth);
        if (t >= 1f)
        {
            _isRecoveringPosition = false;
            _targetKnockbackOffset = Vector2.zero;
            _knockbackOffset = Vector2.zero;
            _knockbackOffsetVelocity = Vector2.zero;
        }
    }

    void OnGUI()
    {
        if (!showDebugOverlay) return;
        if (!Application.isPlaying) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 worldPos = transform.position + Vector3.up;
        Vector3 screen = cam.WorldToScreenPoint(worldPos);
        if (screen.z <= 0f) return;

        float x = screen.x - 90f;
        float y = Screen.height - screen.y - debugOverlayYOffset;
        Rect panel = new Rect(x, y, 180f, 64f);

        if (_overlayTextStyle == null)
        {
            _overlayTextStyle = new GUIStyle(GUI.skin.label);
            _overlayTextStyle.alignment = TextAnchor.UpperCenter;
            _overlayTextStyle.normal.textColor = Color.white;
            _overlayTextStyle.fontSize = 11;
        }

        Color oldColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.Box(panel, GUIContent.none);

        Rect fullBarRect = new Rect(panel.x + 10f, panel.y + 8f, panel.width - 20f, 12f);
        GUI.color = new Color(0.12f, 0.75f, 0.2f, 1f);
        GUI.DrawTexture(fullBarRect, Texture2D.whiteTexture);

        float flashWindow = Mathf.Max(0.01f, hitBarFlashDuration);
        float sinceHit = Time.time - _lastHitTime;
        if (sinceHit <= flashWindow && maxHealth > 0)
        {
            float lossPct = Mathf.Clamp01(_lastHitDamage / (float)maxHealth);
            float redWidth = fullBarRect.width * lossPct;
            float alpha = 1f - Mathf.Clamp01(sinceHit / flashWindow);
            GUI.color = new Color(1f, 0.2f, 0.2f, alpha);
            GUI.DrawTexture(new Rect(fullBarRect.x + fullBarRect.width - redWidth, fullBarRect.y, redWidth, fullBarRect.height), Texture2D.whiteTexture);
        }

        GUI.color = Color.white;
        string text = $"Hit: {_lastHitDamage}  KB: {_lastKnockbackDistance:0.##}\nHP: {_currentHealth}/{maxHealth} (auto-heal)";
        GUI.Label(new Rect(panel.x + 6f, panel.y + 24f, panel.width - 12f, panel.height - 24f), text, _overlayTextStyle);
        GUI.color = oldColor;
    }
}

