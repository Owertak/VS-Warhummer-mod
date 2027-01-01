using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Core.Simulation.Domain;
using WarhammerOldWorld.Core.Wilderness.Systems;

namespace WarhammerOldWorld.Core.Simulation.Client;

/// <summary>Що показує полотно карти. Вікно лише читає й передає дії гравця.</summary>
public interface IMapModel
{
    MapScene Scene { get; }

    StrategicMapView View { get; }

    /// <summary>Порчу видно лише тоді, коли гравець увімкнув цей шар.</summary>
    bool ShowCorruption { get; }

    LoadedTexture Parchment { get; }

    (double X, double Z) Player { get; }

    /// <summary>Радіани за годинниковою стрілкою від півночі.</summary>
    double Heading { get; }

    void SetWaypoint(double x, double z);

    void ClearWaypoint();
}

/// <summary>Полотно карти: пергамент, чіткі лінії й підписи поверх, знаки та підказка під курсором.</summary>
public sealed class StrategicMapElement : GuiElement
{
    /// <summary>Підписи й тракти перемальовує процесор, тому під час руху камери не частіше ніж раз на стільки мілісекунд.</summary>
    private const long RepaintMs = 45;

    private const double WheelStep = 1.22;
    private const int DragThreshold = 4;

    private readonly IMapModel model;
    private readonly MapPainter painter;
    private readonly Dictionary<string, LoadedTexture> textures = [];
    private readonly Vec4f tint = new(1, 1, 1, 1);
    private LoadedTexture overlay, arrow, tip;
    private List<MapIcon> icons = [];
    private (double CenterX, double CenterY, double Zoom) painted;
    private (int Scene, bool Corruption, int PlayerX, int PlayerZ) paintedState = (-1, false, 0, 0);
    private long paintedAt;
    private double arrowHeading = double.NaN;
    private string tipText = "";
    private (int X, int Y)? grabbed;
    private bool dragged;

    public StrategicMapElement(ICoreClientAPI capi, ElementBounds bounds, IMapModel model) : base(capi, bounds)
    {
        this.model = model;
        overlay = new LoadedTexture(capi);
        arrow = new LoadedTexture(capi);
        tip = new LoadedTexture(capi);
        painter = new MapPainter(new MapPainterText(GuiStyle.DecorativeFontName, PlaceNames.Of, blocks => Lang.Get("wholdworld:map-blocks", Spaced(blocks))));
    }

    /// <summary>12 300 читається швидше за 12300 будь-якою мовою.</summary>
    public static string Spaced(double blocks) => Math.Round(blocks).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');

    public override void ComposeElements(Context ctxStatic, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        model.View.Resize(Bounds.InnerWidth, Bounds.InnerHeight);
        // За краєм карти лежить темний стіл, а не дірка у вікні.
        ctxStatic.SetSourceRGBA(0.13, 0.09, 0.06, 1);
        ctxStatic.Rectangle(Bounds.drawX, Bounds.drawY, Bounds.InnerWidth, Bounds.InnerHeight);
        ctxStatic.Fill();
        paintedState = (-1, false, 0, 0);
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        StrategicMapView view = model.View;
        api.Render.PushScissor(Bounds, true);
        (double left, double top) = ((0 - view.CenterX) * view.Zoom + view.Width / 2, (0 - view.CenterY) * view.Zoom + view.Height / 2);
        float size = (float)(StrategicMapView.TextureSize * view.Zoom);
        api.Render.Render2DTexture(model.Parchment.TextureId, (float)(Bounds.renderX + left), (float)(Bounds.renderY + top), size, size);

        icons = model.Scene.Icons(view, RuntimeEnv.GUIScale);
        double beat = (Math.Sin(api.ElapsedMilliseconds / 260.0) + 1) / 2;
        foreach (MapIcon icon in icons.Where(i => i.Pulses)) DrawHalo(icon, beat);

        Repaint(view);
        // Між перемальовуваннями шар їде й розтягується разом із пергаментом.
        double ratio = view.Zoom / painted.Zoom;
        double shiftX = (painted.CenterX - view.CenterX) * view.Zoom + view.Width / 2 * (1 - ratio);
        double shiftY = (painted.CenterY - view.CenterY) * view.Zoom + view.Height / 2 * (1 - ratio);
        api.Render.Render2DTexturePremultipliedAlpha(overlay.TextureId, Bounds.renderX + shiftX, Bounds.renderY + shiftY, overlay.Width * ratio, overlay.Height * ratio, 51);

        foreach (MapIcon icon in icons) Draw(icon, beat);
        DrawPlayer(view);
        api.Render.PopScissor();
        // Поза ножицями: підказка біля краю карти виходить за полотно.
        DrawTip();
    }

