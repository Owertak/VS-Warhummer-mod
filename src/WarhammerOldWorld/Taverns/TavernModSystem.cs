using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Taverns.Domain;
using WarhammerOldWorld.Taverns.Systems;

namespace WarhammerOldWorld.Taverns;

/// <summary>Таверни Імперії: команда адміністратора та генерація вздовж доріг Рейкланду.</summary>
public sealed class TavernModSystem : ModSystem
{
    private const int CommandDistance = 8;

    private ICoreServerAPI api = null!;

    public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api)
    {
        this.api = api;
        var core = api.ModLoader.GetModSystem<WarhammerCoreModSystem>();
        core.SelfTests.Add(("taverns", CheckStyles));
        if (core.Config.WaysideTaverns) TavernWorldgen.Start(api, core.Map!);

        string[] names = [.. TavernStyleRegistry.All.Select(s => s.CommandName)];
        api.ChatCommands.Create("wh_spawn_tavern")
            .WithDescription(Lang.Get("wholdworld:command-spawn-tavern"))
            .RequiresPrivilege(Privilege.controlserver)
            .WithArgs(api.ChatCommands.Parsers.OptionalWordRange("state", names))
            .HandleWith(OnSpawnTavern);
    }

    private TextCommandResult OnSpawnTavern(TextCommandCallingArgs args)
    {
        TavernStyle style = TavernStyleRegistry.FindByCommandName(args[0] as string ?? "") ?? TavernStyleRegistry.All[0];
        (BlockPos doorstep, TavernSide front) = ChoosePlace(args.Caller.Entity as EntityPlayer, style);
        if (api.World.BlockAccessor.GetChunkAtBlockPos(doorstep) is null) return TextCommandResult.Error(Text(args, "wholdworld:error-chunk-not-loaded"));

        int blocks = new TavernSchematicBuilder(api.World).Build(TavernBlueprint.Create(style, front), doorstep);
        Mod.Logger.Notification("[WH_TAVERN] state={0} blocks={1} pos={2},{3},{4}", style.StateId, blocks, doorstep.X, doorstep.Y, doorstep.Z);
        return TextCommandResult.Success(Text(args, "wholdworld:tavern-spawned", Text(args, StateName(style)), doorstep.ToLocalPosition(api)));
    }

    /// <summary>Перед гравцем, фасадом до нього. З консолі сервера: біля точки появи, кожна держава на своєму місці.</summary>
    private (BlockPos Doorstep, TavernSide Front) ChoosePlace(EntityPlayer? player, TavernStyle style)
    {
        BlockPos pos;
        TavernSide front = TavernSide.North;
        if (player is null)
        {
            pos = api.World.DefaultSpawnPosition.AsBlockPos.AddCopy(TavernStyleRegistry.All.ToList().IndexOf(style) * 20, 0, 0);
        }
        else
        {
            BlockFacing look = BlockFacing.HorizontalFromYaw(player.Pos.Yaw);
            pos = player.Pos.AsBlockPos.AddCopy(look.Normali.X * CommandDistance, 0, look.Normali.Z * CommandDistance);
            front = look.Opposite.Code switch
            {
                "east" => TavernSide.East,
                "south" => TavernSide.South,
                "west" => TavernSide.West,
                _ => TavernSide.North
            };
        }

        pos.Y = api.World.BlockAccessor.GetTerrainMapheightAt(pos);
        return (pos, front);
    }

    private (bool Ok, string Detail) CheckStyles()
    {
        string[] missing = [.. TavernStyleRegistry.All.SelectMany(s => TavernSchematicBuilder.FindMissingBlocks(api.World, s)).Distinct()];
        return missing.Length > 0
            ? (false, "unknown blocks: " + string.Join(',', missing))
            : (true, $"styles={TavernStyleRegistry.All.Count}");
    }

    private static string StateName(TavernStyle style)
        => Core.Domain.VisualIdentity.StateVisualRegistry.Get(style.StateId).NameKey;

    private static string Text(TextCommandCallingArgs args, string key, params object[] values)
        => Lang.GetL(args.LanguageCode ?? Lang.CurrentLocale, key, values);
}
