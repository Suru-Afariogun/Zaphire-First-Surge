using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

/// <summary>
/// Base class for playable character controllers.
/// Contains shared setup (references, core input map bootstrap, move vector handling, and lifecycle hooks).
/// Character-specific behavior belongs in child classes (e.g. Zaphire's PlayerController).
/// </summary>
public abstract class BasePlayerController : MonoBehaviour
{
    [Header("Co-op")]
    [Tooltip("0 = primary (keyboard + first gamepad + mouse). 1 = second local player (second gamepad only for now). Use CoopSpawnContext when spawning from code.")]
    [SerializeField] int localPlayerSlot;
    [Tooltip("Runtime slot after optional CoopSpawnContext override.")]
    public int LocalPlayerSlot => localPlayerSlot;

    [Header("References")]
    public CharacterAnimator characterAnimator;
    public Transform groundCheck;
    public LayerMask groundLayer;

    /// <summary>
    /// Ground mask plus the Wall layer (sorting / phase-through safety).
    /// Do not use this for isGrounded — Wall sides must not count as floor (see ComputeGroundedNow).
    /// </summary>
    protected LayerMask GetGroundAndWallMask()
    {
        int mask = groundLayer.value;
        int wall = LayerMask.NameToLayer("Wall");
        if (wall >= 0)
            mask |= (1 << wall);
        return mask;
    }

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
    protected Collider2D bodyColliderForBounds;
    protected Vector2 moveInput;
    protected bool isGrounded;
    protected PlayerControls controls;

    InputUser _inputUser;

    protected virtual void Awake()
    {
        if (CoopSpawnContext.PendingLocalPlayerSlot != 0)
        {
            localPlayerSlot = CoopSpawnContext.PendingLocalPlayerSlot;
            CoopSpawnContext.PendingLocalPlayerSlot = 0;
        }

        controls = new PlayerControls();
        SetupInputUserPairingForLocalSlot();
        controls.Player.Move.performed += OnMovePerformed;
        controls.Player.Move.canceled += OnMoveCanceled;
    }

    void SetupInputUserPairingForLocalSlot()
    {
        if (localPlayerSlot > 0)
        {
            if (Gamepad.all.Count > localPlayerSlot)
            {
                _inputUser = InputUser.PerformPairingWithDevice(Gamepad.all[localPlayerSlot]);
                if (_inputUser.valid)
                    _inputUser.AssociateActionsWithUser(controls.asset);
            }
            else
            {
                Debug.LogWarning($"[Input] Local slot {localPlayerSlot} requested a gamepad, but only {Gamepad.all.Count} connected. Controller will not drive this player.");
            }

            return;
        }

        // Player 1: pair keyboard/mouse and the primary gamepad together so either device works.
        if (Keyboard.current != null)
            _inputUser = InputUser.PerformPairingWithDevice(Keyboard.current);

        Gamepad pad = Gamepad.current != null ? Gamepad.current : (Gamepad.all.Count > 0 ? Gamepad.all[0] : null);
        if (!_inputUser.valid && pad != null)
            _inputUser = InputUser.PerformPairingWithDevice(pad);

        if (_inputUser.valid)
        {
            if (Mouse.current != null)
                InputUser.PerformPairingWithDevice(Mouse.current, _inputUser);
            if (pad != null && !IsDevicePaired(_inputUser, pad))
                InputUser.PerformPairingWithDevice(pad, _inputUser);

            _inputUser.AssociateActionsWithUser(controls.asset);
        }

        Debug.Log($"[Input] P1 devices: gamepads={Gamepad.all.Count}, pairedUser={_inputUser.valid}, pad={(pad != null ? pad.displayName : "none")}");
    }

    static bool IsDevicePaired(InputUser user, InputDevice device)
    {
        if (!user.valid || device == null) return false;
        for (int i = 0; i < user.pairedDevices.Count; i++)
        {
            if (user.pairedDevices[i] == device)
                return true;
        }
        return false;
    }

    protected virtual void OnDestroy()
    {
        DisposeLocalInputAndUser();
    }

    protected void DisposeLocalInputAndUser()
    {
        if (_inputUser.valid)
        {
            _inputUser.UnpairDevicesAndRemoveUser();
            _inputUser = default;
        }

        if (controls != null)
        {
            controls.Dispose();
            controls = null;
        }
    }

    protected virtual void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        if (sr == null)
            sr = GetComponentInChildren<SpriteRenderer>(true);
        if (bodyColliderForBounds == null)
            bodyColliderForBounds = GetComponent<Collider2D>();
    }

    protected virtual void FixedUpdate()
    {
        ClampToPlayableWorld();
    }

    protected virtual void LateUpdate()
    {
        ClampToPlayableWorld();
    }

    /// <summary>
    /// Stay inside the same Scene Edge / background box the camera uses (Gameoverse-style).
    /// </summary>
    protected void ClampToPlayableWorld()
    {
        if (rb == null || CameraFollow.Instance == null)
            return;

        if (bodyColliderForBounds == null)
            bodyColliderForBounds = GetComponent<Collider2D>();

        CameraFollow.Instance.ClampRigidbodyToPlayableBounds(rb, bodyColliderForBounds);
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
            int mask = GetGroundAndWallMask().value;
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
        CoopPlayerGroup.Register(this);
        controls?.Player.Enable();
    }

    protected virtual void OnDisable()
    {
        CoopPlayerGroup.Unregister(this);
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

