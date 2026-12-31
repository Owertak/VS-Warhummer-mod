using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Settlements.Systems;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Commands;

/// <summary>Довідник карти для всіх і будівництво поселень для адміністратора.</summary>
public sealed class AtlasCommands(ICoreServerAPI api, OldWorldMapSystem map, SettlementSpawner spawner)
{
    private const int NearbyCities = 5;
    private static readonly string[] Tiers = ["tier1", "tier2", "tier3"];

    public void Register()
    {
        CommandArgumentParsers parsers = api.ChatCommands.Parsers;
        api.ChatCommands.Create("wh_atlas")
            .WithDescription(Lang.Get("wholdworld:command-atlas"))
            .RequiresPrivilege(Privilege.chat)
            .WithArgs(parsers.OptionalAll("place"))
            .HandleWith(OnAtlas);

        api.ChatCommands.Create("wh_spawn_settlement")
            .WithDescription(Lang.Get("wholdworld:command-spawn-settlement"))
            .RequiresPrivilege(Privilege.controlserver)
            .WithArgs(parsers.Word("id"), parsers.OptionalWordRange("tier", Tiers))
            .HandleWith(OnSpawn);
    }

    private TextCommandResult OnAtlas(TextCommandCallingArgs args)
    {
        if (!map.IsReady) return Error(args, "wholdworld:error-map-not-ready");
        string place = (args[0] as string ?? "").Trim();
        OldWorldAtlas atlas = map.Reference.Home.Atlas;
        if (place.Length == 0) return TextCommandResult.Success(Overview(args, atlas));

        if (atlas.Cities.FirstOrDefault(c => Matches(place, c.Id, c.NameKey)) is { } city) return TextCommandResult.Success(Describe(args, atlas, city));
        if (atlas.Villages.FirstOrDefault(v => Matches(place, v.Id, v.NameKey)) is { } village)
        {
            return TextCommandResult.Success(Describe(args, atlas, atlas.FindCity(village.Parent)!));
        }

        AtlasProvince[] provinces = [.. atlas.Provinces.Where(p => Matches(place, p.Id, p.NameKey) || Matches(place, p.Region, atlas.RegionOf(p).NameKey))];
        return provinces.Length > 0
            ? TextCommandResult.Success(string.Join('\n', provinces.Select(p => Describe(args, atlas, p))))
            : Error(args, "wholdworld:error-unknown-place", place);
    }

    private string Overview(TextCommandCallingArgs args, OldWorldAtlas atlas)
    {
        (double x, double z) = MapPositionOf(args);
        IEnumerable<string> near = atlas.Cities.OrderBy(c => DistanceTo(c, x, z)).Take(NearbyCities).Select(c => Bearing(args, c.NameKey, map.Projection.CenterOf(c), x, z));
        return string.Join('\n',
        [
            Text(args, "wholdworld:atlas-overview", atlas.Regions.Count, atlas.Cities.Count, atlas.Villages.Count),
            Text(args, "wholdworld:atlas-regions", string.Join(", ", atlas.Regions.Select(r => $"{Text(args, r.NameKey)} ({r.Id})"))),
            Text(args, "wholdworld:atlas-nearest"),
            .. near
        ]);
    }

    private string Describe(TextCommandCallingArgs args, OldWorldAtlas atlas, AtlasProvince province)
    {
        AtlasRegion region = atlas.RegionOf(province);
        IEnumerable<string> cities = atlas.Cities.Where(c => c.Province == province.Id).Select(c => $"{Text(args, c.NameKey)} ({c.Id})");
        return Text(args, "wholdworld:atlas-province", Text(args, province.NameKey), Text(args, region.NameKey), region.DangerTier,
            Math.Round(province.Climate.Temperature ?? region.Climate.Temperature), string.Join(", ", cities.DefaultIfEmpty("-")));
    }