    // Малює лише звідси: у PostRender гра 1.22 вже вимкнула шейдер gui, і будь-яка картинка там валить клієнт.
    private void DrawTip()
    {
        int mouseX = api.Input.MouseX, mouseY = api.Input.MouseY;
        if (grabbed is not null || !IsPositionInside(mouseX, mouseY)) return;
        string text = Describe(mouseX - Bounds.renderX, mouseY - Bounds.renderY);
        if (text != tipText)
        {
            tipText = text;
            var background = new TextBackground { FillColor = GuiStyle.DialogStrongBgColor, Padding = 6, Radius = 2, BorderWidth = 1, BorderColor = GuiStyle.DialogBorderColor };
            api.Gui.TextTexture.GenOrUpdateTextTexture(text, CairoFont.WhiteDetailText(), ref tip, background);
        }

        // Підказка не повинна вилазити за край екрана.
        float x = Math.Min(mouseX + 18, api.Render.FrameWidth - tip.Width - 4), y = Math.Min(mouseY + 18, api.Render.FrameHeight - tip.Height - 4);
        api.Render.Render2DLoadedTexture(tip, x, y, 300);
    }

    public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
    {
        args.Handled = true;
        double x = args.X - Bounds.absX, y = args.Y - Bounds.absY;
        if (args.Button == EnumMouseButton.Right)
        {
            if (MapScene.HitTest(icons, x, y) is { Id: "w" })
            {
                model.ClearWaypoint();
                return;
            }

            // Мітка на знаку стає рівно в його точку: до міста, а не до випадкового пікселя поруч.
            (double worldX, double worldZ) = MapScene.HitTest(icons, x, y) is { } icon ? (icon.X, icon.Z) : model.View.ScreenToWorld(x, y);
            model.SetWaypoint(worldX, worldZ);
            return;
        }

        if (args.Button == EnumMouseButton.Left) (grabbed, dragged) = ((args.X, args.Y), false);
    }

    public override void OnMouseMove(ICoreClientAPI api, MouseEvent args)
    {
        if (grabbed is not { } from) return;
        int dx = args.X - from.X, dy = args.Y - from.Y;
        if (!dragged && Math.Abs(dx) + Math.Abs(dy) < DragThreshold) return;
        model.View.Pan(dx, dy);
        (grabbed, dragged) = ((args.X, args.Y), true);
        args.Handled = true;
    }

    public override void OnMouseUp(ICoreClientAPI api, MouseEvent args) => grabbed = null;

    public override void OnMouseWheel(ICoreClientAPI api, MouseWheelEventArgs args)
    {
        if (!IsPositionInside(api.Input.MouseX, api.Input.MouseY)) return;
        model.View.ZoomAt(Math.Pow(WheelStep, args.deltaPrecise), api.Input.MouseX - Bounds.absX, api.Input.MouseY - Bounds.absY);
        args.SetHandled();
    }

    public override void Dispose()
    {
        overlay.Dispose();
        arrow.Dispose();
        tip.Dispose();
        // Картинками знаків володіє кеш гри, їх тут не звільняємо.
        textures.Clear();
        base.Dispose();
    }

