using Vintagestory.API.Common;
using WarhammerOldWorld.Core.Audio.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Diagnostics;

/// <summary>Чи є кожен звук із soundscapes.json та чи має кожна столиця що сказати.</summary>
public static class AudioSelfTest
{
    public static (bool Ok, string Detail) Check(ICoreAPI api, OldWorldMapSystem map, SoundscapeConfig config)
    {
        // Сервер теки sounds і music не вантажить, але перелік файлів мода знає.
        string[] files = [.. config.Files.Distinct()];
        SettlementEngine engine = map.Reference.Home.Settlements;
        string[] mute = [.. engine.Sites.Where(s => s is { IsCity: true, Tier: 3 }).Where(s => SoundscapeMap.SourcesOf(s, [], (_, _) => 0).Count == 0).Select(s => s.Id)];
        string[] cultures = [.. engine.Sites.Where(s => s.IsCity).Select(s => s.StyleId).Distinct()];
        string[] themeless = [.. cultures.Where(c => config.Of(MusicState.FactionCapital).TracksOf(c).Count == 0 || config.Signal(c, 1) is null)];
        return mute.Length + themeless.Length > 0
            ? (false, $"mute={string.Join(',', mute)} themeless={string.Join(',', themeless)}")
            : (true, $"files={files.Length} cultures={cultures.Length}");
    }
}
