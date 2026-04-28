using UnityEngine;

/// <summary>
/// Central registry for per-character HUD skins (life/core/power sprites).
/// Keeps HUD presentation separate from gameplay systems.
/// </summary>
public class CharacterHUDSkinManager : MonoBehaviour
{
    public static CharacterHUDSkinManager Instance;

    [Tooltip("Used when GameManager has no selected id (e.g. menus).")]
    public string fallbackPlayableCharacterId = "Zaphire";

    [Tooltip("Add one row per playable character. Use uiSkinKind dropdown for quick setup labels.")]
    public CharacterUISkinDefinition[] characterUISkins = new CharacterUISkinDefinition[0];

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
            Destroy(gameObject);
    }

    /// <summary>
    /// Resolves currently selected playable character id.
    /// </summary>
    public string GetResolvedPlayableCharacterId()
    {
        if (GameManager.Instance != null && !string.IsNullOrEmpty(GameManager.Instance.selectedPlayableCharacterId))
            return GameManager.Instance.selectedPlayableCharacterId;
        return fallbackPlayableCharacterId ?? "";
    }

    /// <summary>
    /// Finds a UI skin row for a given playable id (case-insensitive).
    /// </summary>
    public bool TryGetCharacterUISkinDefinition(string playableCharacterId, out CharacterUISkinDefinition entry)
    {
        entry = null;
        if (string.IsNullOrEmpty(playableCharacterId) || characterUISkins == null) return false;

        for (int i = 0; i < characterUISkins.Length; i++)
        {
            CharacterUISkinDefinition d = characterUISkins[i];
            if (string.IsNullOrEmpty(d?.playableCharacterId)) continue;
            if (string.Equals(d.playableCharacterId, playableCharacterId, System.StringComparison.OrdinalIgnoreCase))
            {
                entry = d;
                return true;
            }
        }

        return false;
    }
}
