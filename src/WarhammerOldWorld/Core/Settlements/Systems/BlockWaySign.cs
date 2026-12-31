using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Settlements.Systems;

/// <summary>Дорожній камінь і вказівник: правий клік показує найближчі поселення мовою того, хто читає.</summary>
public sealed class BlockWaySign : Block
{
    private const int Lines = 3;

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
        IEnumerable<string> lines = world.Sites
            .Select(s => (Site: s, Distance: Math.Sqrt((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z))))
            .OrderBy(s => s.Distance).Where(s => s.Distance > Here).Take(Lines)
            .Select(s => Lang.GetL(language, "wholdworld:way-sign-line", Lang.GetL(language, s.Site.NameKey), Math.Round(s.Distance),
                Lang.GetL(language, LangKeys.Of(Compass.FromOffset(s.Site.X - x, s.Site.Z - z)))));
        return string.Join('\n', lines);
    }
}
