using UnityEngine;

/// <summary>
/// Spawns and manages one active shield visual prefab as a child.
/// </summary>
public class ShieldSpawner : MonoBehaviour
{
    [Tooltip("Optional parent for spawned shield visuals. Defaults to this transform.")]
    public Transform shieldParent;

    [Tooltip("Local position offset applied to spawned shield visuals.")]
    public Vector3 localOffset = Vector3.zero;

    [Tooltip("If true, spawned shield SpriteRenderers are forced to render above owner sprites.")]
    public bool forceRenderAboveOwner = true;

    [Tooltip("Sorting order offset relative to the highest owner SpriteRenderer.")]
    public int sortingOrderOffset = 1;

    GameObject _activeShieldInstance;

    public GameObject SpawnShield(GameObject shieldPrefab)
    {
        DespawnShield();
        if (shieldPrefab == null) return null;

        Transform parent = shieldParent != null ? shieldParent : transform;
        _activeShieldInstance = Instantiate(shieldPrefab, parent);
        _activeShieldInstance.transform.localPosition = localOffset;
        _activeShieldInstance.name = shieldPrefab.name + " (instance)";
        if (forceRenderAboveOwner)
            ForceShieldRenderAboveOwner();
        return _activeShieldInstance;
    }

    public void DespawnShield()
    {
        if (_activeShieldInstance == null) return;
        Destroy(_activeShieldInstance);
        _activeShieldInstance = null;
    }

    void ForceShieldRenderAboveOwner()
    {
        if (_activeShieldInstance == null) return;

        SpriteRenderer[] ownerRenderers = GetComponentsInParent<SpriteRenderer>(true);
        SpriteRenderer[] shieldRenderers = _activeShieldInstance.GetComponentsInChildren<SpriteRenderer>(true);
        if (shieldRenderers == null || shieldRenderers.Length == 0) return;

        int maxOwnerOrder = int.MinValue;
        string ownerLayer = null;
        for (int i = 0; i < ownerRenderers.Length; i++)
        {
            SpriteRenderer r = ownerRenderers[i];
            if (r == null) continue;
            if (r.sortingOrder > maxOwnerOrder)
                maxOwnerOrder = r.sortingOrder;
            if (ownerLayer == null)
                ownerLayer = r.sortingLayerName;
        }

        if (maxOwnerOrder == int.MinValue)
            maxOwnerOrder = 0;

        int targetOrder = maxOwnerOrder + Mathf.Max(0, sortingOrderOffset);
        for (int i = 0; i < shieldRenderers.Length; i++)
        {
            SpriteRenderer r = shieldRenderers[i];
            if (r == null) continue;
            if (!string.IsNullOrEmpty(ownerLayer))
                r.sortingLayerName = ownerLayer;
            r.sortingOrder = targetOrder;
        }
    }
}
