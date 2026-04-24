using UnityEngine;

/// <summary>
/// Explicit character-specific controller for Zaphire.
/// Inherits all current behavior from PlayerController so existing scenes/prefabs remain compatible.
///
/// Usage:
/// - Existing content can keep using PlayerController (no breakage).
/// - New Zaphire prefabs can use this script directly.
/// - Future characters should create their own child controller classes.
/// </summary>
public class ZaphirePlayerController : PlayerController
{
    protected override bool ShouldFreezeAirYDuringDash()
    {
        return true;
    }
}

