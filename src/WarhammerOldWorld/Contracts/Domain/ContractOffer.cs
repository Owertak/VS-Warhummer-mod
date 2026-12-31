using System.Globalization;

namespace WarhammerOldWorld.Contracts.Domain;

/// <summary>
/// Пропозиція держави на певний період. Вона одна для всіх дощок держави, тому десять дощок
/// не дають десять нагород, а в коопі кожен гравець бере її окремо.
/// </summary>
public readonly record struct ContractOffer(string StateId, string TemplateId, int Period)
{
    /// <summary>Через стільки ігрових днів дошки отримують нові пропозиції.</summary>
    public const int PeriodDays = 3;

    private const char Separator = '/';

    public string Id => string.Create(CultureInfo.InvariantCulture, $"{StateId}{Separator}{TemplateId}{Separator}{Period}");

    public static int PeriodAt(double totalDays) => (int)Math.Floor(Math.Max(0, totalDays) / PeriodDays);

    public static IReadOnlyList<ContractOffer> For(string stateId, double totalDays)
        => [.. ContractRegistry.All
            .Where(template => template.IssuerStateIds.Contains(stateId))
            .Select(template => new ContractOffer(stateId, template.Id, PeriodAt(totalDays)))];

    public static bool TryParse(string id, out ContractOffer offer)
    {
        string[] parts = id.Split(Separator);
        bool ok = parts.Length == 3 && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out _);
        offer = ok ? new ContractOffer(parts[0], parts[1], int.Parse(parts[2], CultureInfo.InvariantCulture)) : default;
        return ok;
    }
}
