using ProtoBuf;
using WarhammerOldWorld.Armoury.Domain;
using WarhammerOldWorld.Core.Domain.Factions;

namespace WarhammerOldWorld.Armoury.Network;

public static class ArmouryChannel
{
    public const string Name = "wholdworld-armoury";
}

public enum ArmouryAction
{
    Assemble,
    Buy,
    Sell
}

/// <summary>Клієнт → сервер: натиснуто кнопку на верстаку або прилавку. Сервер усе перевіряє сам.</summary>
[ProtoContract]
public sealed class ArmouryActionPacket
{
    [ProtoMember(1)]
    public int X { get; set; }

    [ProtoMember(2)]
    public int Y { get; set; }

    [ProtoMember(3)]
    public int Z { get; set; }

    [ProtoMember(4)]
    public ArmouryAction Action { get; set; }

    [ProtoMember(5)]
    public string Code { get; set; } = "";
}

/// <summary>Сервер → клієнт: запас прилавка для цього гравця. Відкриває або оновлює вікно.</summary>
[ProtoContract]
public sealed class StallPacket
{
    [ProtoMember(1)]
    public int X { get; set; }

    [ProtoMember(2)]
    public int Y { get; set; }

    [ProtoMember(3)]
    public int Z { get; set; }

    [ProtoMember(4)]
    public string StateId { get; set; } = "";

    [ProtoMember(5)]
    public FactionStanding Standing { get; set; }

    [ProtoMember(6)]
    public int Purse { get; set; }

    /// <summary>Скільки партій лишилося; коди без запису вже розкуплено.</summary>
    [ProtoMember(7)]
    public Dictionary<string, int> Stock { get; set; } = [];

    /// <summary>true, коли гравець щойно натиснув на прилавок; false для оновлення відкритого вікна.</summary>
    [ProtoMember(8)]
    public bool Open { get; set; }

    [ProtoMember(9)]
    public TradeResult Result { get; set; }
}
