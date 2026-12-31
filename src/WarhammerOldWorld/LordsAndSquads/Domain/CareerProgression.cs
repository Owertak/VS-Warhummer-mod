namespace WarhammerOldWorld.LordsAndSquads.Domain;

public enum CareerRank
{
    Wanderer,
    Mercenary,
    SwornBlade,
    KnightCaptain,
    Baron,
    Marshal
}

/// <summary>Наступний ранг і чого до нього бракує.</summary>
public sealed record CareerPromotion(CareerRank Rank, int MissingFame, int MissingFavour);

/// <summary>Ранг потребує і слави, і прихильності тієї держави, якій служить гравець.</summary>
public static class CareerProgressionCalculator
{
    // Від найнижчого рангу до найвищого.
    private static readonly (CareerRank Rank, int Fame, int Favour)[] Requirements =
    [
        (CareerRank.Wanderer, 0, 0),
        (CareerRank.Mercenary, 50, 10),
        (CareerRank.SwornBlade, 200, 50),
        (CareerRank.KnightCaptain, 600, 150),
        (CareerRank.Baron, 1500, 350),
        (CareerRank.Marshal, 3500, 700)
    ];

    public static CareerRank GetRank(PlayerRenownState renown, string stateId)
        => Requirements.Last(r => renown.Fame >= r.Fame && renown.GetFavour(stateId) >= r.Favour).Rank;

    public static CareerRank GetHighestRank(PlayerRenownState renown)
        => renown.Favour.Keys.Select(stateId => GetRank(renown, stateId)).DefaultIfEmpty(CareerRank.Wanderer).Max();

    /// <summary>null для маршала: вище рангу немає.</summary>
    public static CareerPromotion? GetNextPromotion(PlayerRenownState renown, string stateId)
    {
        CareerRank current = GetRank(renown, stateId);
        if (current == CareerRank.Marshal) return null;

        (CareerRank rank, int fame, int favour) = Requirements.First(r => r.Rank > current);
        return new CareerPromotion(rank, Math.Max(0, fame - renown.Fame), Math.Max(0, favour - renown.GetFavour(stateId)));
    }
}
