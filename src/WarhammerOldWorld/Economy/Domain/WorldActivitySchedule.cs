namespace WarhammerOldWorld.Economy.Domain;

public enum WorldActivity
{
    None,
    Fair,
    Tournament
}

public enum MusicMood
{
    TownDay,
    TownNight,
    TavernEvening,
    Festival,
    WildernessDay,
    WildernessNight
}

/// <summary>Детермінований календар міст: той самий день дає ту саму подію на сервері й у кожного клієнта.</summary>
public static class WorldActivitySchedule
{
    public const int CycleDays = 36;
    public const int FairDays = 2;
    public const int TournamentDays = 1;

    // Другий ярмарок через пів циклу, турнір завжди між ярмарками.
    private const int FairInterval = 18;
    private const int TournamentOffset = 9;

    public static WorldActivity GetActivity(string cityId, int day)
    {
        int cycleDay = (int)(((long)day + GetCityOffset(cityId)) % CycleDays + CycleDays) % CycleDays;
        if (cycleDay % FairInterval < FairDays) return WorldActivity.Fair;
        return cycleDay is >= TournamentOffset and < TournamentOffset + TournamentDays ? WorldActivity.Tournament : WorldActivity.None;
    }

    public static MusicMood GetMusic(double hourOfDay, bool inTown, WorldActivity activity)
    {
        bool night = hourOfDay is < 6 or >= 22;
        if (!inTown) return night ? MusicMood.WildernessNight : MusicMood.WildernessDay;
        if (night) return MusicMood.TownNight;
        if (activity != WorldActivity.None) return MusicMood.Festival;
        return hourOfDay >= 18 ? MusicMood.TavernEvening : MusicMood.TownDay;
    }

    // string.GetHashCode різний у кожному процесі, тому тут власна стабільна сума.
    private static int GetCityOffset(string cityId) => cityId.Aggregate(0, (sum, c) => (sum * 31 + c) % CycleDays);
}
