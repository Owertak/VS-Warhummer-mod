using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Contracts.Domain;

public enum ContractKind
{
    /// <summary>Убити певну кількість нежиті.</summary>
    Hunt,

    /// <summary>Дійти до кордону Сільванії.</summary>
    Scout,

    /// <summary>Принести предмети до дошки.</summary>
    Supply,

    /// <summary>Зачистити крипту. Прогрес повідомляє модуль підземель.</summary>
    Cleanse
}

public sealed record ContractReward(int Crowns, int Shillings, int Favour, int Fame);

/// <summary>Шаблон контракту, рядок таблиці <c>data/contracts.json</c>.</summary>
/// <param name="IssuerStateIds">Держави, чиї дошки пропонують цей контракт.</param>
/// <param name="ItemCode">Предмет для контрактів постачання, інакше null.</param>
/// <param name="RequiredFeature">Код можливості, без якої контракт видно, але взяти не можна; null, якщо не потрібна.</param>
public sealed record ContractTemplate(
    string Id,
    ContractKind Kind,
    string TitleKey,
    string DescriptionKey,
    IReadOnlyList<string> IssuerStateIds,
    int Amount,
    string? ItemCode,
    ContractReward Reward,
    string? RequiredFeature);

public static class ContractRegistry
{
    private static readonly Dictionary<string, ContractTemplate> ById =
        GameData.Load<ContractTemplate>("contracts.json").ToDictionary(c => c.Id);

    public static IReadOnlyCollection<ContractTemplate> All => ById.Values;

    public static ContractTemplate? Find(string id) => ById.GetValueOrDefault(id);
}