    private void Repaint(StrategicMapView view)
    {
        (double X, double Z) player = model.Player;
        // Лінія до мітки тягнеться за гравцем, але не частіше ніж раз на піксель.
        int playerX = (int)(player.X / view.BlocksPerPixel), playerZ = (int)(player.Z / view.BlocksPerPixel);
        if (model.Scene.Waypoint is null) (playerX, playerZ) = (0, 0);
        (int, bool, int, int) state = (model.Scene.Revision, model.ShowCorruption, playerX, playerZ);
        (double, double, double) camera = (view.CenterX, view.CenterY, view.Zoom);
        long now = api.ElapsedMilliseconds;
        bool first = overlay.TextureId == 0;
        if (!first && (state == paintedState && camera == painted || now - paintedAt < RepaintMs)) return;

        int width = (int)Math.Ceiling(view.Width), height = (int)Math.Ceiling(view.Height);
        using var surface = new ImageSurface(Format.Argb32, width, height);
        using Context ctx = GenContext(surface);
        painter.Paint(ctx, model.Scene, view, model.Scene.Icons(view, RuntimeEnv.GUIScale), player, model.ShowCorruption, RuntimeEnv.GUIScale);
        generateTexture(surface, ref overlay);
        (painted, paintedState, paintedAt) = (camera, state, now);
    }

    private void Draw(MapIcon icon, double beat)
    {
        double size = icon.Pulses ? icon.Size * (0.94 + 0.16 * beat) : icon.Size;
        api.Render.Render2DTexture(TextureOf(icon.Icon).TextureId, (float)(Bounds.renderX + icon.ScreenX - size / 2), (float)(Bounds.renderY + icon.ScreenY - size / 2), (float)size, (float)size, 53);
    }

    // Сяйво лежить під підписами, інакше воно з'їдало б назву події.
    private void DrawHalo(MapIcon icon, double beat)
    {
        double size = icon.Size * (1.5 + 0.6 * beat);
        tint.W = (float)(0.85 - 0.55 * beat);
        api.Render.Render2DTexture(TextureOf("halo").TextureId, (float)(Bounds.renderX + icon.ScreenX - size / 2), (float)(Bounds.renderY + icon.ScreenY - size / 2), (float)size, (float)size, 50.5f, tint);
    }

    private void DrawPlayer(StrategicMapView view)
    {
        double size = scaled(34);
        if (double.IsNaN(arrowHeading) || Math.Abs(arrowHeading - model.Heading) > 0.06)
        {
            arrowHeading = model.Heading;
            using var surface = new ImageSurface(Format.Argb32, (int)size, (int)size);
            using Context ctx = GenContext(surface);
            MapPainter.Arrow(ctx, size, arrowHeading);
            generateTexture(surface, ref arrow);
        }

        (double x, double y) = view.WorldToScreen(model.Player.X, model.Player.Z);
        api.Render.Render2DTexturePremultipliedAlpha(arrow.TextureId, Bounds.renderX + x - size / 2, Bounds.renderY + y - size / 2, size, size, 54);
    }

    private LoadedTexture TextureOf(string icon)
    {
        if (textures.TryGetValue(icon, out LoadedTexture? texture)) return texture;
        texture = new LoadedTexture(api);
        api.Render.GetOrLoadTexture(new AssetLocation("wholdworld", "gui/map/" + icon + ".png"), ref texture);
        return textures[icon] = texture;
    }

    private string Describe(double x, double y)
    {
        (double worldX, double worldZ) = model.View.ScreenToWorld(x, y);
        List<string> lines = [];
        if (MapScene.HitTest(icons, x, y) is { } icon)
        {
            (worldX, worldZ) = (icon.X, icon.Z);
            lines.Add(icon.Kind switch
            {
                MarkerKind.Player => icon.Name,
                MarkerKind.Waypoint when icon.Name.Length > 0 => Lang.Get("wholdworld:map-waypoint-of", icon.Name),
                MarkerKind.Waypoint => Lang.Get("wholdworld:map-waypoint"),
                _ => PlaceNames.Of(icon.Name)
            });
            if (icon.Detail.Length > 0) lines.Add(Lang.Get(icon.Kind == MarkerKind.Traveller ? "wholdworld:map-heading-to" : "wholdworld:map-near", PlaceNames.Of(icon.Detail)));
        }

        double distance = Math.Sqrt((worldX - model.Player.X) * (worldX - model.Player.X) + (worldZ - model.Player.Z) * (worldZ - model.Player.Z));
        lines.Add(Lang.Get("wholdworld:map-distance", Spaced(distance), TravelTime.Minutes(distance, TravelTime.Walking), TravelTime.Minutes(distance, TravelTime.Riding)));
        return string.Join('\n', lines);
    }
}
