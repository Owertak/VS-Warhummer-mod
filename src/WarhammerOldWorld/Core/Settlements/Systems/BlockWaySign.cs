using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Systems;
using WarhammerOldWorld.Core.Wilderness.Systems;

namespace WarhammerOldWorld.Core.Settlements.Systems;

/// <summary>Дорожній камінь і вказівник: правий клік показує найближчі поселення мовою того, хто читає.</summary>
public sealed class BlockWaySign : Block
{
    private const int Cities = 2, Stops = 2;
    private const double StopDistance = 6000;

    /// <summary>Ближче цієї відстані вказівник стоїть уже в самому поселенні.</summary>
    private const double Here = 60;

    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (byPlayer is IServerPlayer player && world.Api.ModLoader.GetModSystem<WarhammerCoreModSystem>().Map is { IsReady: true } map)
        {
            player.SendMessage(GlobalConstants.InfoLogChatGroup, Read(map, blockSel.Position, player.LanguageCode), EnumChatType.Notification);
        }

        return true;
    }

    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        =>
        [
            new WorldInteraction { ActionLangCode = "wholdworld:blockhelp-way-sign", MouseButton = EnumMouseButton.Right },
            .. base.GetPlacedBlockInteractionHelp(world, selection, forPlayer)
        ];

    private static string Read(OldWorldMapSystem map, BlockPos pos, string language)
    {
        if (map.World is not { } world) return Lang.GetL(language, "wholdworld:way-sign-blank");
        (double x, double z) = map.ToMapCoordinates(pos.X, pos.Z);
        // Найближчі міста й найближчі зупинки окремо: інакше біля трактів міста зникли б із напису.
        IEnumerable<(string Name, int X, int Z)> cities = world.Sites.Where(s => s.Kind is SiteKind.City or SiteKind.Village).Select(s => (s.NameKey, s.X, s.Z));
        IEnumerable<(string Name, int X, int Z)> stops = world.Home.Settlements.Wilderness.KnownNear(x, z, StopDistance).Select(s => (s.Name, s.X, s.Z));
        IEnumerable<string> lines = Closest(stops, Stops).Concat(Closest(cities, Cities)).OrderBy(s => s.Distance)
            .Select(s => Lang.GetL(language, "wholdworld:way-sign-line", PlaceNames.Of(s.Name, language), Math.Round(s.Distance),
                Lang.GetL(language, LangKeys.Of(Compass.FromOffset(s.X - x, s.Z - z)))));
        return string.Join('\n', lines);

        IEnumerable<(string Name, int X, int Z, double Distance)> Closest(IEnumerable<(string Name, int X, int Z)> places, int count) => places
            .Select(s => (s.Name, s.X, s.Z, Distance: Math.Sqrt((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z))))
            .Where(s => s.Distance > Here).OrderBy(s => s.Distance).Take(count);
    }
}
