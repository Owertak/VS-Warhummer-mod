using ProtoBuf;
using WarhammerOldWorld.Core.Simulation.Domain;

namespace WarhammerOldWorld.Core.Simulation.Network;

public static class StrategicChannel
{
    public const string Name = "wholdworld-strategic";
}

/// <summary>Клієнт → сервер: карту відкрито або закрито.</summary>
[ProtoContract]
public sealed class MapRequestPacket
{
    [ProtoMember(1)]
    public bool Open { get; set; }

    /// <summary>Клієнт ще не має незмінної частини карти.</summary>
    [ProtoMember(2)]
    public bool NeedAtlas { get; set; }
}

/// <summary>Клієнт → сервер: поставити або зняти навігаційну мітку. Координати карти.</summary>
[ProtoContract]
public sealed class WaypointPacket
{
    [ProtoMember(1)]
    public bool Set { get; set; }

    [ProtoMember(2)]
    public double X { get; set; }

    [ProtoMember(3)]
    public double Z { get; set; }
}

/// <summary>Нерухоме місце карти.</summary>
[ProtoContract]
public sealed class PlacePacket
{
    [ProtoMember(1)]
    public string Name { get; set; } = "";

    [ProtoMember(2)]
    public string Icon { get; set; } = "";

    [ProtoMember(3)]
    public int X { get; set; }

    [ProtoMember(4)]
    public int Z { get; set; }

    /// <summary>З якого наближення місце видно.</summary>
    [ProtoMember(5)]
    public MapDetail Detail { get; set; }

    /// <summary>Рівень міста, 0 для решти.</summary>
    [ProtoMember(6)]
    public int Tier { get; set; }
}

[ProtoContract]
public sealed class LinePacket
{
    /// <summary>x, z, x, z…</summary>
    [ProtoMember(1, IsPacked = true)]
    public int[] Points { get; set; } = [];

    [ProtoMember(2)]
    public int Width { get; set; }
}

[ProtoContract]
public sealed class CaptionPacket
{
    [ProtoMember(1)]
    public string Name { get; set; } = "";

    [ProtoMember(2)]
    public int X { get; set; }

    [ProtoMember(3)]
    public int Z { get; set; }

    [ProtoMember(4)]
    public bool Sea { get; set; }
}

/// <summary>Коло Порчі, що слабшає від середини до краю.</summary>
[ProtoContract]
public sealed class CorruptionZonePacket
{
    [ProtoMember(1)]
    public double X { get; set; }

    [ProtoMember(2)]
    public double Z { get; set; }

    [ProtoMember(3)]
    public double Radius { get; set; }

    /// <summary>0..1.</summary>
    [ProtoMember(4)]
    public double Strength { get; set; }
}

/// <summary>Сервер → клієнт: незмінна частина карти, один раз за сеанс.</summary>
[ProtoContract]
public sealed class MapAtlasPacket
{
    /// <summary>Сторона карти в блоках. Нуль: цей світ створено без карти Старого Світу.</summary>
    [ProtoMember(1)]
    public double Size { get; set; }

    [ProtoMember(2)]
    public double OriginU { get; set; }

    [ProtoMember(3)]
    public double OriginV { get; set; }

    /// <summary>Де центр карти лежить у координатах світу.</summary>
    [ProtoMember(4)]
    public double CenterX { get; set; }

    [ProtoMember(5)]
    public double CenterZ { get; set; }

    [ProtoMember(6)]
    public PlacePacket[] Places { get; set; } = [];

    [ProtoMember(7)]
    public LinePacket[] Roads { get; set; } = [];

    [ProtoMember(8)]
    public LinePacket[] Rivers { get; set; } = [];

    [ProtoMember(9)]
    public CorruptionZonePacket[] Corruption { get; set; } = [];

    [ProtoMember(10)]
    public List<LinePacket> Passes { get; set; } = [];

    [ProtoMember(11)]
    public List<CaptionPacket> Captions { get; set; } = [];
}

[ProtoContract]
public sealed class MarkerPacket
{
    [ProtoMember(1)]
    public string Id { get; set; } = "";

    [ProtoMember(2)]
    public MarkerKind Kind { get; set; }

    [ProtoMember(3)]
    public double X { get; set; }

    [ProtoMember(4)]
    public double Z { get; set; }

    [ProtoMember(5)]
    public string Icon { get; set; } = "";

    [ProtoMember(6)]
    public string Name { get; set; } = "";

    [ProtoMember(7)]
    public string Detail { get; set; } = "";

    [ProtoMember(8)]
    public double Radius { get; set; }

    public static MarkerPacket From(MapMarker m) => new() { Id = m.Id, Kind = m.Kind, X = m.X, Z = m.Z, Icon = m.Icon, Name = m.Name, Detail = m.Detail, Radius = m.Radius };
}

[ProtoContract]
public sealed class ChroniclePacket
{
    [ProtoMember(1)]
    public int Sequence { get; set; }

    [ProtoMember(2)]
    public double Hours { get; set; }

    [ProtoMember(3)]
    public string Key { get; set; } = "";

    [ProtoMember(4)]
    public string[] Arguments { get; set; } = [];

    [ProtoMember(5)]
    public string Icon { get; set; } = "";

    [ProtoMember(6)]
    public double X { get; set; }

    [ProtoMember(7)]
    public double Z { get; set; }

    public static ChroniclePacket From(ChronicleEntry e) => new() { Sequence = e.Sequence, Hours = e.Hours, Key = e.Key, Arguments = [.. e.Arguments], Icon = e.Icon, X = e.X, Z = e.Z };
}

/// <summary>
/// Сервер → клієнт: стан карти. Перший пакет після відкриття повний, далі раз на секунду лише те, що змінилося.
/// </summary>
[ProtoContract]
public sealed class MapStatePacket
{
    /// <summary>true: забути все попереднє.</summary>
    [ProtoMember(1)]
    public bool Full { get; set; }

    [ProtoMember(2)]
    public MarkerPacket[] Changed { get; set; } = [];

    [ProtoMember(3)]
    public string[] Removed { get; set; } = [];

    [ProtoMember(4)]
    public ChroniclePacket[] Chronicle { get; set; } = [];

    /// <summary>Порча від живих подій. Надсилається разом із повним знімком і коли змінився перелік подій.</summary>
    [ProtoMember(5)]
    public CorruptionZonePacket[]? Corruption { get; set; }
}

/// <summary>Сервер → клієнт: листівки на дошці.</summary>
[ProtoContract]
public sealed class PamphletPacket
{
    [ProtoMember(1)]
    public int X { get; set; }

    [ProtoMember(2)]
    public int Y { get; set; }

    [ProtoMember(3)]
    public int Z { get; set; }

    [ProtoMember(4)]
    public ChroniclePacket[] News { get; set; } = [];

    /// <summary>Чутки про особливі місця неподалік: ключі назв і оповідей.</summary>
    [ProtoMember(5)]
    public string[] Rumours { get; set; } = [];
}
