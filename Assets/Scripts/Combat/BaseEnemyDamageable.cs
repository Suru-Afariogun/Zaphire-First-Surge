using UnityEngine;

/// <summary>
/// Base damageable class for all enemies.
/// Future enemy classes should inherit this and implement TakeDamage with their own logic.
/// </summary>
public abstract class BaseEnemyDamageable : MonoBehaviour, IPlayerDamageable
{
    [Header("Enemy Identity")]
    [Tooltip("Optional display name used for debug logs/UI.")]
    public string enemyDisplayName = "Enemy";

    /// <summary>
    /// Called by player damage sources (projectiles, charged dash, etc.).
    /// Implement enemy-specific reaction here.
    /// </summary>
    public abstract void TakeDamage(int amount, Vector2 hitFromPosition, float knockbackForceOverride);
}

