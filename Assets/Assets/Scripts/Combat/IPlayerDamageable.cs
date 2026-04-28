using UnityEngine;

/// <summary>
/// Implement on any enemy/boss that can take damage from player attacks.
/// This lets player damage sources work generically across all enemies.
/// </summary>
public interface IPlayerDamageable
{
    void TakeDamage(int amount, Vector2 hitFromPosition, float knockbackForceOverride);
}

