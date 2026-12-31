using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using WarhammerCore.Diagnostics;
using WarhammerCore.Domain.Corruption;
using WarhammerCore.Domain.Factions;
using WarhammerCore.Domain.Map;
using WarhammerCore.Systems;

namespace WarhammerCore.Commands;

/// <summary>Серверні команди /wh_*. Перегляд доступний усім, зміна стану лише адміністраторам.</summary>
public sealed class WarhammerCommands(
    OldWorldMapSystem map, CorruptionSystem corruption, ReputationSystem reputation, FactionRegistry factions, SelfTest selfTest)
{
    private const string Get = "get";
    private const string Add = "add";
    private const string SetValue = "set";
    private const string Cleanse = "cleanse";

    public void Register(ICoreServerAPI api)
    {
        CommandArgumentParsers parsers = api.ChatCommands.Parsers;

        api.ChatCommands.Create("wh_where")
            .WithDescription(Lang.Get("whcore:command-where"))
            .RequiresPrivilege(Privilege.chat)
            .RequiresPlayer()
            .HandleWith(OnWhere);

        api.ChatCommands.Create("wh_corruption")
            .WithDescription(Lang.Get("whcore:command-corruption"))
            .RequiresPrivilege(Privilege.chat)
            .RequiresPlayer()
            .WithArgs(parsers.OptionalWordRange("action", Get, Add, SetValue, Cleanse), parsers.OptionalFloat("amount"))
            .HandleWith(OnCorruption);

        api.ChatCommands.Create("wh_rep")
            .WithDescription(Lang.Get("whcore:command-rep"))
            .RequiresPrivilege(Privilege.chat)
            .RequiresPlayer()
            .WithArgs(parsers.OptionalWord("faction"), parsers.OptionalWordRange("action", Get, Add), parsers.OptionalInt("amount"))
            .HandleWith(OnReputation);

        api.ChatCommands.Create("wh_selftest")
            .WithDescription(Lang.Get("whcore:command-selftest"))
            .RequiresPrivilege(Privilege.controlserver)
            .HandleWith(OnSelfTest);
    }

    private TextCommandResult OnWhere(TextCommandCallingArgs args)
    {
        if (!map.IsReady) return Error(args, "whcore:error-map-not-ready");

        IServerPlayer player = PlayerOf(args);
        ProvinceDefinition province = map.GetProvinceAt(player.Entity.Pos);
        LandmarkBearing bearing = map.FindNearestLandmark(player.Entity.Pos);
        string owner = factions.TryGet(province.OwnerFactionId, out FactionDefinition? faction)
            ? Text(args, faction.NameKey)
            : Text(args, "whcore:owner-not-installed", province.OwnerFactionId);

        return TextCommandResult.Success(string.Join('\n',
            Text(args, "whcore:where-province", Text(args, LangKeys.Of(province.Id))),
            Text(args, "whcore:where-owner", owner),
            Text(args, "whcore:where-danger", province.DangerTier),
            Text(args, "whcore:where-landmark",
                Text(args, LangKeys.Of(bearing.Landmark.Id)), Math.Round(bearing.Distance), Text(args, LangKeys.Of(bearing.Direction)))));
    }

    private TextCommandResult OnCorruption(TextCommandCallingArgs args)
    {
        IServerPlayer player = PlayerOf(args);
        string action = args[0] as string ?? Get;
        bool hasAmount = !args.Parsers[1].IsMissing;
        float amount = hasAmount ? (float)args[1] : 0;

        if (action != Get)
        {
            if (!args.Caller.HasPrivilege(Privilege.controlserver)) return Error(args, "whcore:error-no-privilege");
            if (!hasAmount && action != Cleanse) return Error(args, "whcore:error-amount-required");

            CorruptionState current = CorruptionSystem.Get(player.Entity);
            // Тестова Порча без джерела вважається Порчею Хаосу.
            CorruptionType type = current.Type == CorruptionType.None ? CorruptionType.Chaos : current.Type;
            switch (action)
            {
                case Add:
                    corruption.Set(player, new CorruptionState(current.Value + amount, type));
                    break;
                case SetValue:
                    corruption.Set(player, new CorruptionState(amount, type));
                    break;
                case Cleanse:
                    corruption.Cleanse(player, CleanseMethod.SigmarRitual, hasAmount ? amount : CorruptionCalculator.MaxValue);
                    break;
            }
        }

        CorruptionState state = CorruptionSystem.Get(player.Entity);
        return TextCommandResult.Success(Text(args, "whcore:corruption-status",
            Math.Round(state.Value, 1), Text(args, LangKeys.Of(state.Tier)), Text(args, LangKeys.Of(state.Type))));
    }

    private TextCommandResult OnReputation(TextCommandCallingArgs args)
    {
        IServerPlayer player = PlayerOf(args);

        if (args[0] is not string factionId)
        {
            if (factions.All.Count == 0) return Error(args, "whcore:error-no-factions");
            return TextCommandResult.Success(string.Join('\n', factions.All.Select(f => Describe(args, player, f))));
        }

        if (!factions.TryGet(factionId, out FactionDefinition? faction))
        {
            return Error(args, "whcore:error-unknown-faction", factionId, string.Join(", ", factions.All.Select(f => f.Id)));
        }

        if (args[1] is Add)
        {
            if (!args.Caller.HasPrivilege(Privilege.controlserver)) return Error(args, "whcore:error-no-privilege");
            if (args.Parsers[2].IsMissing) return Error(args, "whcore:error-amount-required");
            reputation.Add(player, faction, (int)args[2]);
        }

        return TextCommandResult.Success(Describe(args, player, faction));
    }

    private TextCommandResult OnSelfTest(TextCommandCallingArgs args)
    {
        (int passed, int total) = selfTest.Run();
        return passed == total
            ? TextCommandResult.Success(Text(args, "whcore:selftest-pass", passed, total))
            : Error(args, "whcore:selftest-fail", passed, total);
    }

    private static string Describe(TextCommandCallingArgs args, IServerPlayer player, FactionDefinition faction)
    {
        int value = ReputationSystem.GetLedger(player).Get(faction);
        return Text(args, "whcore:rep-status",
            Text(args, faction.NameKey), faction.Id, value, Text(args, LangKeys.Of(ReputationRules.GetStanding(value))));
    }

    private static IServerPlayer PlayerOf(TextCommandCallingArgs args) => (IServerPlayer)args.Caller.Player;

    private static TextCommandResult Error(TextCommandCallingArgs args, string key, params object[] values)
        => TextCommandResult.Error(Text(args, key, values));

    // У коопі кожен гравець бачить відповідь своєю мовою, тому Lang.GetL, а не Lang.Get з мовою сервера.
    private static string Text(TextCommandCallingArgs args, string key, params object[] values)
        => Lang.GetL(args.LanguageCode ?? Lang.CurrentLocale, key, values);
}
