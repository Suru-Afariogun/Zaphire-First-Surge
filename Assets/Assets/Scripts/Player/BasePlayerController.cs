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

    [Header("Visual sorting (shared)")]
    [Tooltip("Core Burst outline/afterimage and flicker glow sorting offsets. Shared by every playable character; tune here instead of duplicating per script.")]
    public PlayerVisualSortingSettings visualSorting = new PlayerVisualSortingSettings();

    [Header("Ground sorting sync")]
    [Tooltip("When true, the primary SpriteRenderer uses the same sorting layer and order as the ground in the current room (detected each frame).")]
    public bool syncSpriteSortingWithGround = true;
    [Tooltip("When the scene has no ground colliders on Ground Layer, assign a floor/wall object here. Sorting layer and order are copied from its Renderer (or first child Renderer). Takes priority over the Transform field below.")]
    public GameObject groundSortingReferenceObject;
    [Tooltip("Optional legacy. If Ground Sorting Reference Object is empty, sorting can use this transform's Renderer instead.")]
    public Transform groundSortingReference;
    [Tooltip("Downward ray length from the player when searching for ground colliders (ignored if a sorting reference object/transform is set).")]
    public float groundSortingProbeDistance = 6f;
    [Tooltip("Added on top of the ground renderer's sorting order (0 = same order as ground).")]
    public int groundSortingOrderOffset = 0;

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
        if (sr == null)
            sr = GetComponentInChildren<SpriteRenderer>(true);
    }

    /// <summary>
    /// Matches the player sprite's sorting layer and order to the active room's ground so z-order stays consistent across scenes.
    /// </summary>
    protected void SyncSpriteSortingWithGround()
    {
        if (!syncSpriteSortingWithGround || sr == null)
            return;

        Renderer groundRenderer = null;
        if (groundSortingReferenceObject != null)
        {
            groundRenderer = groundSortingReferenceObject.GetComponent<Renderer>();
            if (groundRenderer == null)
                groundRenderer = groundSortingReferenceObject.GetComponentInChildren<Renderer>(true);
        }
        else if (groundSortingReference != null)
        {
            groundRenderer = groundSortingReference.GetComponent<Renderer>();
            if (groundRenderer == null)
                groundRenderer = groundSortingReference.GetComponentInChildren<Renderer>(true);
        }
        else
        {
            int mask = groundLayer.value;
            if (mask == 0)
                return;

            Vector2 origin = rb != null ? rb.position : (Vector2)transform.position;
            origin += Vector2.up * 0.5f;
            float dist = Mathf.Max(0.1f, groundSortingProbeDistance);
            RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, dist, mask);
            if (hit.collider != null)
                groundRenderer = hit.collider.GetComponentInParent<Renderer>();
        }

        if (groundRenderer == null)
            return;

        sr.sortingLayerID = groundRenderer.sortingLayerID;
        sr.sortingOrder = groundRenderer.sortingOrder + groundSortingOrderOffset;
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

    protected virtual void OnValidate()
    {
        visualSorting?.OnValidate();
    }
}

