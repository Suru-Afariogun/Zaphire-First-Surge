using UnityEngine;

/// <summary>
/// Identifies shield type for UI / logic. Extend this enum when adding new shield families.
/// </summary>
public enum CharacterShieldKind
{
    None = 0,
    BubbleShield = 1,
    VoltShield = 2,
}

/// <summary>
/// One row in CoreManager's shield registry: which playable character uses which shield prefab.
/// </summary>
[System.Serializable]
public class CharacterShieldDefinition
{
    [Tooltip("Must match GameManager.selectedPlayableCharacterId (or roster characterId).")]
    public string playableCharacterId;

    public CharacterShieldKind shieldKind = CharacterShieldKind.None;

    [Tooltip("Optional visual prefab spawned as child of the player when shield activates.")]
    public GameObject shieldVisualPrefab;
}

/// <summary>
/// High-level core / power ruleset for a playable character. Add new values as you add casters.
/// </summary>
public enum CharacterCoreMechanicsKind
{
    ZaphireStandard = 0,
    BubbleBlum = 1,
}

/// <summary>
/// Per-character core tuning. When an int field is negative or the float multiplier is zero or less,
/// CoreManager uses its global defaults.
/// </summary>
[System.Serializable]
public class CharacterCoreMechanicsDefinition
{
    [Tooltip("Must match GameManager.selectedPlayableCharacterId (or roster characterId).")]
    public string playableCharacterId;

    public CharacterCoreMechanicsKind mechanics = CharacterCoreMechanicsKind.ZaphireStandard;

    [Header("Optional overrides (leave at defaults to use CoreManager globals)")]
    [Tooltip("Per-power-bar damage step multiplier. If <= 0, uses CoreManager.powerDamageStepMultiplier.")]
    public float powerDamageStepMultiplier = 0f;

    [Tooltip("If >= 0, overrides shotsPerBarAt5 for this character.")]
    public int shotsPerBarAt5 = -1;

    [Tooltip("If >= 0, overrides shotsPerBarAt4.")]
    public int shotsPerBarAt4 = -1;

    [Tooltip("If >= 0, overrides shotsPerBarLow.")]
    public int shotsPerBarLow = -1;

    [Tooltip("If >= 0, overrides hitsToLoseBarHigh.")]
    public int hitsToLoseBarHigh = -1;

    [Tooltip("If >= 0, overrides hitsToLoseBarLow.")]
    public int hitsToLoseBarLow = -1;
}

/// <summary>
/// Dropdown for character-specific UI skin presets.
/// </summary>
public enum CharacterUISkinKind
{
    Zaphire = 0,
    BubbleBlum = 1,
    Custom = 99,
}

/// <summary>
/// Per-character HUD sprite set. Leave arrays empty to keep scene defaults.
/// </summary>
[System.Serializable]
public class CharacterUISkinDefinition
{
    [Tooltip("Must match GameManager.selectedPlayableCharacterId (or roster characterId).")]
    public string playableCharacterId;

    public CharacterUISkinKind uiSkinKind = CharacterUISkinKind.Zaphire;

    [Header("Life bar sprites (optional override)")]
    [Tooltip("10 sprites: index 0..9. Leave empty to keep HealthBarUI defaults.")]
    public Sprite[] lifeBarSprites = new Sprite[0];

    [Header("Core sprites (optional override)")]
    [Tooltip("Sprite for charged core icon.")]
    public Sprite coreChargedSprite;
    [Tooltip("Sprite for discharged core icon.")]
    public Sprite coreDischargedSprite;

    [Header("Power bar sprites (optional override)")]
    [Tooltip("6 sprites: index 0..5. Leave empty to keep PowerBarUI defaults.")]
    public Sprite[] powerBarSprites = new Sprite[0];
}
