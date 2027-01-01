namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>Земля під трактами. Рельєф питає її, щоб дорога лежала на схилі, а не висіла над ним.</summary>
public interface IRoadGround
{
    /// <summary>Висота полотна поблизу й вага 0..1, з якою схил тягнеться до неї. На мостах null.</summary>
    (double Deck, double Weight)? DeckNear(double x, double z);
}

/// <summary>Майданчики місць, яких немає в атласі: їх засіває WildernessAndCorridorPopulator.</summary>
public interface ISiteGround
{
    /// <summary>Майданчик, що накриває точку, або null.</summary>
    SettlementGround? GroundAt(double x, double z);
}
