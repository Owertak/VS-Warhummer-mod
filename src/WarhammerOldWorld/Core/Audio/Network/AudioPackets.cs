using ProtoBuf;
using WarhammerOldWorld.Core.Audio.Domain;

namespace WarhammerOldWorld.Core.Audio.Network;

public static class AudioChannel
{
    public const string Name = "wholdworld-audio";
}

[ProtoContract]
public sealed class SoundSourcePacket
{
    [ProtoMember(1)]
    public SoundKind Kind { get; set; }

    [ProtoMember(2)]
    public double X { get; set; }

    [ProtoMember(3)]
    public double Y { get; set; }

    [ProtoMember(4)]
    public double Z { get; set; }
}

/// <summary>Сервер → клієнт: де стоїть гравець і що довкола звучить. Надсилається лише на зміну.</summary>
[ProtoContract]
public sealed class SoundscapePacket
{
    [ProtoMember(1)]
    public string Culture { get; set; } = MusicStateProfile.DefaultTheme;

    [ProtoMember(2)]
    public bool InCity { get; set; }

    /// <summary>У поселенні або біля нього.</summary>
    [ProtoMember(3)]
    public bool Settled { get; set; }

    [ProtoMember(4)]
    public double Corruption { get; set; }

    [ProtoMember(5)]
    public double Swamp { get; set; }

    [ProtoMember(6)]
    public bool Siege { get; set; }

    [ProtoMember(7)]
    public int BossPhase { get; set; }

    /// <summary>Руїни й лігва темних сил: музика підземелля грає і просто неба.</summary>
    [ProtoMember(8)]
    public bool Dark { get; set; }

    [ProtoMember(9)]
    public SoundSourcePacket[] Sources { get; set; } = [];
}

/// <summary>Сервер → клієнт: гармата вистрілила. Клієнт сам рахує відстань і затримку.</summary>
[ProtoContract]
public sealed class CannonShotPacket
{
    [ProtoMember(1)]
    public double X { get; set; }

    [ProtoMember(2)]
    public double Y { get; set; }

    [ProtoMember(3)]
    public double Z { get; set; }

    [ProtoMember(4)]
    public double Power { get; set; }
}
