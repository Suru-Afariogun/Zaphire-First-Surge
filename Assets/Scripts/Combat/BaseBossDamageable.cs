using UnityEngine;

/// <summary>
/// Base damageable class for bosses.
/// Boss classes inherit this to share a common parent type distinct from regular enemies.
/// </summary>
public abstract class BaseBossDamageable : BaseEnemyDamageable
{
    [Header("Boss Identity")]
    [Tooltip("Optional boss id/name used for save/profile/analytics hooks.")]
    public string bossId = "Boss";
}

