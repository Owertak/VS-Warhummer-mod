using ProtoBuf;
using WarhammerCore.Domain.Corruption;

namespace WarhammerCore.Network;

public static class WarhammerChannel
{
    public const string Name = "whcore";
}

/// <summary>Сервер → клієнт: гравець перейшов на інший рівень Порчі. Саме значення синхронізують WatchedAttributes.</summary>
[ProtoContract]
public sealed class CorruptionTierPacket
{
    [ProtoMember(1)]
    public CorruptionTier Tier { get; set; }
}

/// <summary>Сервер → клієнт: повний знімок репутації гравця.</summary>
[ProtoContract]
public sealed class ReputationPacket
{
    [ProtoMember(1)]
    public Dictionary<string, int> Values { get; set; } = [];

    /// <summary>Фракція, чиє ставлення щойно змінилося; порожньо для звичайної синхронізації.</summary>
    [ProtoMember(2)]
    public string? StandingChangedFactionId { get; set; }
}