    private string Describe(TextCommandCallingArgs args, OldWorldAtlas atlas, AtlasCity city)
    {
        (double x, double z) = MapPositionOf(args);
        AtlasProvince province = atlas.Province(city.Province);
        List<string> lines =
        [
            Text(args, "wholdworld:atlas-city", Text(args, city.NameKey), Text(args, province.NameKey), city.Tier, atlas.RegionOf(province).DangerTier),
            Bearing(args, city.NameKey, map.Projection.CenterOf(city), x, z)
        ];
        if (map.Reference.Home.Settlements.Find(city.Id) is { } site)
        {
            lines.Add(Text(args, "wholdworld:atlas-landmarks", string.Join(", ", site.Plan.UniqueLandmarks.Select(l => Text(args, l.NameKey!)))));
        }

        if (city.PortSide is not null) lines.Add(Text(args, "wholdworld:atlas-port"));
        AtlasVillage[] villages = [.. atlas.VillagesOf(city.Id)];
        if (villages.Length > 0) lines.Add(Text(args, "wholdworld:atlas-satellites"));
        lines.AddRange(villages.Select(v => Bearing(args, v.NameKey, map.Projection.CenterOf(v, city), x, z)));
        return string.Join('\n', lines);
    }

    private TextCommandResult OnSpawn(TextCommandCallingArgs args)
    {
        string id = Normalize((string)args[0]);
        if (map.Reference.Sites.FirstOrDefault(s => s.Id == id) is not { } site) return Error(args, "wholdworld:error-unknown-place", id);
        if (spawner.IsBusy) return Error(args, "wholdworld:error-settlement-busy");

        int tier = args[1] is string word ? Array.IndexOf(Tiers, word) + 1 : site.Tier;
        BlockPos center = (args.Caller.Entity?.Pos ?? api.World.DefaultSpawnPosition).AsBlockPos;
        string language = args.LanguageCode ?? Lang.CurrentLocale;
        var player = args.Caller.Player as IServerPlayer;
        spawner.Spawn(site, tier, center, blocks =>
        {
            api.Logger.Notification("[WH_SETTLEMENT] id={0} tier={1} blocks={2} pos={3},{4},{5}", site.Id, tier, blocks ?? -1, center.X, center.Y, center.Z);
            string name = Lang.GetL(language, site.NameKey);
            string text = blocks is { } count
                ? Lang.GetL(language, "wholdworld:settlement-spawned", name, tier, count)
                : Lang.GetL(language, "wholdworld:settlement-failed", name);
            player?.SendMessage(GlobalConstants.GeneralChatGroup, text, EnumChatType.CommandSuccess);
        });
        return TextCommandResult.Success(Text(args, "wholdworld:settlement-started", Text(args, site.NameKey), tier));
    }

    private (double X, double Z) MapPositionOf(TextCommandCallingArgs args)
        => map.ToMapCoordinates(args.Caller.Entity?.Pos ?? api.World.DefaultSpawnPosition);

    private double DistanceTo(AtlasCity city, double x, double z)
    {
        (int cx, int cz) = map.Projection.CenterOf(city);
        return (cx - x) * (cx - x) + (cz - z) * (cz - z);
    }

    private static string Bearing(TextCommandCallingArgs args, string nameKey, (int X, int Z) at, double x, double z)
        => Text(args, "wholdworld:atlas-bearing", Text(args, nameKey), Math.Round(Math.Sqrt((at.X - x) * (at.X - x) + (at.Z - z) * (at.Z - z))),
            Text(args, LangKeys.Of(Compass.FromOffset(at.X - x, at.Z - z))));

    /// <summary>Місце можна назвати кодом або іменем будь-якою з мов мода.</summary>
    private static bool Matches(string query, string id, string nameKey)
        => Normalize(query) == id || Lang.AvailableLanguages.Keys.Any(l => string.Equals(Lang.GetL(l, nameKey), query, StringComparison.CurrentCultureIgnoreCase));

    private static string Normalize(string id) => id.Trim().ToLowerInvariant().Replace('-', '_').Replace(' ', '_');

    private static TextCommandResult Error(TextCommandCallingArgs args, string key, params object[] values) => TextCommandResult.Error(Text(args, key, values));

    private static string Text(TextCommandCallingArgs args, string key, params object[] values)
        => Lang.GetL(args.LanguageCode ?? Lang.CurrentLocale, key, values);
}
