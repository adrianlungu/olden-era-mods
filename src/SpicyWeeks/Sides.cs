using System.Collections.Generic;

namespace SpicyWeeks;

/// <summary>
/// Side index lists the quest data needs, built the way the game does for scripted maps:
/// every human side, plus the first bot side. Clone-shared counters and quests get one copy per listed side.
/// </summary>
internal static class Sides
{
    public static (int[] Humans, int[] FirstBot) FromStartInfo()
    {
        var humans = new List<int>();
        var bots = new List<int>();
        var sides = Game.StartInfo()?.sides;
        if (sides == null) return (humans.ToArray(), bots.ToArray());

        for (var i = 0; i < sides.Length; i++)
        {
            // By name: enum numbers can shift when the game adds a member.
            switch (sides[i]?.eType.ToString())
            {
                case "Player":
                    humans.Add(i);
                    break;
                case "Bot" or "BotAkaPlayer" when bots.Count == 0:
                    bots.Add(i);
                    break;
            }
        }

        return (humans.ToArray(), bots.ToArray());
    }
}
