/// <summary>
/// Lets a spawner assign a local player slot on the very next instantiated playable before its Awake runs.
/// Set <see cref="PendingLocalPlayerSlot"/> immediately before <c>Instantiate</c>, then clear it right after.
/// </summary>
public static class CoopSpawnContext
{
    /// <summary>0 = use prefab default; 1 = second local player, etc.</summary>
    public static int PendingLocalPlayerSlot;
}
