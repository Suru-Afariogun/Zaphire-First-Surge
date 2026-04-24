using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Simple 2D camera follow for the player.
/// Attach this to the Main Camera and assign the player Transform.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    public static CameraFollow Instance;
    [Header("Target")]
    [Tooltip("The transform the camera should follow (e.g. the player).")]
    public Transform target;

    [Header("Offset")]
    [Tooltip("Offset from the target position. For 2D, usually (0, 0, -10).")]
    public Vector3 offset = new Vector3(0f, 0f, -10f);

    [Header("Smoothing")]
    [Tooltip("How quickly the camera catches up to the target. 0 = instant.")]
    public float smoothTime = 0.15f;

    [Header("Screen Shake")]
    [Tooltip("Default duration (seconds) for a small camera shake.")]
    public float smallShakeDuration = 0.15f;
    [Tooltip("Default amplitude for a small camera shake (position offset magnitude).")]
    public float smallShakeAmplitude = 0.1f;

    [Header("Window / Resolution")]
    [Tooltip("When the window is resized, scale the game view to fit while keeping aspect ratio (letterboxing).")]
    public bool scaleViewportWithWindow = true;
    [Tooltip("Target aspect ratio (width/height). 16:9 ≈ 1.78.")]
    public float targetAspectRatio = 16f / 9f;

    [Header("Test room — background bounds")]
    [Tooltip("When the active scene name matches, apply clamp + edge freeze (see below).")]
    public string testRoomSceneName = "Test room";

    [Tooltip("SpriteRenderer, Collider2D, or Renderer whose world bounds define the playable art. Assign on the Test room camera.")]
    public Component backgroundBoundsSource;

    [Tooltip("Camera view must stay inside this rect; player follow is clamped so the orthographic frustum does not show past the art.")]
    public bool clampCameraViewToBackgroundBounds = true;

    [Tooltip("When the player is this close (world units) to any edge of the background, camera follow pauses at its current position.")]
    public float edgeFreezeDistance = 2.5f;

    [Tooltip("Follow resumes when the player is farther than this from every edge (must be greater than edge freeze distance).")]
    public float edgeResumeDistance = 5f;

    private Vector3 _velocity;
    private int _lastScreenWidth;
    private int _lastScreenHeight;
    private float _shakeTimeRemaining = 0f;
    private float _shakeTotalDuration = 0f;
    private float _shakeAmplitude = 0f;
    private Vector3 _shakeOffset = Vector3.zero;

    private bool _followFrozen;
    private Vector2 _frozenCamBaseXY;

    void Awake()
    {
        if (Instance == null)
            Instance = this;
        else if (Instance != this)
            Destroy(gameObject);
    }

    void Start()
    {
        TryFindTarget();
        ApplyViewportScale();
        _lastScreenWidth = Screen.width;
        _lastScreenHeight = Screen.height;
    }

    void Update()
    {
        if (scaleViewportWithWindow && (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight))
        {
            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;
            ApplyViewportScale();
        }
    }

    void LateUpdate()
    {
        if (target == null)
        {
            TryFindTarget();
            if (target == null) return;
        }

        Vector3 baseDesired = target.position + offset;

        if (_shakeTimeRemaining > 0f)
        {
            _shakeTimeRemaining -= Time.deltaTime;
            float t = _shakeTotalDuration > 0f ? (_shakeTimeRemaining / _shakeTotalDuration) : 0f;
            float currentAmp = _shakeAmplitude * t;
            _shakeOffset = Random.insideUnitSphere * currentAmp;
            _shakeOffset.z = 0f;
        }
        else
        {
            _shakeOffset = Vector3.zero;
        }

        Camera cam = GetComponent<Camera>();
        bool testRoom = IsTestRoom();
        Bounds bg = default;
        bool haveBounds = testRoom && TryGetBackgroundBounds(out bg) && backgroundBoundsSource != null;

        if (!testRoom || !haveBounds)
            _followFrozen = false;

        float distToEdge = -1f;
        if (haveBounds && target != null)
            distToEdge = DistanceInsideBoundsToNearestEdge(target.position, bg);

        if (haveBounds && distToEdge >= 0f)
        {
            if (!_followFrozen)
            {
                if (distToEdge < edgeFreezeDistance)
                {
                    _followFrozen = true;
                    _frozenCamBaseXY = new Vector2(
                        transform.position.x - _shakeOffset.x,
                        transform.position.y - _shakeOffset.y);
                }
            }
            else if (distToEdge > edgeResumeDistance)
            {
                _followFrozen = false;
                _velocity = Vector3.zero;
            }
        }

        Vector3 desiredWithShake = baseDesired + _shakeOffset;

        if (_followFrozen && haveBounds && cam != null && cam.orthographic)
        {
            Vector3 p = new Vector3(_frozenCamBaseXY.x + _shakeOffset.x, _frozenCamBaseXY.y + _shakeOffset.y, desiredWithShake.z);
            p = ClampCameraCenterToBackground(p, bg, cam);
            transform.position = p;
            return;
        }

        Vector3 toReach = desiredWithShake;
        if (haveBounds && cam != null && cam.orthographic && clampCameraViewToBackgroundBounds)
            toReach = ClampCameraCenterToBackground(toReach, bg, cam);

        if (smoothTime <= 0f)
            transform.position = toReach;
        else
            transform.position = Vector3.SmoothDamp(transform.position, toReach, ref _velocity, smoothTime);

        if (haveBounds && cam != null && cam.orthographic && clampCameraViewToBackgroundBounds)
            transform.position = ClampCameraCenterToBackground(transform.position, bg, cam);
    }

    bool IsTestRoom()
    {
        return string.Equals(SceneManager.GetActiveScene().name, testRoomSceneName, System.StringComparison.Ordinal);
    }

    bool TryGetBackgroundBounds(out Bounds bounds)
    {
        bounds = default;
        if (backgroundBoundsSource == null) return false;

        if (backgroundBoundsSource is SpriteRenderer sr)
        {
            bounds = sr.bounds;
            return true;
        }
        if (backgroundBoundsSource is Renderer r)
        {
            bounds = r.bounds;
            return true;
        }
        if (backgroundBoundsSource is Collider2D c2)
        {
            bounds = c2.bounds;
            return true;
        }
        if (backgroundBoundsSource is Collider c3)
        {
            bounds = c3.bounds;
            return true;
        }
        return false;
    }

    /// <summary>Minimum distance from point to any side of the axis-aligned bounds (inside = positive; outside corners can be negative).</summary>
    static float DistanceInsideBoundsToNearestEdge(Vector3 point, Bounds b)
    {
        float dx = Mathf.Min(point.x - b.min.x, b.max.x - point.x);
        float dy = Mathf.Min(point.y - b.min.y, b.max.y - point.y);
        return Mathf.Min(dx, dy);
    }

    static Vector3 ClampCameraCenterToBackground(Vector3 cameraCenter, Bounds worldBounds, Camera cam)
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        float minX = worldBounds.min.x + halfW;
        float maxX = worldBounds.max.x - halfW;
        float minY = worldBounds.min.y + halfH;
        float maxY = worldBounds.max.y - halfH;
        if (minX > maxX)
        {
            float m = (worldBounds.min.x + worldBounds.max.x) * 0.5f;
            minX = maxX = m;
        }
        if (minY > maxY)
        {
            float m = (worldBounds.min.y + worldBounds.max.y) * 0.5f;
            minY = maxY = m;
        }
        cameraCenter.x = Mathf.Clamp(cameraCenter.x, minX, maxX);
        cameraCenter.y = Mathf.Clamp(cameraCenter.y, minY, maxY);
        return cameraCenter;
    }

    void OnValidate()
    {
        if (edgeResumeDistance <= edgeFreezeDistance)
            edgeResumeDistance = edgeFreezeDistance + 0.5f;
    }

    /// <summary>
    /// Sets the camera viewport rect so the game scales with the window while keeping aspect ratio (letterboxing).
    /// </summary>
    void ApplyViewportScale()
    {
        var cam = GetComponent<Camera>();
        if (cam == null) return;

        if (!scaleViewportWithWindow || Screen.width <= 0 || Screen.height <= 0)
        {
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            return;
        }

        float currentAspect = Screen.width / (float)Screen.height;
        float w, h;
        if (currentAspect >= targetAspectRatio)
        {
            h = 1f;
            w = targetAspectRatio / currentAspect;
        }
        else
        {
            w = 1f;
            h = currentAspect / targetAspectRatio;
        }
        float x = (1f - w) * 0.5f;
        float y = (1f - h) * 0.5f;
        cam.rect = new Rect(x, y, w, h);
    }

    /// <summary>
    /// Automatically finds the player instance spawned by GameManager/PlayerSpawner.
    /// Prefers PlayerHealth.Instance (whichever prefab was chosen), falls back to tag \"Player\".
    /// </summary>
    void TryFindTarget()
    {
        if (target != null) return;

        if (PlayerHealth.Instance != null)
        {
            target = PlayerHealth.Instance.transform;
            return;
        }

        GameObject p = GameObject.FindWithTag("Player");
        if (p != null)
            target = p.transform;
    }

    /// <summary>
    /// Starts a small default screen shake (used for core start/end feedback).
    /// </summary>
    public void ShakeSmall()
    {
        StartShake(smallShakeAmplitude, smallShakeDuration);
    }

    /// <summary>
    /// Starts a shake with custom amplitude and duration.
    /// </summary>
    public void StartShake(float amplitude, float duration)
    {
        _shakeAmplitude = Mathf.Max(_shakeAmplitude, Mathf.Abs(amplitude));
        _shakeTotalDuration = Mathf.Max(_shakeTotalDuration, duration);
        _shakeTimeRemaining = Mathf.Max(_shakeTimeRemaining, duration);
    }
}
