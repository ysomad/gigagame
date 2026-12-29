using System;

namespace Game.Combat.Scores;

/// <summary>The kill ratio and the scoreboard order. A player with no deaths counts as one death.</summary>
public static class ScoreRatios
{
    public static float KillDeath(int kills, int deaths) => kills / (float)Math.Max(deaths, 1);

    /// <summary>
    /// Negative when <paramref name="a"/> ranks above <paramref name="b"/>: more kills (the frag limit decides the
    /// match, so the top row is who is winning), then fewer deaths, then more assists, then the lower entity id, so
    /// ties never swap places.
    /// </summary>
    public static int Compare(in ScoreRow a, in ScoreRow b)
    {
        if (a.Kills != b.Kills)
        {
            return b.Kills.CompareTo(a.Kills);
        }

        if (a.Deaths != b.Deaths)
        {
            return a.Deaths.CompareTo(b.Deaths);
        }

        return a.Assists != b.Assists ? b.Assists.CompareTo(a.Assists) : a.EntityId.CompareTo(b.EntityId);
    }
}
