using ProtoBuf;
using WarhammerOldWorld.Contracts.Domain;

namespace WarhammerOldWorld.Contracts.Network;

public static class ContractChannel
{
    public const string Name = "wholdworld-contracts";
}

public enum ContractAction
{
    Take,
    TurnIn,
    Abandon
}

public enum ContractNotice
{
    Refused,
    Taken,
    Abandoned,
    Progress,
    ReadyToTurnIn,
    Paid
}

/// <summary>Клієнт → сервер: натиснуто кнопку на дошці. Сервер усе перевіряє сам.</summary>
[ProtoContract]
public sealed class ContractActionPacket
{
    [ProtoMember(1)]
    public int X { get; set; }

    [ProtoMember(2)]
    public int Y { get; set; }

    [ProtoMember(3)]
    public int Z { get; set; }

    [ProtoMember(4)]
    public ContractAction Action { get; set; }

    [ProtoMember(5)]
    public string OfferId { get; set; } = "";
}

/// <summary>Сервер → клієнт: повний стан дошки для цього гравця. Відкриває або оновлює вікно.</summary>
[ProtoContract]
public sealed class ContractBoardPacket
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
    public List<ContractEntryPacket> Entries { get; set; } = [];

    /// <summary>true, коли гравець щойно натиснув на дошку; false для оновлення вже відкритого вікна.</summary>
    [ProtoMember(6)]
    public bool Open { get; set; }
}

[ProtoContract]
public sealed class ContractEntryPacket
{
    [ProtoMember(1)]
    public string OfferId { get; set; } = "";

    [ProtoMember(2)]
    public string TemplateId { get; set; } = "";

    [ProtoMember(3)]
    public ContractStatus Status { get; set; }

    [ProtoMember(4)]
    public int Progress { get; set; }

    /// <summary>Відстань у блоках від дошки до місця розвідки; 0, якщо місця немає.</summary>
    [ProtoMember(5)]
    public int TargetDistance { get; set; }

    [ProtoMember(6)]
    public Core.Domain.Map.CompassDirection TargetDirection { get; set; }
}

/// <summary>Сервер → клієнт: що сталося з контрактом. Текст складає клієнт своєю мовою.</summary>
[ProtoContract]
public sealed class ContractNoticePacket
{
    [ProtoMember(1)]
    public ContractNotice Notice { get; set; }

    [ProtoMember(2)]
    public ContractResult Result { get; set; }

    [ProtoMember(3)]
    public string TemplateId { get; set; } = "";

    [ProtoMember(4)]
    public int Progress { get; set; }

    [ProtoMember(5)]
    public string StateId { get; set; } = "";
}
