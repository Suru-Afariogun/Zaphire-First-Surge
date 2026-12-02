using UnityEngine;

/// <summary>
/// Shared spawn logic for swapping the generic <see cref="PlayerController"/> on a prefab instance
/// for character-specific controllers (Zaphire, Bubble Blum).
/// </summary>
public static class PlayerSpawnHelper
{
    public static void ApplyPlayableControllerSwapForPrefabName(string prefabName, GameObject spawned)
    {
        if (spawned == null) return;
        TryUseZaphireControllerForZaphirePrefabs(prefabName, spawned);
        TryUseBubbleBlumControllerForBubbleBlumPrefabs(prefabName, spawned);
    }

    public static void TryUseZaphireControllerForZaphirePrefabs(string prefabName, GameObject spawned)
    {
        if (spawned == null) return;
        if (!IsZaphirePrefabName(prefabName)) return;

        if (spawned.GetComponent<ZaphirePlayerController>() != null) return;

        PlayerController baseController = spawned.GetComponent<PlayerController>();
        if (baseController == null) return;

        string json = JsonUtility.ToJson(baseController);
        int carrySlot = baseController.LocalPlayerSlot;
        baseController.enabled = false;
        Object.Destroy(baseController);
        CoopSpawnContext.PendingLocalPlayerSlot = carrySlot;
        ZaphirePlayerController zaphireController = spawned.AddComponent<ZaphirePlayerController>();
        CoopSpawnContext.PendingLocalPlayerSlot = 0;
        JsonUtility.FromJsonOverwrite(json, zaphireController);
    }

    public static bool IsZaphirePrefabName(string prefabName)
    {
        if (string.IsNullOrWhiteSpace(prefabName)) return false;
        string n = prefabName.Trim();
        return string.Equals(n, "Zaphire", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(n, "Zaphire Default", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(n, "Zaphire Default 1", System.StringComparison.OrdinalIgnoreCase)
            || n.StartsWith("Zaphire Default", System.StringComparison.OrdinalIgnoreCase);
    }

    public static void TryUseBubbleBlumControllerForBubbleBlumPrefabs(string prefabName, GameObject spawned)
    {
        if (spawned == null) return;
        if (!IsBubbleBlumPrefabName(prefabName)) return;

        if (spawned.GetComponent<BubbleBlumPlayerController>() != null) return;

        PlayerController baseController = spawned.GetComponent<PlayerController>();
        if (baseController == null) return;

        string json = JsonUtility.ToJson(baseController);
        int carrySlot = baseController.LocalPlayerSlot;
        baseController.enabled = false;
        Object.Destroy(baseController);
        CoopSpawnContext.PendingLocalPlayerSlot = carrySlot;
        BubbleBlumPlayerController bubbleBlumController = spawned.AddComponent<BubbleBlumPlayerController>();
        CoopSpawnContext.PendingLocalPlayerSlot = 0;
        JsonUtility.FromJsonOverwrite(json, bubbleBlumController);
    }

    public static bool IsBubbleBlumPrefabName(string prefabName)
    {
        if (string.IsNullOrWhiteSpace(prefabName)) return false;
        string n = prefabName.Trim();
        return string.Equals(n, "Bubble Blum", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(n, "BubbleBlum", System.StringComparison.OrdinalIgnoreCase)
            || n.IndexOf("Bubble Blum", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
