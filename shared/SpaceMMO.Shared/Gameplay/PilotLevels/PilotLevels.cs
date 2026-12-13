namespace SpaceMMO.Shared.Gameplay;

/// <summary>
/// A pilot's level, read from its experience: level 2 needs 100 XP and every further level twice as much more
/// (100, 300, 700, 1500, ...). For now only shown to the player; nothing on the server depends on it.
/// </summary>
public static class PilotLevels
{
    public const int MaxLevel = 30;
    private const long FirstStep = 100;

    /// <summary>Experience needed to reach <paramref name="level"/> (0 for level 1).</summary>
    public static long XpFor(int level)
    {
        level = Math.Clamp(level, 1, MaxLevel);
        return FirstStep * ((1L << (level - 1)) - 1);
    }

    public static int LevelOf(long xp)
    {
        var level = 1;
        while (level < MaxLevel && xp >= XpFor(level + 1)) level++;
        return level;
    }
}
