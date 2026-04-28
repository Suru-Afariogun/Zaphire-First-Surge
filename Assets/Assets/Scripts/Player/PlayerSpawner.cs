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
            TryUseZaphireControllerForZaphirePrefabs(prefab.name, spawned);
            TryUseBubbleBlumControllerForBubbleBlumPrefabs(prefab.name, spawned);
        }
        else
        {
            Debug.LogError("No player prefab found to spawn! Assign GameManager.playableCharacters (or legacy CombatStylePrefabs).");
        }
    }

    void TryUseZaphireControllerForZaphirePrefabs(string prefabName, GameObject spawned)
    {
        if (spawned == null) return;
        if (!IsZaphirePrefabName(prefabName)) return;

        if (spawned.GetComponent<ZaphirePlayerController>() != null) return;

        PlayerController baseController = spawned.GetComponent<PlayerController>();
        if (baseController == null) return;

        ZaphirePlayerController zaphireController = spawned.AddComponent<ZaphirePlayerController>();
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(baseController), zaphireController);

        baseController.enabled = false;
        Destroy(baseController);
    }

    bool IsZaphirePrefabName(string prefabName)
    {
        return string.Equals(prefabName, "Zaphire", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(prefabName, "Zaphire Default", System.StringComparison.OrdinalIgnoreCase);
    }

    void TryUseBubbleBlumControllerForBubbleBlumPrefabs(string prefabName, GameObject spawned)
    {
        if (spawned == null) return;
        if (!IsBubbleBlumPrefabName(prefabName)) return;

        if (spawned.GetComponent<BubbleBlumPlayerController>() != null) return;

        PlayerController baseController = spawned.GetComponent<PlayerController>();
        if (baseController == null) return;

        BubbleBlumPlayerController bubbleBlumController = spawned.AddComponent<BubbleBlumPlayerController>();
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(baseController), bubbleBlumController);

        baseController.enabled = false;
        Destroy(baseController);
    }

    bool IsBubbleBlumPrefabName(string prefabName)
    {
        if (string.IsNullOrWhiteSpace(prefabName)) return false;
        string n = prefabName.Trim();
        return string.Equals(n, "Bubble Blum", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(n, "BubbleBlum", System.StringComparison.OrdinalIgnoreCase)
            || n.IndexOf("Bubble Blum", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
