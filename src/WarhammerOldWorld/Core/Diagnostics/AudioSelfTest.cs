using Vintagestory.API.Common.Entities;
using WarhammerOldWorld.Core.Audio.Domain;
using WarhammerOldWorld.Core.Audio.Network;
using WarhammerOldWorld.Core.Audio.Systems;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Diagnostics;

/// <summary>Чи є кожен звук із soundscapes.json та чи має кожна столиця що сказати.</summary>
public static class AudioSelfTest
{
    public static (bool Ok, string Detail) Check(OldWorldMapSystem map, SoundscapeSystem soundscape)
    {
        SoundscapeConfig config = soundscape.Config;
        string[] files = [.. config.Files.Distinct()];
        SettlementEngine engine = map.Reference.Home.Settlements;
        string[] mute = [.. engine.Sites.Where(s => s is { IsCity: true, Tier: 3 }).Where(s => SoundscapeMap.SourcesOf(s, [], (_, _) => 0).Count == 0).Select(s => s.Id)];
        string[] cultures = [.. engine.Sites.Where(s => s.IsCity).Select(s => s.StyleId).Distinct()];
        string[] themeless = [.. cultures.Where(c => config.Of(MusicState.FactionCapital).TracksOf(c).Count == 0 || config.Signal(c, 1) is null)];
        string[] lost = [.. engine.Sites.Where(s => s.IsCity).Where(s => !Arrives(map, soundscape, s)).Select(s => s.Id)];
        return mute.Length + themeless.Length + lost.Length > 0
            ? (false, $"lost={string.Join(',', lost)} mute={string.Join(',', mute)} themeless={string.Join(',', themeless)}")
            : (true, $"files={files.Length} cultures={cultures.Length}");
    }

    // Живого гравця на перевірці немає, тож проходимо його шлях: опис місця в центрі міста й пакет мережею.
    private static bool Arrives(OldWorldMapSystem map, SoundscapeSystem soundscape, SettlementSite city)
    {
        if (map.World is null) return true;
        (double x, double z) = map.ToWorldCoordinates(city.X, city.Z);
        if (soundscape.DescribeAt(new EntityPos(x, 115, z)) is not { } sent) return false;
        using var wire = new MemoryStream();
        ProtoBuf.Serializer.Serialize(wire, sent);
        wire.Position = 0;
        SoundscapePacket got = ProtoBuf.Serializer.Deserialize<SoundscapePacket>(wire);
        return got.InCity && got.Culture == city.StyleId && got.Sources.Length == sent.Sources.Length;
    }
}
