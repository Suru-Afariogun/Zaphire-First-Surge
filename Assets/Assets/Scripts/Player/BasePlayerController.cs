using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Base class for playable character controllers.
/// Contains shared setup (references, core input map bootstrap, move vector handling, and lifecycle hooks).
/// Character-specific behavior belongs in child classes (e.g. Zaphire's PlayerController).
/// </summary>
public abstract class BasePlayerController : MonoBehaviour
{
    [Header("References")]
    public CharacterAnimator characterAnimator;
    public Transform groundCheck;
    public LayerMask groundLayer;

    protected Rigidbody2D rb;
    protected SpriteRenderer sr;
    protected Vector2 moveInput;
    protected bool isGrounded;
    protected PlayerControls controls;

    protected virtual void Awake()
    {
        controls = new PlayerControls();
        controls.Player.Move.performed += OnMovePerformed;
        controls.Player.Move.canceled += OnMoveCanceled;
    }

    protected virtual void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
    }

    protected virtual void OnEnable()
    {
        controls?.Player.Enable();
    }

    protected virtual void OnDisable()
    {
        controls?.Player.Disable();
    }

    protected virtual void OnMovePerformed(InputAction.CallbackContext ctx)
    {
        moveInput = ctx.ReadValue<Vector2>();
    }

    protected virtual void OnMoveCanceled(InputAction.CallbackContext _)
    {
        moveInput = Vector2.zero;
    }

    /// <summary>
    /// Optional hit-reaction hook for character-specific damage responses (animation, stun, knockback tuning).
    /// </summary>
    public virtual void ApplyHurtReaction(Vector2 hitFromPosition)
    {
    }

    /// <summary>
    /// Whether this character should currently ignore incoming damage.
    /// </summary>
    public virtual bool IsInvincible()
    {
        return false;
    }

    /// <summary>
    /// Called before normal damage application. Return true to consume the incoming hit
    /// (for example, bubble shield absorbs it) so PlayerHealth should not apply damage.
    /// </summary>
    public virtual bool OnIncomingDamageAttempt(int damage, Vector2 hitFromPosition)
    {
        return false;
    }

    /// <summary>
    /// Called when a projectile is about to hit this player. Return true to consume the hit
    /// (for example, bubble shield reflect) and skip default projectile damage handling.
    /// </summary>
    public virtual bool OnIncomingProjectile(Projectile projectile, Collider2D hitCollider)
    {
        return false;
    }

    /// <summary>Horizontal move axis (-1..1) for helpers like ricochet ground-bounce projectiles. Default 0.</summary>
    public virtual float GetHorizontalMoveInput()
    {
        return 0f;
    }
}

