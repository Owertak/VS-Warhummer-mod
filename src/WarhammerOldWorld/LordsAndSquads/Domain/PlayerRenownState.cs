namespace WarhammerOldWorld.LordsAndSquads.Domain;

/// <summary>Слава гравця в усьому Старому Світі (Fame) та прихильність окремих держав (Favour).</summary>
public sealed class PlayerRenownState
{
    public const int MaxFame = 10000;
    public const int MaxFavour = 1000;

    private readonly Dictionary<string, int> favour = [];

    public PlayerRenownState(int fame = 0, IReadOnlyDictionary<string, int>? favour = null)
    {
        Fame = Math.Clamp(fame, 0, MaxFame);
        foreach ((string stateId, int value) in favour ?? new Dictionary<string, int>()) AddFavour(stateId, value);
    }

    public int Fame { get; private set; }

    public IReadOnlyDictionary<string, int> Favour => favour;

    public int GetFavour(string stateId) => favour.GetValueOrDefault(stateId);

    public void AddFame(int amount) => Fame = (int)Math.Clamp((long)Fame + amount, 0, MaxFame);

    public void AddFavour(string stateId, int amount)
        => favour[stateId] = (int)Math.Clamp((long)GetFavour(stateId) + amount, 0, MaxFavour);
}
