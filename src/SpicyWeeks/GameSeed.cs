namespace SpicyWeeks;

/// <summary>The lobby's RandomSeed: shared by every client in a game and different between games.</summary>
internal static class GameSeed
{
    public static bool TryGet(out int seed)
    {
        seed = 0;
        if (Game.StartInfo() is not { settings: not null } info) return false;
        seed = info.settings.RandomSeed;
        return true;
    }
}
