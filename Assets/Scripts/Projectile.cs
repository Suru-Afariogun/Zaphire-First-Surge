using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reusable projectile for player and bosses. One script for many prefabs.
/// - Adjustable damage, travel distance/time, and max of this type on screen.
/// - Optional Animator triggers (see <see cref="autoDriveAnimatorTriggers"/>); hit/destroy uses <see cref="triggerOnHit"/> only when enabled.
/// - Dissipates if it doesn't hit anything before max time (or max distance).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Projectile : MonoBehaviour
{
    public enum ProjectileTravelType
    {
        Straight = 0,
        Bouncing = 1,
    }

    public enum ProjectileBouncePattern
    {
        LowForward = 0,      // LightAttack + down
        HighForward = 1,     // LightAttack + up
        RicochetReverse = 2, // LightAttack neutral/left/right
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
    [Tooltip("How this projectile moves. Straight or bouncing.")]
    public ProjectileTravelType travelType = ProjectileTravelType.Straight;

    [Tooltip("When enabled, this bouncing projectile supports all bounce forms; input/runtime can select Low/High/Ricochet per shot.")]
    public bool useAllBounceForms = true;

    [Tooltip("Fallback bounce form used when no runtime override is supplied.")]
    public ProjectileBouncePattern defaultBouncePattern = ProjectileBouncePattern.RicochetReverse;

    [Tooltip("Speed in units per second.")]
    public float speed = 15f;
    [Tooltip("Direction is set by the spawner via SetDirection or Initialize. Defaults to right.")]
    public Vector2 moveDirection = Vector2.right;
    [Tooltip("Max time in seconds before dissipating if nothing is hit. 0 = no time limit (use max distance).")]
    public float maxLifetime = 3f;
    [Tooltip("Max distance in units before dissipating. 0 = no distance limit (use max lifetime).")]
    public float maxDistance = 0f;

    [Header("Bounce Settings")]
    [Tooltip("Bounce height used for LowForward mode.")]
    public float lowForwardBounceHeight = 1f;
    [Tooltip("Bounce height used for HighForward mode.")]
    public float highForwardBounceHeight = 2f;
    [Tooltip("Distance between bounce peaks for forward-bounce modes.")]
    public float forwardBounceWavelength = 1.25f;
    [Tooltip("Max number of ricochet reversals for RicochetReverse mode.")]
    public int maxRicochetReversals = 12;

    [Header("On-Screen Limit (per type)")]
    [Tooltip("Unique id for this projectile type (e.g. \"PlayerBullet\", \"BossBubble\"). Used to cap how many can exist at once.")]
    public string projectileTypeId = "Default";
    [Tooltip("Max number of this type allowed on screen. Player might have 3, boss 6; upgradeable later.")]
    public int maxOnScreen = 3;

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

    private Rigidbody2D _rb;
    private ContactFilter2D _castFilter;
    private readonly RaycastHit2D[] _castHits = new RaycastHit2D[8];
    private float _spawnTime;
    private float _distanceTraveled;
    private bool _impacted;
    private int _ricochetReversalCount;
    private float _bounceHorizontalTravel;
    private float _bounceBaseY;
    private ProjectileBouncePattern _activeBouncePattern;
    private static Dictionary<string, int> s_activeCountByType = new Dictionary<string, int>();
    private static bool s_warnedMissingCoreManagerForPoints;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        if (_rb != null)
        {
            _rb.gravityScale = 0f;
            // Fast projectiles can tunnel through colliders at high speeds.
            // Continuous mode + explicit cast below makes hit detection reliable.
            _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        _castFilter = new ContactFilter2D();
        _castFilter.useTriggers = true;
        _castFilter.useLayerMask = false;
        _castFilter.useDepth = false;
        _castFilter.useNormalAngle = false;
    }

    private void OnEnable()
    {
        if (!TryRegister(projectileTypeId, maxOnScreen))
        {
            Destroy(gameObject);
            return;
        }

        _spawnTime = Time.time;
        _distanceTraveled = 0f;
        _impacted = false;
        _ricochetReversalCount = 0;
        _bounceHorizontalTravel = 0f;
        _bounceBaseY = transform.position.y;
        _activeBouncePattern = defaultBouncePattern;
        moveDirection = moveDirection.normalized;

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
            var p = animator.GetParameter(i);
            if (p.name == triggerName && p.type == AnimatorControllerParameterType.Trigger)
            {
                animator.SetTrigger(triggerName);
                return;
            }
        }
    }

    private void OnDisable()
    {
        Unregister(projectileTypeId);
    }

    /// <summary>Call after instantiate to set direction (and optionally override damage/speed). Projectile will face the same direction it is moving.</summary>
    public void SetDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.01f)
            moveDirection = direction.normalized;

        // Face the same direction as the shooter (projectile faces its movement direction)
        Vector3 s = transform.localScale;
        float faceX = moveDirection.x >= 0.01f ? 1f : (moveDirection.x <= -0.01f ? -1f : 1f);
        if (Mathf.Abs(moveDirection.x) < 0.01f)
            faceX = moveDirection.y >= 0f ? 1f : -1f; // mostly vertical: use up/down for facing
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
        if (travelType != ProjectileTravelType.Bouncing) return;
        _activeBouncePattern = pattern;
    }

    private void FixedUpdate()
    {
        if (_impacted) return;

        float moveStep = speed * Time.fixedDeltaTime;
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

        bool timeout = maxLifetime > 0f && (Time.time - _spawnTime) >= maxLifetime;
        bool overDistance = maxDistance > 0f && _distanceTraveled >= maxDistance;
        if (timeout || overDistance)
            Dissipate();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleHit(other, "OnTriggerEnter2D");
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        HandleHit(collision.collider, "OnCollisionEnter2D");
    }

    private void HandleHit(Collider2D other, string source)
    {
        if (_impacted) return;

        // Ignore the owner (e.g. boss projectile must not hit the boss when it spawns inside their collider)
        if (owner != null && (other.transform == owner || other.transform.IsChildOf(owner)))
        {
            Debug.Log($"Projectile ignored hit on owner '{other.name}'");
            return;
        }

        Debug.Log($"Projectile hit via {source} on '{other.name}' (isPlayerProjectile={isPlayerProjectile})");

        if (isPlayerProjectile)
        {
            var boss = other.GetComponentInParent<BubbleBlumBoss>();
            if (boss != null)
            {
                // If Bubble Blum's bubble shield is active (slam pattern), projectiles hit the shield:
                // - They bounce off
                // - They don't damage the boss
                // - They count toward breaking the shield early
                if (boss.isBubbleShieldActive)
                {
                    boss.OnShieldHitByProjectile();
                    // Reflect horizontally away from the boss for a simple bounce effect
                    moveDirection = new Vector2(-moveDirection.x, moveDirection.y).normalized;
                    Debug.Log($"Projectile bounced off shielded Boss '{boss.name}'");
                    return;
                }
            }

            // Generic enemy damage path (works for BubbleBlumBoss and any future enemy implementing IPlayerDamageable).
            var damageable = other.GetComponentInParent<IPlayerDamageable>();
            if (damageable != null)
            {
                // Apply player's current attack multipliers (Power Gear, Core Burst, weakened state).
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

        if (TryHandleEnvironmentBounce(other))
            return;

        // Non-bouncing projectiles dissipate when colliding with non-target colliders.
        if (travelType != ProjectileTravelType.Bouncing || _activeBouncePattern != ProjectileBouncePattern.RicochetReverse)
            Dissipate();
    }

    private void Impact()
    {
        if (_impacted) return;
        _impacted = true;
        SetImpactTriggerSafe();
        Destroy(gameObject, impactDestroyDelay);
    }

    private void Dissipate()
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
        if (travelType != ProjectileTravelType.Bouncing)
            return moveDirection * step;

        if (!useAllBounceForms)
            _activeBouncePattern = defaultBouncePattern;

        if (_activeBouncePattern == ProjectileBouncePattern.RicochetReverse)
            return moveDirection * step;

        // Forward bounce modes: keep forward horizontal travel and add procedural vertical hop.
        float horizontalSign = moveDirection.x >= 0f ? 1f : -1f;
        float horizontalStep = step * horizontalSign;
        _bounceHorizontalTravel += Mathf.Abs(horizontalStep);

        float wavelength = Mathf.Max(0.1f, forwardBounceWavelength);
        float bounceHeight = _activeBouncePattern == ProjectileBouncePattern.HighForward
            ? Mathf.Max(0f, highForwardBounceHeight)
            : Mathf.Max(0f, lowForwardBounceHeight);
        float bouncePhase = (_bounceHorizontalTravel / wavelength) * Mathf.PI;
        float yOffset = Mathf.Abs(Mathf.Sin(bouncePhase)) * bounceHeight;
        float targetY = _bounceBaseY + yOffset;
        float deltaY = targetY - _rb.position.y;
        return new Vector2(horizontalStep, deltaY);
    }

    bool TryHandleEnvironmentBounce(Collider2D other)
    {
        if (travelType != ProjectileTravelType.Bouncing) return false;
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

    // --- Static limit per type ---
    private static bool TryRegister(string typeId, int maxOnScreen)
    {
        if (string.IsNullOrEmpty(typeId)) return true;
        if (!s_activeCountByType.ContainsKey(typeId))
            s_activeCountByType[typeId] = 0;
        if (s_activeCountByType[typeId] >= maxOnScreen)
            return false;
        s_activeCountByType[typeId]++;
        return true;
    }

    private static void Unregister(string typeId)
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
