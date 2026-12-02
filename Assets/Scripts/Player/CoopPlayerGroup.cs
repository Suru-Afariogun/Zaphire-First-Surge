using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tracks active local player controllers for shared systems (camera focus, etc.).
/// </summary>
public static class CoopPlayerGroup
{
    static readonly List<BasePlayerController> s_players = new List<BasePlayerController>();

    public static void Register(BasePlayerController player)
    {
        if (player == null) return;
        if (!s_players.Contains(player))
            s_players.Add(player);
    }

    public static void Unregister(BasePlayerController player)
    {
        if (player == null) return;
        s_players.Remove(player);
    }

    public static int ActiveCount => s_players.Count;

    public static bool TryGetAverageWorldPosition(out Vector3 position)
    {
        position = Vector3.zero;
        int n = 0;
        for (int i = 0; i < s_players.Count; i++)
        {
            BasePlayerController p = s_players[i];
            if (p == null) continue;
            position += p.transform.position;
            n++;
        }

        if (n == 0)
            return false;

        position /= n;
        return true;
    }
}
