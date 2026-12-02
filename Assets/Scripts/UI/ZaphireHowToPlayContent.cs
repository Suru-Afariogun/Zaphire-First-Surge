using System.Collections.Generic;

/// <summary>
/// Kaboodle-style How to Play pages for Zaphire First Surge.
/// Covers playable Zaphire, playable Bubble Blum, and Boss Bubble Blum tells.
/// </summary>
public static class ZaphireHowToPlayContent
{
    public static List<string> BuildParts()
    {
        var parts = new List<string>(8)
        {
            BuildZaphireBasicsPart(),
            BuildZaphireCombatPart(),
            BuildZaphireCoresPart(),
            BuildBubbleBlumPlayablePart(),
            BuildBossBubbleBlumBasicsPart(),
            BuildBossBubbleBlumPatternsPart(),
            BuildBossBubbleBlumBarricadePart(),
            BuildPauseAndTipsPart()
        };
        return parts;
    }

    static string BuildZaphireBasicsPart()
    {
        return
            "<b>How to Play — Zaphire (basics)</b>\n\n" +
            "• Move with <b>WASD / Arrow keys</b> or the <b>Left Stick</b>.\n\n" +
            "• Jump with <b>Space / U</b> or <b>A (South)</b>.\n\n" +
            "• Dash with <b>N / P</b> or <b>B (East)</b>. Hold <b>Down + Dash</b> on the ground to <b>Slide</b>.\n\n" +
            "• Near a wall in the air, hold toward it to <b>Wall Cling</b>, then Jump to wall-kick away.\n\n" +
            "• Open Pause with <b>Tab / Esc / Start</b>.";
    }

    static string BuildZaphireCombatPart()
    {
        return
            "<b>How to Play — Zaphire (combat)</b>\n\n" +
            "• <b>Light Attack</b> (M / I or X): rapid shots. You can fire while moving, jumping, falling, running, or wall clinging.\n\n" +
            "• Aim with Up/Down while shooting to change bounce patterns when your shot supports them.\n\n" +
            "• <b>Heavy Attack / Volt Bang</b> (B / O or Y): stronger blast. Spends cores / waits its window — don’t spam it blindly.\n\n" +
            "• If a Bubble Gum Barricade traps you, keep Light Attacking — it takes <b>5 shots</b> to pop and escape.";
    }

    static string BuildZaphireCoresPart()
    {
        return
            "<b>How to Play — Zaphire (cores)</b>\n\n" +
            "• <b>Healing Core</b> (Q / V or LB): hold to charge, then heal when ready.\n\n" +
            "• <b>Power Core</b> (E / C or RB): hold to charge for a powered state / stronger pressure.\n\n" +
            "• Press <b>Healing + Power Core together</b> when ready to fire a <b>Core Burst</b>.\n\n" +
            "• Landing hits builds core points — stay aggressive without getting greedy.";
    }

    static string BuildBubbleBlumPlayablePart()
    {
        return
            "<b>How to Play — Bubble Blum (playable)</b>\n\n" +
            "• Bubble Blum shares the same Move / Jump / Dash / Light / Heavy layout as Zaphire.\n\n" +
            "• Her kit leans on <b>bubble projectiles</b>, hammer pressure, and a <b>Bubble Shield</b> when her combo / shield rules allow it.\n\n" +
            "• Shielded Bubble Blum can absorb or bounce certain hits — watch her shield pose and don’t waste heavy shots into a full shield.\n\n" +
            "• Use dash and jump the same way to stay mobile between volleys.";
    }

    static string BuildBossBubbleBlumBasicsPart()
    {
        return
            "<b>Boss Bubble Blum — basics</b>\n\n" +
            "• She chases with runs, dashes, and jump approaches, then commits to an attack pattern.\n\n" +
            "• Stay patient: many patterns end with a clear recovery you can punish.\n\n" +
            "• Don’t stand under her for free — jaw breakers and bombs often drop <b>above you</b>.\n\n" +
            "• When she is close and winding up a slam, give yourself horizontal room.";
    }

    static string BuildBossBubbleBlumPatternsPart()
    {
        return
            "<b>Boss Bubble Blum — key patterns</b>\n\n" +
            "• <b>Bubble Shield Slam</b>: she hops and slams while shielded. Shoot the shield enough times to pop it early, or dodge the shockwaves.\n\n" +
            "• <b>Jaw / Bomb summons</b>: she jumps, then drops a line of threats above you. Move out from under the middle spawn.\n\n" +
            "• <b>Android Rush / Special</b>: high-mobility air dashes, arena jaws, then a hammer string. Keep moving and watch for the big finisher.\n\n" +
            "• <b>Consecutive hammers</b>: three quick sets with long, fast dashes between them, then a high jump that fires three Bubble Gum Barricades (straight, 45° down, 75° down).";
    }

    static string BuildBossBubbleBlumBarricadePart()
    {
        return
            "<b>Boss Bubble Blum — Bubble Gum Barricade</b>\n\n" +
            "• She can fire a slow floating shield-bubble that phases through the world and only catches <b>you</b>.\n\n" +
            "• If it touches Zaphire, you are sealed in the center and can’t move / dash / jump / heavy.\n\n" +
            "• Light Attack <b>5 times</b> to pop it. Shots from outside won’t break a traveling barricade.\n\n" +
            "• The bubble squashes when it catches you or when you shoot out from inside — that’s your feedback that hits are counting.";
    }

    static string BuildPauseAndTipsPart()
    {
        return
            "<b>Pause menu & tips</b>\n\n" +
            "• Pause opens Resume, Options (Audio / Display / Controls / How to Play), Return to Test Room, Return to Headquarters, Return to Main Menu, and Quit.\n\n" +
            "• In menus: move with the stick / arrows, <b>Confirm = Dash</b>, <b>Back = Jump</b>.\n\n" +
            "• Audio and Display settings save between sessions.\n\n" +
            "• Tip: if you’re trapped or cornered, prioritize escape tools (slide, wall jump, barricade mash) before greed for damage.";
    }

    /// <summary>Kaboodle-style footer: Confirm continues / finishes the current How to Play page.</summary>
    public static string AppendContinuePrompt(string body, bool isLastPart)
    {
        string prompt = isLastPart
            ? "Dash / Confirm to finish"
            : "Dash / Confirm to continue";
        return (body ?? string.Empty) + "\n\n<align=\"right\"><b>" + prompt + "</b></align>";
    }
}
