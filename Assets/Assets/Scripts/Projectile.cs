using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reusable projectile for player and bosses. One script for many prefabs.
/// - Adjustable damage, travel distance/time, and max of this type on screen.
/// - Optional Animator triggers (see <see cref="autoDriveAnimatorTriggers"/>); hit/destroy uses <see cref="triggerOnHit"/> only when enabled.
/// - Travel types include Straight, Wave, Bouncing, Boulder (one ground bounce + camera shake, then through ground, cull off-camera), and FallingBomb (impact fuse + circular explosion).
/// - Dissipates if it doesn't hit anything before max time (or max distance) where applicable.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Projectile : MonoBehaviour
{
    public enum ProjectileTravelType
    {
        Straight = 0,
        /// <summary>Procedural sine hop while moving horizontally (formerly named Bouncing).</summary>
        Wave = 1,
        /// <summary>
        /// Same three form variants as Wave (Low / High / Ricochet via <see cref="ProjectileBouncePattern"/>).
        /// Uses the same per-form Wave tuning for horizontal speed and optional lifetime; movement is gravity + ground contact instead of sine waves.
        /// </summary>
        Bouncing = 2,
        /// <summary>Falls, bounces from ground once (camera shake), then falls through ground and despawns when off camera.</summary>
        Boulder = 3,
        /// <summary>Falls, stops on first ground hit, plays a fuse animation, then area damage in a circle.</summary>
        FallingBomb = 4,
    }

    public enum ProjectileBouncePattern
    {
        LowForward = 0,      // LightAttack + down
        HighForward = 1,     // LightAttack + up
        RicochetReverse = 2, // LightAttack neutral/left/right
    }

    [System.Serializable]
    public struct WaveFormTuning
    {
        [Tooltip("Horizontal speed for this form while in Wave travel. 0 or negative = use global Speed.")]
        public float horizontalSpeed;
        [Tooltip("If > 0, dissipates after this many seconds while this form is active in Wave mode. 0 = use Max Lifetime on the projectile.")]
        public float waveLifetime;
        [Tooltip("Horizontal distance for one full wave cycle. 0 or negative = use Forward Bounce Wavelength (legacy).")]
        public float wavelength;
    }

    [System.Serializable]
    public struct GroundBounceFormTuning
    {
        [Tooltip("How many ground bounces (upward launches from ground) before this projectile dissipates.")]
        public int maxBounces;
        [Tooltip("Apex height (world units) used after the halving chain settles.")]
        public float settledBounceHeight;
        [Tooltip("Horizontal speed while moving between ground bounces. 0 or negative = use global Speed.")]
        public float horizontalSpeed;
    }

    [Header("Damage & Owner")]
    [Tooltip("Damage dealt when this projectile hits a valid target.")]
    public int damage = 10;
    [Tooltip("If true, damages enemies (e.g. boss). If false, damages the player.")]
    public bool isPlayerProjectile = true;
    [Tooltip("Set by spawner so this projectile ignores the shooter (e.g. boss projectile won't hit the boss).")]
    public Transform owner;
    [Tooltip("Knockback force applied when this projectile hits the player. Ignored for enemy targets.")]
    public float knockbackForceOnPlayer = 12f;
    [Tooltip("Knockback force applied when this projectile hits an enemy (e.g. boss).")]
    public float knockbackForceOnEnemy = 6f;

    [Header("Movement")]
    [Tooltip("Straight line, procedural wave along X, or gravity ground bounces.")]
    public ProjectileTravelType travelType = ProjectileTravelType.Straight;

    [Tooltip("When enabled, Wave / Bouncing travel supports all bounce forms; input/runtime can select Low/High/Ricochet per shot.")]
    public bool useAllBounceForms = true;

    [Tooltip("Fallback bounce form used when no runtime override is supplied.")]
    public ProjectileBouncePattern defaultBouncePattern = ProjectileBouncePattern.RicochetReverse;

    [Tooltip("Speed in units per second (Straight, Wave fallback, Bouncing horizontal fallback).")]
    public float speed = 15f;
    [Tooltip("Direction is set by the spawner via SetDirection or Initialize. Defaults to right.")]
    public Vector2 moveDirection = Vector2.right;
    [Tooltip("Max time in seconds before dissipating if nothing is hit. 0 = no time limit (use max distance).")]
    public float maxLifetime = 3f;
    [Tooltip("Max distance in units before dissipating. 0 = no distance limit (use max lifetime).")]
    public float maxDistance = 0f;

    [Header("Wave motion (also defaults for Bouncing settled apex when Ground Bounce settled height is 0)")]
    [Tooltip("Vertical wave amplitude for LowForward (Wave). Default settled bounce height for LowForward (Bouncing) when Ground form settled height is 0.")]
    public float lowForwardBounceHeight = 1f;
    [Tooltip("Vertical wave amplitude for HighForward (Wave). Default settled bounce height for HighForward (Bouncing) when Ground form settled height is 0.")]
    public float highForwardBounceHeight = 2f;
    [Tooltip("Default horizontal distance for one full wave cycle when per-form Wavelength is 0.")]
    public float forwardBounceWavelength = 1.25f;
    [Tooltip("Max ricochet reversals on environment hits (Wave and Bouncing Ricochet form).")]
    public int maxRicochetReversals = 12;

    [Tooltip("Per-form wave tuning (speed, optional lifetime cap, wavelength).")]
    public WaveFormTuning lowForwardWave;
    [Tooltip("Per-form wave tuning (speed, optional lifetime cap, wavelength).")]
    public WaveFormTuning highForwardWave;
    [Tooltip("Per-form wave tuning (speed, optional lifetime cap, wavelength). Ricochet ignores wavelength.")]
    public WaveFormTuning ricochetWave;

    [Header("Ground bounce (Bouncing-only physics; forms still match Wave / Ricochet)")]
    [Tooltip("Downward acceleration (units/s²) while airborne between ground contacts.")]
    public float groundBounceGravity = 45f;
    [Tooltip("Layers that count as ground for landing / bounce. Should include your floor/terrain layers.")]
    public LayerMask groundBounceLayers = ~0;
    [Tooltip("How many apexes use the halving chain: first uses half of fall from spawn, each following halving apex uses half the previous apex, then Settled Bounce Height is used.")]
    [Min(0)] public int groundBounceHalvingApexCount = 2;
    [Tooltip("Per-form max ground bounces, optional settled apex height, optional horizontal override. Settled height 0 = use corresponding Low/High Bounce Height (same as Wave for that form).")]
    public GroundBounceFormTuning lowForwardGroundBounce = new GroundBounceFormTuning { maxBounces = 12, settledBounceHeight = 0f };
    [Tooltip("Per-form max ground bounces, optional settled apex height, optional horizontal override.")]
    public GroundBounceFormTuning highForwardGroundBounce = new GroundBounceFormTuning { maxBounces = 12, settledBounceHeight = 0f };
    [Tooltip("Per-form max ground bounces, optional settled apex height (0 = fallback to Low Bounce Height), optional horizontal override. Ricochet reverses on non-ground hits.")]
    public GroundBounceFormTuning ricochetGroundBounce = new GroundBounceFormTuning { maxBounces = 12, settledBounceHeight = 0f };

    [Header("Boulder (Boulder travel)")]
    [Tooltip("Gravity (downward acceleration) for boulder first fall and pass-through fall.")]
    public float boulderGravity = 50f;
    [Tooltip("Non-trigger colliders on these layers count as ground for the first impact and the bounce. Should match your level geometry.")]
    public LayerMask boulderGroundLayers;
    [Tooltip("Horizontal world speed during boulder motion (X from facing / move direction).")]
    public float boulderHorizontalSpeed = 2f;
    [Tooltip("Height (world units) of the single bounce off the first ground contact.")]
    public float boulderBounceHeight = 2.5f;
    [Tooltip("Amplitude for CameraFollow.StartShake on first ground contact.")]
    public float boulderCameraShakeAmplitude = 0.12f;
    [Tooltip("Duration for CameraFollow.StartShake on first ground contact.")]
    public float boulderCameraShakeDuration = 0.2f;
    [Tooltip("Viewport margin past edges before boulder despawns in pass-through fall (0 = only when off screen).")]
    [Range(0f, 0.5f)] public float boulderCullingViewportMargin = 0.12f;
    [Tooltip("Damage from contact (before explosion). If 0, uses the main Damage value.")]
    public int boulderContactDamage = 0;
    [Tooltip("Camera used for culling. If unassigned, Camera.main at runtime.")]
    public Camera boulderCullingCamera;

    [Header("Falling bomb (Falling bomb travel)")]
    [Tooltip("Downward gravity while the bomb is falling to the first ground contact.")]
    public float fallingBombGravity = 50f;
    [Tooltip("Layers that stop the fall (ground).")]
    public LayerMask fallingBombGroundLayers;
    [Tooltip("Drift in world X while falling (per second). 0 = vertical fall only; otherwise uses facing sign × this value.")]
    public float fallingBombDriftX = 0f;
    [Tooltip("Time to play grounded / arm animation on the animator before the explosion (seconds).")]
    [Min(0.01f)] public float fallingBombFusePreExplosion = 0.5f;
    [Tooltip("Explosion hit radius in world units.")]
    [Min(0.05f)] public float fallingBombExplosionRadius = 2f;
    [Tooltip("If > 0, use this for explosion hit damage. If 0, use main Damage field.")]
    public int fallingBombExplosionDamage = 0;
    [Tooltip("Layer mask for explosion overlap (e.g. enemies on Enemy, player, etc.). Overlaps from two bombs in the same area are allowed; damage may be applied more than once.")]
    public LayerMask fallingBombHurtMask = ~0;
    [Tooltip("If true, explosion applies damage. If you only use VFX from events, you can still leave this on.")]
    public bool fallingBombDealsExplosionDamage = true;
    [Tooltip("If autoDriveAnimatorTriggers, this trigger is fired on first ground contact before the fuse delay (ground impact / arm).")]
    public string fallingBombGroundFuseTrigger = "OnHit";

    [Header("On-Screen Limit (per type)")]
    [Tooltip("Unique id for this projectile type (e.g. \"PlayerBullet\", \"BossBubble\"). Used to cap how many can exist at once.")]
    public string projectileTypeId = "Default";
    [Tooltip("Max number of this type allowed on screen. Player might have 3, boss 6; upgradeable later.")]
    public int maxOnScreen = 3;

    [Header("Player sorting sync")]
    [Tooltip("When true, projectile sorting follows the player SpriteRenderer instead of ground.")]
    public bool syncSpriteSortingWithPlayer = true;
    [Tooltip("Optional explicit player reference for sorting source. If empty, tries owner first, then any BasePlayerController in scene.")]
    public Transform playerSortingReference;
    [Tooltip("Added on top of the player's sorting order. Default 1 puts projectile in front of player.")]
    public int playerSortingOrderOffset = 1;

    [Header("Animation")]
    public Animator animator;
    [Tooltip("If false, this script will not set any Animator triggers. Use Animator transitions/events manually.")]
    public bool autoDriveAnimatorTriggers = false;
    [Tooltip("Animator trigger for fired state (played once at spawn).")]
    public string triggerFiredProjectile = "FiredProjectile";
    [Tooltip("Animator trigger or state for airborne (optional; can rely on transition from Fired).")]
    public string triggerAirborneProjectile = "AirborneProjectile";
    [Tooltip("Animator trigger for hit, dissipate, and destroy-delay flow (only when autoDriveAnimatorTriggers is true).")]
    public string triggerOnHit = "OnHit";
    [Tooltip("Seconds to wait after playing impact animation before destroying.")]
    public float impactDestroyDelay = 0.15f;

    [Header("Debug")]
    [Tooltip("Draws projectile trajectory lines in Scene/Game view (development only).")]
    public bool debugDrawTrajectory = false;
    [Tooltip("Color used for trajectory debug lines.")]
    public Color debugTrajectoryColor = Color.cyan;
    [Tooltip("How long each debug line segment remains visible.")]
    public float debugLineDuration = 0.35f;

    Rigidbody2D _rb;
    Collider2D _col;
    SpriteRenderer _sr;
    SpriteRenderer _playerSortingSourceRenderer;
    ContactFilter2D _castFilter;
    readonly RaycastHit2D[] _castHits = new RaycastHit2D[8];
    float _spawnTime;
    float _patternStartTime;
    float _distanceTraveled;
    bool _impacted;
    int _ricochetReversalCount;
    float _bounceHorizontalTravel;
    float _bounceBaseY;
    ProjectileBouncePattern _activeBouncePattern;
    static readonly Dictionary<string, int> s_activeCountByType = new Dictionary<string, int>();
    static bool s_warnedMissingCoreManagerForPoints;
    readonly Collider2D[] _bombExplosionBuffer = new Collider2D[32];
    // Ground bounce runtime
    float _gbVx;
    float _gbVy;
    float _gbSpawnY;
    float _gbPeakYThisArc;
    int _gbApexIndex;
    float _gbLastApexHeight;
    int _gbBouncesPerformed;
    /// <summary>Bouncing + Ricochet: straight horizontal line (no gravity) while owner holds left/right; ends after first ground hit or wall ricochet / shield bounce.</summary>
    bool _ricochetBouncingUntilFirstImpact;

    enum BoulderMotionState
    {
        FirstFall,
        RisingAfterFirstGround,
        PassThroughFall,
    }

    BoulderMotionState _boulderState;
    ContactFilter2D _boulderFilterWithGround;
    ContactFilter2D _boulderFilterNoGround;
    bool _boulderPassThroughCollisionDisabled;
    bool _boulderOriginalIsTrigger;
    bool _bombSequenceRunning;
    float _fbVx;
    float _fbVy;

    void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _col = GetComponent<Collider2D>();
        _sr = GetComponent<SpriteRenderer>();
        if (_sr == null)
            _sr = GetComponentInChildren<SpriteRenderer>(true);
        if (_rb != null)
        {
            _rb.gravityScale = 0f;
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        _castFilter = new ContactFilter2D();
        _castFilter.useTriggers = true;
        _castFilter.useLayerMask = false;
        _castFilter.useDepth = false;
        _castFilter.useNormalAngle = false;

        _boulderFilterWithGround = _castFilter;
        _boulderFilterNoGround = new ContactFilter2D();
        _boulderFilterNoGround.useTriggers = true;
        _boulderFilterNoGround.useLayerMask = true;
        _boulderFilterNoGround.SetLayerMask(MaskExcludingBoulderGround());
    }

    LayerMask GetEffectiveBoulderGround()
    {
        if (boulderGroundLayers.value != 0)
            return boulderGroundLayers;
        return groundBounceLayers;
    }

    LayerMask GetEffectiveFallingBombGround()
    {
        if (fallingBombGroundLayers.value != 0)
            return fallingBombGroundLayers;
        return groundBounceLayers;
    }

    /// <summary>When ground mask is non-zero, exclude those bits so casts pass through terrain. When zero, mask is 0 = no collider layer matches; movement is uncollided (pass-through).</summary>
    LayerMask MaskExcludingBoulderGround()
    {
        int g = GetEffectiveBoulderGround().value;
        if (g == 0)
            return 0;
        return (LayerMask)(~g);
    }

    int BoulderContactDamageOrDefault()
    {
        return boulderContactDamage > 0 ? boulderContactDamage : damage;
    }

    int FallingBombExplosionDamageOrDefault()
    {
        return fallingBombExplosionDamage > 0 ? fallingBombExplosionDamage : damage;
    }

    void OnEnable()
    {
        if (!TryRegister(projectileTypeId, maxOnScreen))
        {
            Destroy(gameObject);
            return;
        }

        _spawnTime = Time.time;
        _patternStartTime = Time.time;
        _distanceTraveled = 0f;
        _impacted = false;
        _boulderPassThroughCollisionDisabled = false;
        _boulderOriginalIsTrigger = _col != null && _col.isTrigger;
        _ricochetReversalCount = 0;
        _bounceHorizontalTravel = 0f;
        _bounceBaseY = transform.position.y;
        _activeBouncePattern = defaultBouncePattern;
        moveDirection = moveDirection.normalized;

        if (travelType == ProjectileTravelType.Bouncing)
            InitGroundBounceState();
        else
        {
            _gbVx = 0f;
            _gbVy = 0f;
        }

        if (travelType == ProjectileTravelType.Boulder)
            InitBoulderState();
        if (travelType == ProjectileTravelType.FallingBomb)
            InitFallingBombState();

        if (autoDriveAnimatorTriggers && animator != null)
        {
            SetAnimatorTriggerSafe(triggerFiredProjectile);
            SetAnimatorTriggerSafe(triggerAirborneProjectile);
        }
    }

    void SetAnimatorTriggerSafe(string triggerName)
    {
        if (animator == null || string.IsNullOrEmpty(triggerName)) return;
        for (int i = 0; i < animator.parameterCount; i++)
        {
            AnimatorControllerParameter p = animator.GetParameter(i);
            if (p.name == triggerName && p.type == AnimatorControllerParameterType.Trigger)
            {
                animator.SetTrigger(triggerName);
                return;
            }
        }
    }

    void OnDisable()
    {
        if (_boulderPassThroughCollisionDisabled && _col != null)
            _col.isTrigger = _boulderOriginalIsTrigger;
        Unregister(projectileTypeId);
    }

    /// <summary>Call after instantiate to set direction (and optionally override damage/speed). Projectile will face the same direction it is moving.</summary>
    public void SetDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.01f)
            moveDirection = direction.normalized;

        Vector3 s = transform.localScale;
        float faceX = moveDirection.x >= 0.01f ? 1f : (moveDirection.x <= -0.01f ? -1f : 1f);
        if (Mathf.Abs(moveDirection.x) < 0.01f)
            faceX = moveDirection.y >= 0f ? 1f : -1f;
        transform.localScale = new Vector3(faceX * Mathf.Abs(s.x), s.y, s.z);
    }

    /// <summary>Optional: initialize direction and optionally damage/speed for one call from spawner.</summary>
    public void Initialize(Vector2 direction, int? damageOverride = null, float? speedOverride = null)
    {
        SetDirection(direction);
        if (damageOverride.HasValue) damage = damageOverride.Value;
        if (speedOverride.HasValue) speed = speedOverride.Value;
    }

    /// <summary>
    /// Overrides bounce behavior for this spawned projectile instance.
    /// Useful when input determines bounce mode at fire time.
    /// </summary>
    public void SetBouncePattern(ProjectileBouncePattern pattern)
    {
        if (travelType != ProjectileTravelType.Wave && travelType != ProjectileTravelType.Bouncing) return;
        _activeBouncePattern = pattern;
        _patternStartTime = Time.time;
        if (travelType == ProjectileTravelType.Bouncing)
            InitGroundBounceState();
    }

    void InitGroundBounceState()
    {
        _ricochetBouncingUntilFirstImpact = travelType == ProjectileTravelType.Bouncing
            && _activeBouncePattern == ProjectileBouncePattern.RicochetReverse;

        float hSpeed = GetGroundHorizontalSpeed();
        if (_ricochetBouncingUntilFirstImpact)
        {
            float sx = moveDirection.x >= 0.01f ? 1f : (moveDirection.x <= -0.01f ? -1f : 1f);
            _gbVx = sx * hSpeed;
            _gbVy = 0f;
        }
        else
        {
            _gbVx = moveDirection.x * hSpeed;
            _gbVy = moveDirection.y * hSpeed;
        }

        _gbSpawnY = _rb != null ? _rb.position.y : transform.position.y;
        _gbPeakYThisArc = _gbSpawnY;
        _gbApexIndex = 0;
        _gbLastApexHeight = 0f;
        _gbBouncesPerformed = 0;
    }

    void InitBoulderState()
    {
        _boulderState = BoulderMotionState.FirstFall;
        _boulderFilterNoGround.SetLayerMask(MaskExcludingBoulderGround());
        if (moveDirection.sqrMagnitude < 0.0001f)
            moveDirection = Vector2.right;
        Vector2 md = moveDirection.normalized;
        float h = Mathf.Max(0.01f, boulderHorizontalSpeed);
        _gbVx = md.x * h;
        _gbVy = md.y * h;
    }

    void InitFallingBombState()
    {
        _bombSequenceRunning = false;
        if (moveDirection.sqrMagnitude < 0.0001f)
            moveDirection = Vector2.down;
        Vector2 md = moveDirection.normalized;
        _fbVx = md.x * Mathf.Abs(fallingBombDriftX);
        _fbVy = 0f;
    }

    void FixedUpdate()
    {
        if (_impacted) return;

        if (travelType == ProjectileTravelType.Bouncing)
        {
            FixedUpdateGroundBouncing();
            return;
        }

        if (travelType == ProjectileTravelType.Boulder)
        {
            FixedUpdateBoulder();
            return;
        }

        if (travelType == ProjectileTravelType.FallingBomb)
        {
            FixedUpdateFallingBomb();
            return;
        }

        float moveStep = GetEffectiveHorizontalSpeed() * Time.fixedDeltaTime;
        if (moveStep > 0f)
        {
            Vector2 startPos = _rb.position;
            Vector2 moveDelta = GetMoveDelta(moveStep);
            float castDistance = moveDelta.magnitude;
            Vector2 castDir = castDistance > 0.0001f ? moveDelta / castDistance : moveDirection;
            int hitCount = castDistance > 0.0001f ? _rb.Cast(castDir, _castFilter, _castHits, castDistance) : 0;
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hitCol = _castHits[i].collider;
                if (hitCol == null) continue;
                HandleHit(hitCol, "Rigidbody2D.Cast");
                if (_impacted) return;
            }
            if (_impacted) return;
            _rb.MovePosition(_rb.position + moveDelta);
            _distanceTraveled += castDistance;

            if (debugDrawTrajectory)
            {
                Vector2 endPos = _rb.position + moveDelta;
                Debug.DrawLine(startPos, endPos, debugTrajectoryColor, Mathf.Max(0f, debugLineDuration));
            }
        }

        if (CheckLifetimeDissipate())
            Dissipate();
    }

    void LateUpdate()
    {
        SyncSpriteSortingWithPlayer();
    }

    void SyncSpriteSortingWithPlayer()
    {
        if (!syncSpriteSortingWithPlayer || _sr == null)
            return;

        SpriteRenderer playerRenderer = GetPlayerSortingSourceRenderer();
        if (playerRenderer == null)
            return;

        _sr.sortingLayerID = playerRenderer.sortingLayerID;
        _sr.sortingOrder = playerRenderer.sortingOrder + playerSortingOrderOffset;
    }

    SpriteRenderer GetPlayerSortingSourceRenderer()
    {
        if (_playerSortingSourceRenderer != null)
            return _playerSortingSourceRenderer;

        if (playerSortingReference != null)
        {
            _playerSortingSourceRenderer = playerSortingReference.GetComponent<SpriteRenderer>();
            if (_playerSortingSourceRenderer == null)
                _playerSortingSourceRenderer = playerSortingReference.GetComponentInChildren<SpriteRenderer>(true);
            if (_playerSortingSourceRenderer != null)
                return _playerSortingSourceRenderer;
        }

        if (owner != null)
        {
            _playerSortingSourceRenderer = owner.GetComponentInParent<SpriteRenderer>();
            if (_playerSortingSourceRenderer == null)
                _playerSortingSourceRenderer = owner.GetComponentInChildren<SpriteRenderer>(true);
            if (_playerSortingSourceRenderer != null)
                return _playerSortingSourceRenderer;
        }

        BasePlayerController anyPlayer = FindFirstObjectByType<BasePlayerController>();
        if (anyPlayer != null)
        {
            _playerSortingSourceRenderer = anyPlayer.GetComponent<SpriteRenderer>();
            if (_playerSortingSourceRenderer == null)
                _playerSortingSourceRenderer = anyPlayer.GetComponentInChildren<SpriteRenderer>(true);
        }

        return _playerSortingSourceRenderer;
    }

    bool CheckLifetimeDissipate()
    {
        // Falling bombs and boulders are culled by their dedicated state flow
        // (ground/fuse/explosion for bombs, off-camera while pass-through for boulders).
        if (travelType == ProjectileTravelType.FallingBomb || travelType == ProjectileTravelType.Boulder)
            return false;

        if (travelType == ProjectileTravelType.Wave || travelType == ProjectileTravelType.Bouncing)
        {
            float cap = GetActiveWaveTuning().waveLifetime;
            if (cap > 0f && (Time.time - _patternStartTime) >= cap)
                return true;
        }

        bool timeout = maxLifetime > 0f && (Time.time - _spawnTime) >= maxLifetime;
        bool overDistance = maxDistance > 0f && _distanceTraveled >= maxDistance;
        return timeout || overDistance;
    }

    void FixedUpdateGroundBouncing()
    {
        if (!useAllBounceForms)
            _activeBouncePattern = defaultBouncePattern;

        float g = Mathf.Max(0.01f, groundBounceGravity);
        float ownerMoveX = GetOwnerHorizontalMoveInput();
        bool holdHorizontal = Mathf.Abs(ownerMoveX) > 0.1f;

        if (_ricochetBouncingUntilFirstImpact && holdHorizontal)
            _gbVy = 0f;
        else
            _gbVy -= g * Time.fixedDeltaTime;

        if (_rb.position.y > _gbPeakYThisArc)
            _gbPeakYThisArc = _rb.position.y;

        Vector2 step;
        if (_ricochetBouncingUntilFirstImpact && holdHorizontal)
            step = new Vector2(_gbVx * Time.fixedDeltaTime, 0f);
        else
            step = new Vector2(_gbVx, _gbVy) * Time.fixedDeltaTime;
        float dist = step.magnitude;
        Vector2 dir = dist > 0.0001f ? step / dist : Vector2.right;
        int hitCount = dist > 0.0001f ? _rb.Cast(dir, _castFilter, _castHits, dist) : 0;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit2D hit = _castHits[i];
            Collider2D c = hit.collider;
            if (c == null) continue;
            if (owner != null && (c.transform == owner || c.transform.IsChildOf(owner)))
                continue;

            if (TryGroundBounceResolveHit(hit))
                return;
        }

        if (_impacted) return;

        _rb.MovePosition(_rb.position + step);
        _distanceTraveled += dist;

        if (debugDrawTrajectory)
            Debug.DrawLine(_rb.position, _rb.position + step, debugTrajectoryColor, Mathf.Max(0f, debugLineDuration));

        if (CheckLifetimeDissipate())
            Dissipate();
    }

    float GetOwnerHorizontalMoveInput()
    {
        if (owner == null) return 0f;
        BasePlayerController bpc = owner.GetComponentInParent<BasePlayerController>();
        return bpc != null ? bpc.GetHorizontalMoveInput() : 0f;
    }

    bool TryGroundBounceResolveHit(RaycastHit2D hit)
    {
        Collider2D other = hit.collider;
        Vector2 hitNormal = hit.normal;

        if (TryGroundBounceDamageableHit(other, out bool consumed) && consumed)
            return true;

        if (IsGroundCollider(other))
        {
            if (_gbVy <= 0.05f)
            {
                if (_ricochetBouncingUntilFirstImpact)
                    _ricochetBouncingUntilFirstImpact = false;
                TryApplyGroundBounce(hit.point.y, hitNormal);
                return !_impacted;
            }
            return false;
        }

        if (_activeBouncePattern == ProjectileBouncePattern.RicochetReverse && Mathf.Abs(hitNormal.x) > 0.4f)
        {
            int maxReversals = Mathf.Max(1, maxRicochetReversals);
            if (_ricochetReversalCount >= maxReversals)
            {
                Dissipate();
                return true;
            }
            _ricochetReversalCount++;
            if (_ricochetBouncingUntilFirstImpact)
                _ricochetBouncingUntilFirstImpact = false;
            _gbVx = -_gbVx;
            SetDirection(new Vector2(Mathf.Sign(_gbVx), 0f));
            return true;
        }

        Dissipate();
        return true;
    }

    bool TryGroundBounceDamageableHit(Collider2D other, out bool consumed)
    {
        consumed = false;
        if (!isPlayerProjectile)
        {
            var playerHealth = other.GetComponentInParent<PlayerHealth>();
            if (playerHealth != null)
            {
                BasePlayerController pc = playerHealth.GetComponent<BasePlayerController>();
                if (pc != null && pc.OnIncomingProjectile(this, other))
                {
                    consumed = true;
                    return true;
                }
                playerHealth.TakeDamage(damage, transform.position, knockbackForceOnPlayer);
                Impact();
                consumed = true;
                return true;
            }
            return false;
        }

        var boss = other.GetComponentInParent<BubbleBlumBoss>();
        if (boss != null && boss.isBubbleShieldActive)
        {
            boss.OnShieldHitByProjectile();
            if (_ricochetBouncingUntilFirstImpact)
                _ricochetBouncingUntilFirstImpact = false;
            _gbVx = -_gbVx;
            SetDirection(new Vector2(Mathf.Sign(_gbVx), moveDirection.y));
            consumed = true;
            return true;
        }

        var damageable = other.GetComponentInParent<IPlayerDamageable>();
        if (damageable != null)
        {
            int finalDamage = damage;
            if (CoreManager.Instance != null)
            {
                float mult = Mathf.Max(0f, CoreManager.Instance.GetAttackMultiplier());
                finalDamage = Mathf.Max(1, Mathf.RoundToInt(damage * mult));
            }
            damageable.TakeDamage(finalDamage, transform.position, knockbackForceOnEnemy);
            if (CoreManager.Instance != null)
                CoreManager.Instance.AddCorePoint();
            else if (!s_warnedMissingCoreManagerForPoints)
            {
                s_warnedMissingCoreManagerForPoints = true;
                Debug.LogWarning("[Projectile] CoreManager.Instance is null, so enemy hits cannot award core points in this scene.");
            }
            Impact();
            consumed = true;
            return true;
        }

        return false;
    }

    bool IsGroundCollider(Collider2D other)
    {
        if (other == null || !other.enabled || other.isTrigger) return false;
        int mask = groundBounceLayers.value != 0 ? groundBounceLayers.value : Physics2D.DefaultRaycastLayers;
        return ((1 << other.gameObject.layer) & mask) != 0;
    }

    void TryApplyGroundBounce(float contactGroundY, Vector2 hitNormal)
    {
        GroundBounceFormTuning form = GetGroundFormTuning();
        int maxB = Mathf.Max(0, form.maxBounces);
        if (_gbBouncesPerformed >= maxB)
        {
            Dissipate();
            return;
        }

        float groundY = contactGroundY;
        float fallDist = Mathf.Max(0.01f, _gbPeakYThisArc - groundY);
        if (_gbApexIndex == 0)
            fallDist = Mathf.Max(0.01f, _gbSpawnY - groundY);

        float apexH = ComputeNextGroundApexHeight(fallDist, _gbApexIndex);
        _gbLastApexHeight = apexH;
        _gbApexIndex++;

        float grav = Mathf.Max(0.01f, groundBounceGravity);
        float v0 = Mathf.Sqrt(2f * grav * Mathf.Max(0.02f, apexH));
        _gbVy = v0;
        if (Mathf.Abs(hitNormal.y) > 0.01f)
        {
            Vector2 pos = _rb.position;
            pos.y = Mathf.Max(pos.y, groundY + 0.02f);
            _rb.MovePosition(pos);
        }

        _gbPeakYThisArc = _rb.position.y;
        _gbBouncesPerformed++;

        float hSpeed = GetGroundHorizontalSpeed();
        if (Mathf.Abs(_gbVx) < 0.01f)
            _gbVx = Mathf.Sign(moveDirection.x != 0f ? moveDirection.x : 1f) * hSpeed;
    }

    float ComputeNextGroundApexHeight(float fallDistFirstLanding, int apexIndex)
    {
        int halving = Mathf.Max(0, groundBounceHalvingApexCount);
        if (apexIndex == 0)
            return 0.5f * fallDistFirstLanding;
        if (apexIndex < halving)
            return 0.5f * Mathf.Max(0.02f, _gbLastApexHeight);
        return GetSettledGroundApexHeight();
    }

    float GetSettledGroundApexHeight()
    {
        GroundBounceFormTuning form = GetGroundFormTuning();
        if (form.settledBounceHeight > 0f)
            return Mathf.Max(0.02f, form.settledBounceHeight);

        switch (_activeBouncePattern)
        {
            case ProjectileBouncePattern.LowForward:
                return Mathf.Max(0.02f, lowForwardBounceHeight);
            case ProjectileBouncePattern.HighForward:
                return Mathf.Max(0.02f, highForwardBounceHeight);
            default:
                return Mathf.Max(0.02f,
                    ricochetGroundBounce.settledBounceHeight > 0f
                        ? ricochetGroundBounce.settledBounceHeight
                        : lowForwardBounceHeight);
        }
    }

    GroundBounceFormTuning GetGroundFormTuning()
    {
        switch (_activeBouncePattern)
        {
            case ProjectileBouncePattern.LowForward: return lowForwardGroundBounce;
            case ProjectileBouncePattern.HighForward: return highForwardGroundBounce;
            default: return ricochetGroundBounce;
        }
    }

    float GetGroundHorizontalSpeed()
    {
        float groundOverride = GetGroundFormTuning().horizontalSpeed;
        if (groundOverride > 0f)
            return groundOverride;

        float waveForm = GetActiveWaveTuning().horizontalSpeed;
        if (waveForm > 0f)
            return waveForm;

        return Mathf.Max(0.01f, speed);
    }

    WaveFormTuning GetActiveWaveTuning()
    {
        switch (_activeBouncePattern)
        {
            case ProjectileBouncePattern.LowForward: return lowForwardWave;
            case ProjectileBouncePattern.HighForward: return highForwardWave;
            default: return ricochetWave;
        }
    }

    float GetEffectiveHorizontalSpeed()
    {
        if (travelType != ProjectileTravelType.Wave)
            return speed;
        float s = GetActiveWaveTuning().horizontalSpeed;
        return s > 0f ? s : speed;
    }

    float GetEffectiveWaveWavelength()
    {
        float w = GetActiveWaveTuning().wavelength;
        return w > 0f ? w : Mathf.Max(0.1f, forwardBounceWavelength);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (travelType == ProjectileTravelType.Bouncing
            || travelType == ProjectileTravelType.Boulder
            || travelType == ProjectileTravelType.FallingBomb)
            return;
        HandleHit(other, "OnTriggerEnter2D");
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        if (travelType == ProjectileTravelType.Bouncing
            || travelType == ProjectileTravelType.Boulder
            || travelType == ProjectileTravelType.FallingBomb)
            return;
        HandleHit(collision.collider, "OnCollisionEnter2D");
    }

    void HandleHit(Collider2D other, string source)
    {
        if (_impacted) return;

        if (owner != null && (other.transform == owner || other.transform.IsChildOf(owner)))
        {
            Debug.Log($"Projectile ignored hit on owner '{other.name}'");
            return;
        }

        // Projectiles from the same shooter should pass through each other.
        // Different shooters are still allowed to collide.
        Projectile otherProjectile = other.GetComponentInParent<Projectile>();
        if (ShouldIgnoreProjectileCollision(otherProjectile))
            return;

        Debug.Log($"Projectile hit via {source} on '{other.name}' (isPlayerProjectile={isPlayerProjectile})");

        if (isPlayerProjectile)
        {
            var boss = other.GetComponentInParent<BubbleBlumBoss>();
            if (boss != null)
            {
                if (boss.isBubbleShieldActive)
                {
                    boss.OnShieldHitByProjectile();
                    moveDirection = new Vector2(-moveDirection.x, moveDirection.y).normalized;
                    Debug.Log($"Projectile bounced off shielded Boss '{boss.name}'");
                    return;
                }
            }

            var damageable = other.GetComponentInParent<IPlayerDamageable>();
            if (damageable != null)
            {
                int finalDamage = damage;
                if (CoreManager.Instance != null)
                {
                    float mult = Mathf.Max(0f, CoreManager.Instance.GetAttackMultiplier());
                    finalDamage = Mathf.Max(1, Mathf.RoundToInt(damage * mult));
                }

                damageable.TakeDamage(finalDamage, transform.position, knockbackForceOnEnemy);
                if (CoreManager.Instance != null)
                {
                    CoreManager.Instance.AddCorePoint();
                }
                else if (!s_warnedMissingCoreManagerForPoints)
                {
                    s_warnedMissingCoreManagerForPoints = true;
                    Debug.LogWarning("[Projectile] CoreManager.Instance is null, so enemy hits cannot award core points in this scene.");
                }
                Impact();
                return;
            }
        }
        else
        {
            var playerHealth = other.GetComponentInParent<PlayerHealth>();
            if (playerHealth != null)
            {
                BasePlayerController playerController = playerHealth.GetComponent<BasePlayerController>();
                if (playerController != null && playerController.OnIncomingProjectile(this, other))
                    return;

                Debug.Log($"Projectile dealing {damage} damage to Player");
                playerHealth.TakeDamage(damage, transform.position, knockbackForceOnPlayer);
                Impact();
                return;
            }
        }

        if (TryHandleWaveEnvironmentBounce(other))
            return;

        if (travelType != ProjectileTravelType.Wave || _activeBouncePattern != ProjectileBouncePattern.RicochetReverse)
            Dissipate();
    }

    bool ShouldIgnoreProjectileCollision(Projectile otherProjectile)
    {
        if (otherProjectile == null || otherProjectile == this) return false;
        if (owner == null || otherProjectile.owner == null) return false;

        return IsSameShooter(owner, otherProjectile.owner);
    }

    static bool IsSameShooter(Transform a, Transform b)
    {
        if (a == null || b == null) return false;
        if (a == b) return true;
        return a.root == b.root;
    }

    void Impact()
    {
        if (_impacted) return;
        _impacted = true;
        SetImpactTriggerSafe();
        Destroy(gameObject, impactDestroyDelay);
    }

    void Dissipate()
    {
        if (_impacted) return;
        _impacted = true;
        SetImpactTriggerSafe();
        Destroy(gameObject, impactDestroyDelay);
    }

    void SetImpactTriggerSafe()
    {
        if (!autoDriveAnimatorTriggers) return;
        SetAnimatorTriggerSafe(triggerOnHit);
    }

    Vector2 GetMoveDelta(float step)
    {
        if (travelType == ProjectileTravelType.Straight)
            return moveDirection * step;

        if (travelType != ProjectileTravelType.Wave)
            return moveDirection * step;

        if (!useAllBounceForms)
            _activeBouncePattern = defaultBouncePattern;

        if (_activeBouncePattern == ProjectileBouncePattern.RicochetReverse)
            return moveDirection * step;

        float horizontalSign = moveDirection.x >= 0f ? 1f : -1f;
        float horizontalStep = step * horizontalSign;
        _bounceHorizontalTravel += Mathf.Abs(horizontalStep);

        float wavelength = GetEffectiveWaveWavelength();
        float bounceHeight = _activeBouncePattern == ProjectileBouncePattern.HighForward
            ? Mathf.Max(0f, highForwardBounceHeight)
            : Mathf.Max(0f, lowForwardBounceHeight);
        float bouncePhase = (_bounceHorizontalTravel / wavelength) * Mathf.PI;
        float yOffset = Mathf.Abs(Mathf.Sin(bouncePhase)) * bounceHeight;
        float targetY = _bounceBaseY + yOffset;
        float deltaY = targetY - _rb.position.y;
        return new Vector2(horizontalStep, deltaY);
    }

    bool TryHandleWaveEnvironmentBounce(Collider2D other)
    {
        if (travelType != ProjectileTravelType.Wave) return false;
        if (_activeBouncePattern != ProjectileBouncePattern.RicochetReverse) return false;
        if (other == null) return false;

        int maxReversals = Mathf.Max(1, maxRicochetReversals);
        if (_ricochetReversalCount >= maxReversals)
        {
            Dissipate();
            return true;
        }

        _ricochetReversalCount++;
        moveDirection = -moveDirection;
        SetDirection(moveDirection);
        return true;
    }

    void FixedUpdateBoulder()
    {
        if (_impacted) return;

        float g = Mathf.Max(0.01f, boulderGravity);
        _gbVy -= g * Time.fixedDeltaTime;

        if (_boulderState == BoulderMotionState.RisingAfterFirstGround && _gbVy <= 0f)
            EnterBoulderPassThroughFall();

        ContactFilter2D filter = _boulderState == BoulderMotionState.PassThroughFall ? _boulderFilterNoGround : _boulderFilterWithGround;

        Vector2 step = new Vector2(_gbVx, _gbVy) * Time.fixedDeltaTime;
        float dist = step.magnitude;
        Vector2 dir = dist > 0.0001f ? step / dist : Vector2.right;
        int hitCount = dist > 0.0001f ? _rb.Cast(dir, filter, _castHits, dist) : 0;
        for (int i = 0; i < hitCount; i++)
        {
            if (TryBoulderResolveHit(_castHits[i]))
                return;
        }

        if (_impacted) return;

        _rb.MovePosition(_rb.position + step);
        _distanceTraveled += dist;

        if (debugDrawTrajectory)
            Debug.DrawLine(_rb.position - step, _rb.position, debugTrajectoryColor, Mathf.Max(0f, debugLineDuration));

        if (_boulderState == BoulderMotionState.PassThroughFall && IsBoulderOffCamera())
            Dissipate();

        if (CheckLifetimeDissipate())
            Dissipate();
    }

    bool TryBoulderResolveHit(RaycastHit2D hit)
    {
        Collider2D o = hit.collider;
        if (o == null) return false;
        if (owner != null && (o.transform == owner || o.transform.IsChildOf(owner)))
            return false;

        if (TryBoulderDamageable(o))
            return true;

        if (_boulderState == BoulderMotionState.PassThroughFall)
        {
            // After the bounce, pass through all non-damageable world/object colliders
            // so the projectile can fall out of view while remaining dangerous.
            return false;
        }

        if (IsBoulderGroundCollider(o))
        {
            if (_boulderState == BoulderMotionState.FirstFall && _gbVy < 0f)
            {
                OnBoulderFirstGround(hit.point.y);
                return true;
            }
            return false;
        }

        // Boulder is persistent: non-ground world hits should not dissipate it.
        // It keeps moving and remains dangerous until off-camera cull.
        return false;
    }

    void EnterBoulderPassThroughFall()
    {
        _boulderState = BoulderMotionState.PassThroughFall;

        if (_col == null || _boulderPassThroughCollisionDisabled)
            return;

        _boulderOriginalIsTrigger = _col.isTrigger;
        _col.isTrigger = true;
        _boulderPassThroughCollisionDisabled = true;
    }

    bool IsBoulderGroundCollider(Collider2D o)
    {
        if (o == null || !o.enabled || o.isTrigger) return false;
        int m = GetEffectiveBoulderGround().value;
        if (m == 0) return false;
        return ((1 << o.gameObject.layer) & m) != 0;
    }

    void OnBoulderFirstGround(float groundY)
    {
        if (CameraFollow.Instance != null)
            CameraFollow.Instance.StartShake(boulderCameraShakeAmplitude, boulderCameraShakeDuration);

        float grav = Mathf.Max(0.01f, boulderGravity);
        float h = Mathf.Max(0.05f, boulderBounceHeight);
        _gbVy = Mathf.Sqrt(2f * grav * h);

        Vector2 pos = _rb.position;
        pos.y = Mathf.Max(pos.y, groundY + 0.02f);
        _rb.MovePosition(pos);
        _boulderState = BoulderMotionState.RisingAfterFirstGround;
    }

    bool TryBoulderDamageable(Collider2D o)
    {
        int dmg = BoulderContactDamageOrDefault();
        if (isPlayerProjectile)
        {
            var boss = o.GetComponentInParent<BubbleBlumBoss>();
            if (boss != null && boss.isBubbleShieldActive)
            {
                boss.OnShieldHitByProjectile();
                _gbVx = -_gbVx;
                SetDirection(new Vector2(Mathf.Sign(_gbVx), moveDirection.y));
                return true;
            }

            var damageable = o.GetComponentInParent<IPlayerDamageable>();
            if (damageable != null)
            {
                int finalDamage = dmg;
                if (CoreManager.Instance != null)
                {
                    float mult = Mathf.Max(0f, CoreManager.Instance.GetAttackMultiplier());
                    finalDamage = Mathf.Max(1, Mathf.RoundToInt(dmg * mult));
                }
                damageable.TakeDamage(finalDamage, transform.position, knockbackForceOnEnemy);
                if (CoreManager.Instance != null)
                    CoreManager.Instance.AddCorePoint();
                else if (!s_warnedMissingCoreManagerForPoints)
                {
                    s_warnedMissingCoreManagerForPoints = true;
                    Debug.LogWarning("[Projectile] CoreManager.Instance is null, so enemy hits cannot award core points in this scene.");
                }
                return true;
            }
        }
        else
        {
            var playerHealth = o.GetComponentInParent<PlayerHealth>();
            if (playerHealth != null)
            {
                BasePlayerController pc = playerHealth.GetComponent<BasePlayerController>();
                if (pc != null && pc.OnIncomingProjectile(this, o))
                    return true;
                playerHealth.TakeDamage(dmg, transform.position, knockbackForceOnPlayer);
                return true;
            }
        }

        return false;
    }


    bool IsBoulderOffCamera()
    {
        Camera c = boulderCullingCamera != null ? boulderCullingCamera : Camera.main;
        if (c == null) return false;
        Vector3 vp = c.WorldToViewportPoint(_rb.position);
        float m = boulderCullingViewportMargin;
        if (vp.z < 0f) return true;
        return vp.x < -m || vp.x > 1f + m || vp.y < -m || vp.y > 1f + m;
    }

    void FixedUpdateFallingBomb()
    {
        if (_impacted || _bombSequenceRunning) return;

        float g = Mathf.Max(0.01f, fallingBombGravity);
        _fbVy -= g * Time.fixedDeltaTime;

        Vector2 p = _rb.position;
        Vector2 newP = p + new Vector2(_fbVx, _fbVy) * Time.fixedDeltaTime;
        int gMask = GetEffectiveFallingBombGround().value;
        if (gMask == 0)
            gMask = Physics2D.DefaultRaycastLayers;
        RaycastHit2D groundHit = Physics2D.Linecast(p, newP, gMask);
        if (groundHit.collider != null && !groundHit.collider.isTrigger && _fbVy <= 0.01f && groundHit.normal.y > 0.15f)
        {
            if (owner == null || (groundHit.transform != owner && !groundHit.transform.IsChildOf(owner)))
            {
                Vector2 land = groundHit.point;
                newP = new Vector2(land.x, land.y + 0.02f);
                _rb.MovePosition(newP);
                _fbVx = 0f;
                _fbVy = 0f;
                _bombSequenceRunning = true;
                StartCoroutine(FuseAndExplodeRoutine());
                return;
            }
        }

        _rb.MovePosition(newP);
        _distanceTraveled += Vector2.Distance(p, newP);

        if (CheckLifetimeDissipate())
            Dissipate();
    }

    IEnumerator FuseAndExplodeRoutine()
    {
        SetAnimatorTriggerSafe(fallingBombGroundFuseTrigger);
        yield return new WaitForSeconds(fallingBombFusePreExplosion);
        ApplyFallingBombExplosion();
        _impacted = true;
        Destroy(gameObject);
    }

    void ApplyFallingBombExplosion()
    {
        if (!fallingBombDealsExplosionDamage)
            return;

        int baseDmg = FallingBombExplosionDamageOrDefault();
        Vector2 center = _rb != null ? _rb.position : (Vector2)transform.position;
        int count = Physics2D.OverlapCircleNonAlloc(
            center,
            Mathf.Max(0.05f, fallingBombExplosionRadius),
            _bombExplosionBuffer,
            fallingBombHurtMask);

        var seen = new HashSet<Transform>();
        for (int i = 0; i < count; i++)
        {
            Collider2D c = _bombExplosionBuffer[i];
            if (c == null) continue;
            if (owner != null && (c.transform == owner || c.transform.IsChildOf(owner)))
                continue;

            if (isPlayerProjectile)
            {
                IPlayerDamageable damageable = c.GetComponentInParent<IPlayerDamageable>();
                if (damageable == null) continue;
                if (!seen.Add(c.transform.root)) continue;
                int finalDmg = baseDmg;
                if (CoreManager.Instance != null)
                {
                    float mult = Mathf.Max(0f, CoreManager.Instance.GetAttackMultiplier());
                    finalDmg = Mathf.Max(1, Mathf.RoundToInt(baseDmg * mult));
                }
                damageable.TakeDamage(finalDmg, center, knockbackForceOnEnemy);
                if (CoreManager.Instance != null)
                    CoreManager.Instance.AddCorePoint();
            }
            else
            {
                PlayerHealth playerHealth = c.GetComponentInParent<PlayerHealth>();
                if (playerHealth == null) continue;
                if (!seen.Add(playerHealth.transform.root)) continue;
                playerHealth.TakeDamage(baseDmg, center, knockbackForceOnPlayer);
            }
        }
    }

    static bool TryRegister(string typeId, int maxOnScreen)
    {
        if (string.IsNullOrEmpty(typeId)) return true;
        if (!s_activeCountByType.ContainsKey(typeId))
            s_activeCountByType[typeId] = 0;
        if (s_activeCountByType[typeId] >= maxOnScreen)
            return false;
        s_activeCountByType[typeId]++;
        return true;
    }

    static void Unregister(string typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return;
        if (s_activeCountByType.ContainsKey(typeId) && s_activeCountByType[typeId] > 0)
            s_activeCountByType[typeId]--;
    }

    /// <summary>Current number of active projectiles of this type (for UI or upgrades).</summary>
    public static int GetActiveCount(string typeId)
    {
        return s_activeCountByType.TryGetValue(typeId, out int c) ? c : 0;
    }
}
