using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.LordsAndSquads.Domain;

public enum CompanionArchetype
{
    ReiksguardKnight,
    WarriorPriest,
    WitchHunter,
    NulnEngineer,
    WhiteWolf,
    DwarfSlayer,
    AmethystWizard
}

/// <param name="HomeStateId">Держава, чия прихильність відкриває компаньйона.</param>
public sealed record CompanionDefinition(
    string Id, string NameKey, CompanionArchetype Archetype, string HomeStateId, CareerRank RequiredRank)
{
    public bool CanRecruit(PlayerRenownState renown) => CareerProgressionCalculator.GetRank(renown, HomeStateId) >= RequiredRank;
}

/// <summary>Реєстр компаньйонів із <c>data/companions.json</c>.</summary>
public static class CompanionRegistry
{
    public static IReadOnlyList<CompanionDefinition> All { get; } = GameData.Load<CompanionDefinition>("companions.json");
}
