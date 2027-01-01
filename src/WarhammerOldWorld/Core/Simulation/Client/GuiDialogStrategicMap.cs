using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using WarhammerOldWorld.Core.Simulation.Domain;

namespace WarhammerOldWorld.Core.Simulation.Client;

/// <summary>Стратегічна карта на K: ліворуч континент, праворуч Хроніка. Телепорту тут немає і не буде.</summary>
public sealed class GuiDialogStrategicMap : GuiDialog
{
    public const string HotkeyCode = "wholdworld-map";

    private const double Margin = 24, Side = 290, Title = 32, Gap = 10, ButtonHeight = 28, InfoHeight = 92;

    private readonly StrategicMapClient model;
    private (int Width, int Height, float Scale) composedFor;
    private string info = "";

    public GuiDialogStrategicMap(ICoreClientAPI capi, StrategicMapClient model) : base(capi) => this.model = model;

    public override string ToggleKeyCombinationCode => HotkeyCode;

    public override bool PrefersUngrabbedMouse => true;

    public override void OnGuiOpened()
    {
        Compose();
        base.OnGuiOpened();
    }

    public override void OnGuiClosed()
    {
        base.OnGuiClosed();
        model.Closed();
    }

    public override void OnRenderGUI(float deltaTime)
    {
        // Вікно займає майже весь екран, тому змінюється разом із ним.
        if (composedFor != Screen()) Compose();
        string now = WaypointInfo();
        if (now != info)
        {
            info = now;
            SingleComposer.GetDynamicText("waypoint").SetNewText(now);
        }

        base.OnRenderGUI(deltaTime);
    }

    private (int, int, float) Screen() => (capi.Render.FrameWidth, capi.Render.FrameHeight, RuntimeEnv.GUIScale);

    private void Compose()
    {
        composedFor = Screen();
        double width = Math.Max(760, capi.Render.FrameWidth / RuntimeEnv.GUIScale - 2 * Margin), height = Math.Max(480, capi.Render.FrameHeight / RuntimeEnv.GUIScale - 2 * Margin);
        ElementBounds dialog = ElementBounds.Fixed(EnumDialogArea.CenterMiddle, 0, 0, width, height);
        ElementBounds background = ElementBounds.Fixed(0, 0, width, height);
        double mapWidth = width - Side - 3 * Gap, top = Title + Gap, sideX = mapWidth + 2 * Gap, half = (Side - Gap) / 2;
        double chronicleTop = top + 2 * (ButtonHeight + Gap) + InfoHeight + 26;
        ElementBounds map = ElementBounds.Fixed(Gap, top, mapWidth, height - top - Gap);
        ElementBounds chronicle = ElementBounds.Fixed(sideX, chronicleTop, Side, height - chronicleTop - Gap);

        SingleComposer?.Dispose();
        SingleComposer = capi.Gui.CreateCompo("wholdworld-strategic-map", dialog)
            .AddShadedDialogBG(background)
            .AddDialogTitleBar(Lang.Get("wholdworld:map-title"), () => TryClose())
            .AddInteractiveElement(new StrategicMapElement(capi, map, model), "map")
            .AddSmallButton(Lang.Get("wholdworld:map-button-me"), Do(model.LookAtPlayer), ElementBounds.Fixed(sideX, top, half, ButtonHeight))
            .AddSmallButton(Lang.Get("wholdworld:map-button-all"), Do(model.LookAtAll), ElementBounds.Fixed(sideX + half + Gap, top, half, ButtonHeight))
            .AddSmallButton(Lang.Get("wholdworld:map-button-corruption"), Do(model.ToggleCorruption), ElementBounds.Fixed(sideX, top + ButtonHeight + Gap, half, ButtonHeight))
            .AddSmallButton(Lang.Get("wholdworld:map-button-clear"), Do(model.ClearWaypoint), ElementBounds.Fixed(sideX + half + Gap, top + ButtonHeight + Gap, half, ButtonHeight))
            .AddDynamicText(info = WaypointInfo(), CairoFont.WhiteDetailText(), ElementBounds.Fixed(sideX, top + 2 * (ButtonHeight + Gap), Side, InfoHeight), "waypoint")
            .AddStaticText(Lang.Get("wholdworld:chronicle-title"), CairoFont.WhiteSmallishText(), ElementBounds.Fixed(sideX, chronicleTop - 26, Side, 24))
            .AddInteractiveElement(new ChronicleElement(capi, chronicle, () => model.Scene, entry => model.View.LookAt(entry.X, entry.Z, Math.Max(model.View.Zoom, 2.6))), "chronicle")
            .Compose();
    }

    private string WaypointInfo()
    {
        if (model.Scene.Waypoint is not { } goal) return Lang.Get("wholdworld:map-no-waypoint");
        (double x, double z) = model.Player;
        double distance = Math.Sqrt((goal.X - x) * (goal.X - x) + (goal.Z - z) * (goal.Z - z));
        return Lang.Get("wholdworld:map-waypoint-info", StrategicMapElement.Spaced(distance), TravelTime.Minutes(distance, TravelTime.Walking),
            TravelTime.Minutes(distance, TravelTime.Riding), TravelTime.Minutes(distance, TravelTime.Barge));
    }

    private static ActionConsumable Do(Action action) => () =>
    {
        action();
        return true;
    };
}
