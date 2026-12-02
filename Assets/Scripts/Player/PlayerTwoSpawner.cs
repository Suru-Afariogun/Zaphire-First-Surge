using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Spawns local player 2 when a second gamepad is present (index 1). Keyboard and first pad stay on player 1.
/// Assign a spawn point and place this in gameplay scenes next to <see cref="PlayerSpawner"/>.
/// </summary>
public class PlayerTwoSpawner : MonoBehaviour
{
    [Tooltip("World position for the second local player.")]
    public Transform spawnPoint;

    [Tooltip("If set, this prefab is used instead of GameManager.GetCoopBuddyPlayerPrefabDifferentFromPrimary().")]
    public GameObject optionalBuddyPrefabOverride;

    bool _spawned;

    void Update()
    {
        if (_spawned) return;
        if (Gamepad.all.Count < 2) return;
        if (GameManager.Instance == null) return;
        if (spawnPoint == null)
        {
            Debug.LogWarning("[PlayerTwoSpawner] spawnPoint is not assigned.");
            return;
        }

        if (PlayerHealth.Instance == null)
            return;

        GameObject prefab = optionalBuddyPrefabOverride != null
            ? optionalBuddyPrefabOverride
            : GameManager.Instance.GetCoopBuddyPlayerPrefabDifferentFromPrimary();

        if (prefab == null)
        {
            Debug.LogWarning("[PlayerTwoSpawner] No buddy prefab (need 2+ entries in GameManager.playableCharacters, or assign optionalBuddyPrefabOverride).");
            return;
        }

        CoopSpawnContext.PendingLocalPlayerSlot = 1;
        GameObject spawned = Instantiate(prefab, spawnPoint.position, Quaternion.identity);
        CoopSpawnContext.PendingLocalPlayerSlot = 0;

        PlayerSpawnHelper.ApplyPlayableControllerSwapForPrefabName(prefab.name, spawned);
        _spawned = true;
        Debug.Log("[PlayerTwoSpawner] Spawned local player 2 (second gamepad).");
    }
}
