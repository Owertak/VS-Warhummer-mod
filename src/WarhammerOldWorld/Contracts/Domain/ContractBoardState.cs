namespace WarhammerOldWorld.Contracts.Domain;

public enum ContractStatus
{
    Available,
    Active,
    ReadyToTurnIn,
    Completed,
    Locked
}

/// <summary>Один рядок дошки очима конкретного гравця.</summary>
public sealed record ContractBoardEntry(ContractOffer Offer, ContractTemplate Template, ContractStatus Status, int Progress);

/// <summary>Що гравець бачить на дошці держави: його незакриті контракти цієї держави та пропозиції поточного періоду.</summary>
public static class ContractBoardState
{
    public static IReadOnlyList<ContractBoardEntry> Build(
        PlayerContractLog log, string stateId, double totalDays, Func<string, bool> hasFeature, Func<string, int> countItems)
    {
        IEnumerable<ContractOffer> taken = log.Active.Select(c => c.Offer).Where(o => o.StateId == stateId);
        return [.. taken.Concat(ContractOffer.For(stateId, totalDays)).Distinct()
            .Select(offer => ToEntry(offer, ContractRegistry.Find(offer.TemplateId)!))];

        ContractBoardEntry ToEntry(ContractOffer offer, ContractTemplate template)
        {
            if (log.Find(offer.Id) is { } contract)
            {
                int items = template.ItemCode is { } code ? countItems(code) : 0;
                int done = template.Kind == ContractKind.Supply ? Math.Min(items, template.Amount) : contract.Progress;
                bool ready = log.CanTurnIn(offer.Id, stateId, items) == ContractResult.Ok;
                return new ContractBoardEntry(offer, template, ready ? ContractStatus.ReadyToTurnIn : ContractStatus.Active, done);
            }

            ContractStatus status = log.Completed.Contains(offer.Id) ? ContractStatus.Completed
                : template.RequiredFeature is { } feature && !hasFeature(feature) ? ContractStatus.Locked
                : ContractStatus.Available;
            return new ContractBoardEntry(offer, template, status, 0);
        }
    }
}
