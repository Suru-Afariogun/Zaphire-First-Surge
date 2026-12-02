using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Flattens jagged auto-PolygonCollider2D boss-room platforms inside the playable arena
/// so slides can travel wall-to-wall without snagging on bevels / duplicate lips.
/// </summary>
[DefaultExecutionOrder(-200)]
public sealed class BossArenaFloorSmooth : MonoBehaviour
{
    [Tooltip("Inclusive playable X range (inside scene edges / walls).")]
    public float arenaMinX = 347f;
    public float arenaMaxX = 419f;

    [Tooltip("Extra inset so the flat floor stops just inside the walls.")]
    public float wallInset = 0.35f;

    [Tooltip("Disable jagged PolygonCollider2D platforms that overlap the arena.")]
    public bool disableJaggedPlatformColliders = true;

    [Tooltip("Raise / stretch the wide invisible 'platform' box into one flat walkable strip.")]
    public bool rebuildFlatFloorCollider = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureInBossBubbleBlumScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.name))
            return;
        if (scene.name.IndexOf("Bubble Blum", System.StringComparison.OrdinalIgnoreCase) < 0)
            return;

        GameObject ground = GameObject.Find("Ground");
        if (ground == null)
            return;
        if (ground.GetComponent<BossArenaFloorSmooth>() == null)
            ground.AddComponent<BossArenaFloorSmooth>();
    }

    void Awake()
    {
        SmoothArenaFloor();
    }

    void SmoothArenaFloor()
    {
        float minX = arenaMinX + wallInset;
        float maxX = arenaMaxX - wallInset;
        if (maxX <= minX + 0.5f)
            return;

        float targetTopY = float.NegativeInfinity;
        var polygons = GetComponentsInChildren<PolygonCollider2D>(true);
        for (int i = 0; i < polygons.Length; i++)
        {
            PolygonCollider2D poly = polygons[i];
            if (poly == null || !poly.enabled)
                continue;
            if (!OverlapsArenaX(poly.bounds, minX, maxX))
                continue;

            targetTopY = Mathf.Max(targetTopY, poly.bounds.max.y);

            if (disableJaggedPlatformColliders)
                poly.enabled = false;
        }

        // Also consider sprite tops so we don't sink under the art.
        var sprites = GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < sprites.Length; i++)
        {
            SpriteRenderer sr = sprites[i];
            if (sr == null || !sr.enabled)
                continue;
            if (sr.gameObject.name.IndexOf("boss room platform", System.StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            if (!OverlapsArenaX(sr.bounds, minX, maxX))
                continue;
            targetTopY = Mathf.Max(targetTopY, sr.bounds.max.y);
        }

        if (!rebuildFlatFloorCollider || float.IsNegativeInfinity(targetTopY))
            return;

        Transform flatTf = transform.Find("platform");
        GameObject flatGo = flatTf != null ? flatTf.gameObject : null;
        if (flatGo == null)
        {
            flatGo = new GameObject("platform");
            flatGo.layer = LayerMask.NameToLayer("Ground");
            if (flatGo.layer < 0) flatGo.layer = gameObject.layer;
            flatGo.tag = "Ground";
            flatGo.transform.SetParent(transform, false);
        }

        flatGo.tag = "Ground";
        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer >= 0)
            flatGo.layer = groundLayer;

        // Hide the old near-invisible stretched sprite so only art platforms show.
        var flatSr = flatGo.GetComponent<SpriteRenderer>();
        if (flatSr != null)
            flatSr.enabled = false;

        var rb2d = flatGo.GetComponent<Rigidbody2D>();
        if (rb2d == null)
            rb2d = flatGo.AddComponent<Rigidbody2D>();
        rb2d.bodyType = RigidbodyType2D.Kinematic;
        rb2d.simulated = true;
        rb2d.gravityScale = 0f;
        rb2d.constraints = RigidbodyConstraints2D.FreezeAll;

        var box = flatGo.GetComponent<BoxCollider2D>();
        if (box == null)
            box = flatGo.AddComponent<BoxCollider2D>();
        box.enabled = true;
        box.isTrigger = false;
        box.autoTiling = false;

        float width = maxX - minX;
        float height = 2.5f;
        float centerX = (minX + maxX) * 0.5f;
        float centerY = targetTopY - height * 0.5f;

        flatGo.transform.localScale = Vector3.one;
        flatGo.transform.position = new Vector3(centerX, centerY, 0f);
        box.offset = Vector2.zero;
        box.size = new Vector2(width, height);

        Debug.Log($"[BossArenaFloorSmooth] Flat floor top={targetTopY:F3} x=[{minX:F1},{maxX:F1}]");
    }

    static bool OverlapsArenaX(Bounds b, float minX, float maxX)
    {
        return b.max.x >= minX && b.min.x <= maxX;
    }
}
