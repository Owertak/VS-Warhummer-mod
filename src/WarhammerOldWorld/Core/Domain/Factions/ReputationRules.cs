namespace WarhammerOldWorld.Core.Domain.Factions;

public static class ReputationRules
{
    public const int Min = -100;
    public const int Max = 100;

    public static FactionStanding GetStanding(int reputation) => reputation switch
    {
        <= -75 => FactionStanding.Nemesis,
        <= -40 => FactionStanding.Hostile,
        <= -10 => FactionStanding.Unfriendly,
        < 25 => FactionStanding.Neutral,
        < 60 => FactionStanding.Friendly,
        < 90 => FactionStanding.Allied,
        _ => FactionStanding.Sworn
    };
}
