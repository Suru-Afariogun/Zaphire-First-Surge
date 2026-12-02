using UnityEngine;

/// <summary>
/// Sorting layer/order tuning shared by all playable characters (<see cref="BasePlayerController"/>).
/// All offsets apply on the same sorting layer as the main player sprite; only <see cref="SpriteRenderer.sortingOrder"/> changes.
/// </summary>
[System.Serializable]
public class PlayerVisualSortingSettings
{
    [Tooltip("Sorting order offset for Core Burst afterimage 1 (negative = behind player).")]
    public int coreBurstAfterimage1SortingOrderOffset = -1;

    [Tooltip("Sorting order offset for Core Burst afterimage 2 (kept behind afterimage 1 in OnValidate).")]
    public int coreBurstAfterimage2SortingOrderOffset = -2;

    [Tooltip("Extra sorting order added on top of each afterimage for its glow sprite.")]
    public int coreBurstAfterimageGlowSortingOrderOffset = 0;

    [Tooltip("Sorting order offset for Core Burst / weakened outline copy (negative = behind player).")]
    public int coreBurstOutlineSortingOrderOffset = -1;

    [Tooltip("Sorting order offset for hit / heal / power flicker glow (negative = behind player).")]
    public int flickerGlowSortingOrderOffset = -1;

    public void OnValidate()
    {
        if (coreBurstAfterimage2SortingOrderOffset >= coreBurstAfterimage1SortingOrderOffset)
            coreBurstAfterimage2SortingOrderOffset = coreBurstAfterimage1SortingOrderOffset - 1;
    }
}
