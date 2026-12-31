namespace WarhammerOldWorld.Contracts.Domain;

public enum ContractResult
{
    Ok,

    /// <summary>Такої пропозиції на цій дошці немає.</summary>
    NotOffered,
    AlreadyActive,
    AlreadyCompleted,
    TooManyActive,

    /// <summary>Можливість, якої потребує контракт, ще не ввімкнено.</summary>
    Locked,
    NotActive,
    NotFinished,

    /// <summary>Здавати треба на дошці тієї держави, що дала контракт.</summary>
    WrongState
}

/// <param name="Progress">Виконано одиниць; для постачання завжди 0, бо предмети рахує дошка.</param>
public readonly record struct ActiveContract(ContractOffer Offer, int Progress)
{
    public ContractTemplate? Template => ContractRegistry.Find(Offer.TemplateId);
}

/// <summary>Контракти одного гравця: узяті, прогрес і вже здані. Не знає ні про рушій, ні про інших гравців.</summary>
public sealed class PlayerContractLog
{
    public const int MaxActive = 3;

    private readonly Dictionary<string, ActiveContract> active = [];
    private readonly HashSet<string> completed;

    public PlayerContractLog(IEnumerable<ActiveContract>? active = null, IEnumerable<string>? completed = null)
    {
        // Контракти, шаблон яких прибрали з таблиці, тихо зникають із журналу.
        foreach (ActiveContract contract in active ?? [])
        {
            if (contract.Template is not null) this.active[contract.Offer.Id] = contract;
        }

        this.completed = [.. completed ?? []];
    }

    public IReadOnlyCollection<ActiveContract> Active => active.Values;

    public IReadOnlyCollection<string> Completed => completed;

    public ActiveContract? Find(string offerId) => active.TryGetValue(offerId, out ActiveContract contract) ? contract : null;

    public ContractResult Take(ContractOffer offer, string boardStateId, double totalDays, Func<string, bool> hasFeature)
    {
        if (ContractRegistry.Find(offer.TemplateId) is not { } template || !ContractOffer.For(boardStateId, totalDays).Contains(offer))
        {
            return ContractResult.NotOffered;
        }

        if (active.ContainsKey(offer.Id)) return ContractResult.AlreadyActive;
        if (completed.Contains(offer.Id)) return ContractResult.AlreadyCompleted;
        if (template.RequiredFeature is { } feature && !hasFeature(feature)) return ContractResult.Locked;
        if (active.Count >= MaxActive) return ContractResult.TooManyActive;

        active[offer.Id] = new ActiveContract(offer, 0);
        return ContractResult.Ok;
    }

    public ContractResult Abandon(string offerId) => active.Remove(offerId) ? ContractResult.Ok : ContractResult.NotActive;

    /// <summary>Додає прогрес усім незавершеним контрактам цього виду й повертає змінені.</summary>
    public IReadOnlyList<ActiveContract> Report(ContractKind kind, int amount = 1)
    {
        List<ActiveContract> changed = [];
        foreach (ActiveContract contract in active.Values.Where(c => c.Template!.Kind == kind).ToArray())
        {
            int progress = (int)Math.Min(contract.Template!.Amount, (long)contract.Progress + Math.Max(0, amount));
            if (kind == ContractKind.Supply || progress == contract.Progress) continue;

            changed.Add(active[contract.Offer.Id] = contract with { Progress = progress });
        }

        return changed;
    }

    /// <summary>Чи можна здати. Для постачання <paramref name="itemsCarried"/> це кількість потрібних предметів у гравця.</summary>
    public ContractResult CanTurnIn(string offerId, string boardStateId, int itemsCarried)
    {
        if (completed.Contains(offerId)) return ContractResult.AlreadyCompleted;
        if (Find(offerId) is not { } contract) return ContractResult.NotActive;
        if (contract.Offer.StateId != boardStateId) return ContractResult.WrongState;

        int done = contract.Template!.Kind == ContractKind.Supply ? itemsCarried : contract.Progress;
        return done >= contract.Template.Amount ? ContractResult.Ok : ContractResult.NotFinished;
    }

    /// <summary>Закриває контракт. Нагороду видають лише тоді, коли результат <see cref="ContractResult.Ok"/>.</summary>
    public ContractResult TurnIn(string offerId, string boardStateId, int itemsCarried, double totalDays)
    {
        ContractResult result = CanTurnIn(offerId, boardStateId, itemsCarried);
        if (result != ContractResult.Ok) return result;

        active.Remove(offerId);
        completed.Add(offerId);
        // Старі пропозиції вже не з'являться на дошках, тому пам'ятати їх немає сенсу.
        int current = ContractOffer.PeriodAt(totalDays);
        completed.RemoveWhere(id => id != offerId && (!ContractOffer.TryParse(id, out ContractOffer offer) || offer.Period < current));
        return ContractResult.Ok;
    }
}
