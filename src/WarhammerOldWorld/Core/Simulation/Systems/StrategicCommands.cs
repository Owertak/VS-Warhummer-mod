using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Simulation.Domain;
using WarhammerOldWorld.Core.Systems;
using WarhammerOldWorld.Core.Wilderness.Domain;

namespace WarhammerOldWorld.Core.Simulation.Systems;

/// <summary>/wh_event для адміністратора й /wh_site_info для всіх.</summary>
public sealed class StrategicCommands(OldWorldMapSystem map, StrategicSystem strategy)
{
    public void Register(ICoreServerAPI api)
    {
        CommandArgumentParsers parsers = api.ChatCommands.Parsers;
        api.ChatCommands.Create("wh_event")
            .WithDescription(Lang.Get("wholdworld:command-event"))
            .RequiresPrivilege(Privilege.controlserver)
            .BeginSubCommand("trigger")
            .WithDescription(Lang.Get("wholdworld:command-event-trigger"))
            .WithArgs(parsers.Word("type", Enum.GetNames<WorldEventType>()), parsers.OptionalWord("city"))
            .HandleWith(OnTrigger)
            .EndSubCommand()
            .BeginSubCommand("list")
            .WithDescription(Lang.Get("wholdworld:command-event-list"))
            .HandleWith(OnList)
            .EndSubCommand();

        api.ChatCommands.Create("wh_site_info")
            .WithDescription(Lang.Get("wholdworld:command-site-info"))
            .RequiresPrivilege(Privilege.chat)
            .WithArgs(parsers.OptionalWord("site"))
            .HandleWith(OnSite);
    }

    private TextCommandResult OnTrigger(TextCommandCallingArgs args)
    {
        if (strategy.Engine is not { } engine) return Error(args, "wholdworld:error-no-old-world");
        string word = (string)args[0];
        if (StrategicSimulationEngine.FindType(word) is not { } type) return Error(args, "wholdworld:error-unknown-event", word, string.Join(", ", Enum.GetNames<WorldEventType>()));
        string? city = (args[1] as string)?.Trim().ToLowerInvariant().Replace('-', '_');
        if (city is not null && engine.Map.Find(city) is null) return Error(args, "wholdworld:error-unknown-place", city);
        if (engine.Trigger(type, city) is not { } started) return Error(args, "wholdworld:error-event-no-place");
        return TextCommandResult.Success(Describe(args, engine, started));
    }

    private TextCommandResult OnList(TextCommandCallingArgs args)
    {
        if (strategy.Engine is not { } engine) return Error(args, "wholdworld:error-no-old-world");
        return TextCommandResult.Success(engine.State.Events.Count == 0
            ? Text(args, "wholdworld:event-none")
            : string.Join('\n', engine.State.Events.Select(e => Describe(args, engine, e))));
    }

    private static string Describe(TextCommandCallingArgs args, StrategicSimulationEngine engine, WorldEvent worldEvent)
        => Text(args, "wholdworld:event-line", Text(args, engine.DefinitionOf(worldEvent).NameKey), Text(args, engine.Map.Find(worldEvent.Place)!.NameKey),
            worldEvent.Permanent ? "-" : Math.Ceiling((worldEvent.EndsAt - engine.State.LastHours) / 24).ToString());

    private TextCommandResult OnSite(TextCommandCallingArgs args)
    {
        IReadOnlyList<SpecialWorldSite> sites = map.Reference.Home.Settlements.Catalog.SpecialSites;
        string id = (args[0] as string ?? "").Trim().ToLowerInvariant().Replace('-', '_');
        if (id.Length == 0) return TextCommandResult.Success(Text(args, "wholdworld:site-info-all", string.Join(", ", sites.Select(s => $"{Text(args, s.NameKey)} ({s.Id})"))));
        if (sites.FirstOrDefault(s => s.Id == id) is not { } site) return Error(args, "wholdworld:error-unknown-place", id);

        List<string> lines = [Text(args, "wholdworld:site-info", Text(args, site.NameKey), site.Danger), Text(args, site.LoreKey)];
        if (args.Caller.Entity is { } entity)
        {
            (double x, double z) = map.ToMapCoordinates(entity.Pos);
            (double siteX, double siteZ) = strategy.PlaceOf(site);
            double distance = Math.Sqrt((siteX - x) * (siteX - x) + (siteZ - z) * (siteZ - z));
            // Точну відстань знає лише той, хто там був. Решті вистачить напряму й приблизних кілометрів.
            bool known = args.Caller.Player is IServerPlayer player && strategy.KnowledgeOf(player).Discovered.Contains(site.Id);
            lines.Add(Text(args, known ? "wholdworld:site-info-way" : "wholdworld:site-info-rumour", known ? Math.Round(distance) : Math.Round(distance / 1000) * 1000,
                Text(args, LangKeys.Of(Compass.FromOffset(siteX - x, siteZ - z)))));
        }

        return TextCommandResult.Success(string.Join('\n', lines));
    }

    private static TextCommandResult Error(TextCommandCallingArgs args, string key, params object[] values) => TextCommandResult.Error(Text(args, key, values));

    private static string Text(TextCommandCallingArgs args, string key, params object[] values) => Lang.GetL(args.LanguageCode ?? Lang.CurrentLocale, key, values);
}
