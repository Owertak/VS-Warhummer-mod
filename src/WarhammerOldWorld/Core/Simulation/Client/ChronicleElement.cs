using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using WarhammerOldWorld.Core.Simulation.Domain;

namespace WarhammerOldWorld.Core.Simulation.Client;

/// <summary>Сувій Хроніки: коліщатко гортає, клік переводить карту туди, де це сталося.</summary>
public sealed class ChronicleElement : GuiElement
{
    private const double Padding = 8, DateSize = 12, WheelStep = 48;

    private readonly Func<MapScene> scene;
    private readonly Action<ChronicleEntry> choose;
    private readonly CairoFont dateFont = CairoFont.WhiteDetailText().WithColor([0.45, 0.13, 0.08, 1]).WithWeight(FontWeight.Bold);
    private readonly CairoFont textFont = CairoFont.WhiteDetailText().WithColor([0.17, 0.10, 0.05, 1]);
    private readonly List<(double Top, double Bottom, ChronicleEntry Entry)> rows = [];
    private LoadedTexture texture;
    private int painted = -1;
    private double scroll, total;
    private ChronicleEntry? hovered, paintedHover;

    public ChronicleElement(ICoreClientAPI capi, ElementBounds bounds, Func<MapScene> scene, Action<ChronicleEntry> choose) : base(capi, bounds)
    {
        (this.scene, this.choose) = (scene, choose);
        texture = new LoadedTexture(capi);
    }

    public override void ComposeElements(Context ctxStatic, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        painted = -1;
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        hovered = RowAt(api.Input.MouseX, api.Input.MouseY);
        // Revision росте щосекунди від караванів, а сувій змінюється лише з новим записом.
        int newest = scene().Chronicle.Count == 0 ? 0 : scene().Chronicle[0].Sequence;
        if (newest != painted || hovered != paintedHover || texture.TextureId == 0) Paint(newest);
        api.Render.Render2DTexturePremultipliedAlpha(texture.TextureId, Bounds.renderX, Bounds.renderY, texture.Width, texture.Height);
    }

    public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
    {
        if (RowAt(args.X, args.Y) is not { } entry) return;
        args.Handled = true;
        api.Gui.PlaySound("menubutton_press");
        choose(entry);
    }

    public override void OnMouseWheel(ICoreClientAPI api, MouseWheelEventArgs args)
    {
        if (!IsPositionInside(api.Input.MouseX, api.Input.MouseY)) return;
        scroll = Math.Clamp(scroll - args.deltaPrecise * scaled(WheelStep), 0, Math.Max(0, total - Bounds.InnerHeight));
        painted = -1;
        args.SetHandled();
    }

    public override void Dispose()
    {
        texture.Dispose();
        // Шрифти тут не звільняємо: CairoFont.Dispose у 1.22.8 падає на шрифті, яким ще не малювали, і обриває решту прибирання.
        base.Dispose();
    }

    private ChronicleEntry? RowAt(int mouseX, int mouseY)
    {
        if (!IsPositionInside(mouseX, mouseY)) return null;
        double y = mouseY - Bounds.absY + scroll;
        return rows.FirstOrDefault(r => y >= r.Top && y < r.Bottom).Entry;
    }

    private void Paint(int newest)
    {
        int width = Bounds.OuterWidthInt, height = Bounds.OuterHeightInt;
        using var surface = new ImageSurface(Format.Argb32, width, height);
        using Context ctx = GenContext(surface);
        ctx.SetSourceRGBA(0.90, 0.82, 0.65, 1);
        ctx.Paint();
        rows.Clear();
        double pad = scaled(Padding), y = pad, inner = width - 2 * pad;
        if (scene().Chronicle.Count == 0) api.Gui.Text.AutobreakAndDrawMultilineTextAt(ctx, textFont, Lang.Get("wholdworld:chronicle-empty"), pad, y, inner);
        foreach (ChronicleEntry entry in scene().Chronicle)
        {
            string text = ChronicleText.Of(entry);
            double top = y - pad / 2, dateHeight = scaled(DateSize) * 1.35, textHeight = api.Gui.Text.GetMultilineTextHeight(textFont, text, inner);
            double bottom = y + dateHeight + textHeight + pad / 2;
            rows.Add((top, bottom, entry));
            if (bottom > scroll && top < scroll + height)
            {
                if (entry == hovered)
                {
                    ctx.SetSourceRGBA(0.55, 0.36, 0.15, 0.22);
                    ctx.Rectangle(0, top - scroll, width, bottom - top);
                    ctx.Fill();
                }

                api.Gui.Text.AutobreakAndDrawMultilineTextAt(ctx, dateFont, ChronicleText.Date(entry), pad, y - scroll, inner);
                api.Gui.Text.AutobreakAndDrawMultilineTextAt(ctx, textFont, text, pad, y - scroll + dateHeight, inner);
                ctx.SetSourceRGBA(0.35, 0.22, 0.10, 0.35);
                ctx.LineWidth = 1;
                ctx.MoveTo(pad, bottom - scroll + 0.5);
                ctx.LineTo(width - pad, bottom - scroll + 0.5);
                ctx.Stroke();
            }

            y = bottom + pad / 2;
        }

        total = y;
        generateTexture(surface, ref texture);
        (painted, paintedHover) = (newest, hovered);
    }
}
