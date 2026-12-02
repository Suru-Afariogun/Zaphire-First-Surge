using UnityEngine;

public class PlayerSpawner : MonoBehaviour
{
    public static PlayerSpawner Instance { get; private set; }

    public Transform spawnPoint;

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Start()
    {
        SpawnPlayerFromGameManagerSelection();
    }

    /// <summary>
    /// Destroys the current player and spawns the prefab matching <see cref="GameManager.GetSelectedPlayerPrefab"/>.
    /// Used after combat style / character cycling so the active character actually changes.
    /// </summary>
    public void RespawnForCurrentSelection()
    {
        if (spawnPoint == null)
        {
            Debug.LogWarning("[PlayerSpawner] No spawn point; cannot respawn player.");
            return;
        }

        if (GameManager.Instance == null)
        {
            Debug.LogWarning("[PlayerSpawner] GameManager missing; cannot respawn player.");
            return;
        }

        GameObject existing = null;
        if (PlayerHealth.Instance != null)
            existing = PlayerHealth.Instance.gameObject;
        else
            existing = GameObject.FindWithTag("Player");

        if (existing != null)
            DestroyImmediate(existing);

        SpawnPlayerFromGameManagerSelection();

        if (CameraFollow.Instance != null)
            CameraFollow.Instance.target = null;
    }

    void SpawnPlayerFromGameManagerSelection()
    {
        if (GameManager.Instance == null)
        {
            Debug.LogError("GameManager.Instance is null! Make sure a GameManager GameObject exists in the scene.");
            return;
        }

        if (spawnPoint == null)
        {
            Debug.LogError("[PlayerSpawner] spawnPoint is not assigned.");
            return;
        }

        GameObject prefab = GameManager.Instance.GetSelectedPlayerPrefab();

        if (prefab != null)
        {
            GameObject spawned = Instantiate(prefab, spawnPoint.position, Quaternion.identity);
            PlayerSpawnHelper.ApplyPlayableControllerSwapForPrefabName(prefab.name, spawned);
        }
        else
        {
            Debug.LogError("No player prefab found to spawn! Assign GameManager.playableCharacters (or legacy CombatStylePrefabs).");
        }
    }

}
