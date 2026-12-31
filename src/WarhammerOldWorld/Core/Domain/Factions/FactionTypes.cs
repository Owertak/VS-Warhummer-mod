namespace WarhammerOldWorld.Core.Domain.Factions;

/// <summary>Ставлення фракції до гравця, від найгіршого до найкращого.</summary>
public enum FactionStanding
{
    Nemesis,
    Hostile,
    Unfriendly,
    Neutral,
    Friendly,
    Allied,
    Sworn
}

/// <param name="Id">Унікальний код, на який посилаються провінції, наприклад <c>empire_reikland</c>.</param>
/// <param name="NameKey">Ключ локалізації з доменом модуля, що реєструє фракцію.</param>
/// <param name="DefaultReputation">Репутація гравця, який ще не мав справ із фракцією.</param>
public sealed record FactionDefinition(string Id, string NameKey, int DefaultReputation = 0);

/// <summary>Контракт для істот і NPC, що належать до фракції.</summary>
public interface IFactionEntity
{
    string FactionId { get; }
}

public readonly record struct ReputationChange(string FactionId, int OldValue, int NewValue)
{
    public FactionStanding OldStanding => ReputationRules.GetStanding(OldValue);

    public FactionStanding NewStanding => ReputationRules.GetStanding(NewValue);

    public bool StandingChanged => OldStanding != NewStanding;
}
