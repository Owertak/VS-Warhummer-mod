using Cairo;
using WarhammerOldWorld.Core.Simulation.Domain;

namespace WarhammerOldWorld.Core.Simulation.Client;

/// <summary>Шрифти й слова, яких потребує художник. Винесено з нього, щоб прев'ю малювалося тим самим кодом без гри.</summary>
/// <param name="NameOf">Назва з ключів місця мовою гравця.</param>
/// <param name="Distance">Підпис лінійки масштабу: блоки в текст.</param>
public sealed record MapPainterText(string Font, Func<string, string> NameOf, Func<double, string> Distance);

/// <summary>
/// Малює поверх пергаменту все, що мусить лишатися чітким за будь-якого наближення: тракти, річки, Порчу,
/// кола подій, підписи й лінійку. Не знає про вікна гри: отримує лише полотно Cairo.
/// </summary>
public sealed class MapPainter(MapPainterText text)
{
    private const double InkRed = 0.20, InkGreen = 0.12, InkBlue = 0.06;
    private const double PaperRed = 0.96, PaperGreen = 0.90, PaperBlue = 0.76;

    /// <summary>Крок пунктиру шляху до мітки.</summary>
    private static readonly double[] WayDash = [9, 6];

    private readonly Dictionary<MapLine, (int X0, int Z0, int X1, int Z1)> bounds = [];

    /// <param name="player">Де стоїть гравець, у координатах карти, або null.</param>
    public void Paint(Context ctx, MapScene scene, StrategicMapView view, IReadOnlyList<MapIcon> icons, (double X, double Z)? player, bool corruption, double scale)
    {
        ctx.Save();
        ctx.LineJoin = LineJoin.Round;
        ctx.LineCap = LineCap.Round;
        if (view.Detail >= MapDetail.Wayside) Lines(ctx, scene.Atlas.Rivers, view, Water);
        if (view.Detail >= MapDetail.Roads) Lines(ctx, scene.Atlas.Roads, view, Road);
        if (corruption) Corruption(ctx, scene, view);
        Circles(ctx, icons, view, scale);
        if (player is { } from && scene.Waypoint is { } goal) Way(ctx, view, from, (goal.X, goal.Z), scale);
        Labels(ctx, icons, view, scale);
        Ruler(ctx, view, scale);
        ctx.Restore();
    }

    /// <summary>Стрілка власного гравця в квадраті size×size. Окрема картинка, щоб повертати її без перемальовування карти.</summary>
    /// <param name="heading">Радіани, нуль дивиться на північ, зростає за годинниковою стрілкою.</param>
    public static void Arrow(Context ctx, double size, double heading)
    {
        ctx.Save();
        ctx.Translate(size / 2, size / 2);
        ctx.Rotate(heading);
        ctx.MoveTo(0, -size * 0.42);
        ctx.LineTo(size * 0.28, size * 0.34);
        ctx.LineTo(0, size * 0.18);
        ctx.LineTo(-size * 0.28, size * 0.34);
        ctx.ClosePath();
        ctx.SetSourceRGBA(0.98, 0.93, 0.80, 1);
        ctx.LineWidth = size * 0.14;
        ctx.LineJoin = LineJoin.Round;
        ctx.StrokePreserve();
        ctx.SetSourceRGBA(0.70, 0.10, 0.08, 1);
        ctx.Fill();
        ctx.Restore();
    }

    private static void Water(Context ctx, MapLine line, StrategicMapView view)
    {
        double width = Math.Max(1.5, line.Width / view.BlocksPerPixel);
        ctx.SetSourceRGBA(0.22, 0.30, 0.33, 0.55);
        ctx.LineWidth = width + 1.6;
        ctx.StrokePreserve();
        ctx.SetSourceRGBA(0.47, 0.60, 0.62, 0.95);
        ctx.LineWidth = width;
        ctx.Stroke();
    }

    private static void Road(Context ctx, MapLine line, StrategicMapView view)
    {
        double width = Math.Clamp(line.Width / view.BlocksPerPixel, 1.3, 14);
        ctx.SetSourceRGBA(InkRed, InkGreen, InkBlue, 0.75);
        ctx.LineWidth = width + 1.6;
        ctx.StrokePreserve();
        ctx.SetSourceRGBA(0.80, 0.66, 0.43, 1);
        ctx.LineWidth = width;
        ctx.Stroke();
    }

    private void Lines(Context ctx, IReadOnlyList<MapLine> lines, StrategicMapView view, Action<Context, MapLine, StrategicMapView> stroke)
    {
        (double left, double top) = view.ScreenToWorld(-20, -20);
        (double right, double bottom) = view.ScreenToWorld(view.Width + 20, view.Height + 20);
        foreach (MapLine line in lines)
        {
            (int x0, int z0, int x1, int z1) = BoundsOf(line);
            if (line.Points.Count < 2 || x1 < left || x0 > right || z1 < top || z0 > bottom) continue;
            bool drawing = false;
            for (int i = 1; i < line.Points.Count; i++)
            {
                (int ax, int az) = line.Points[i - 1];
                (int bx, int bz) = line.Points[i];
                // На найбільшому наближенні решта тракту лежить за мільйон пікселів звідси, а координати Cairo скінченні.
                if (Math.Max(ax, bx) < left || Math.Min(ax, bx) > right || Math.Max(az, bz) < top || Math.Min(az, bz) > bottom)
                {
                    drawing = false;
                    continue;
                }

                if (!drawing)
                {
                    (double sx, double sy) = view.WorldToScreen(ax, az);
                    ctx.MoveTo(sx, sy);
                    drawing = true;
                }

                (double ex, double ey) = view.WorldToScreen(bx, bz);
                ctx.LineTo(ex, ey);
            }

            stroke(ctx, line, view);
        }
    }

    private (int X0, int Z0, int X1, int Z1) BoundsOf(MapLine line)
    {
        if (bounds.TryGetValue(line, out (int, int, int, int) known)) return known;
        return bounds[line] = line.Points.Count == 0 ? default : (line.Points.Min(p => p.X), line.Points.Min(p => p.Z), line.Points.Max(p => p.X), line.Points.Max(p => p.Z));
    }

    private static void Corruption(Context ctx, MapScene scene, StrategicMapView view)
    {
        foreach (CorruptionZone zone in scene.Atlas.Corruption.Concat(scene.LiveCorruption))
        {
            (double x, double y) = view.WorldToScreen(zone.X, zone.Z);
            double radius = zone.Radius / view.BlocksPerPixel;
            if (radius < 1 || x + radius < 0 || y + radius < 0 || x - radius > view.Width || y - radius > view.Height) continue;
            using var fade = new RadialGradient(x, y, 0, x, y, radius);
            fade.AddColorStop(0, new Color(0.42, 0.06, 0.34, 0.62 * zone.Strength));
            fade.AddColorStop(0.55, new Color(0.34, 0.10, 0.38, 0.34 * zone.Strength));
            fade.AddColorStop(0.85, new Color(0.24, 0.44, 0.14, 0.16 * zone.Strength));
            fade.AddColorStop(1, new Color(0.24, 0.44, 0.14, 0));
            ctx.SetSource(fade);
            ctx.Rectangle(Math.Max(0, x - radius), Math.Max(0, y - radius), Math.Min(view.Width, 2 * radius), Math.Min(view.Height, 2 * radius));
            ctx.Fill();
        }
    }

    private static void Circles(Context ctx, IReadOnlyList<MapIcon> icons, StrategicMapView view, double scale)
    {
        foreach (MapIcon icon in icons.Where(i => i.Radius > 0))
        {
            double radius = icon.Radius / view.BlocksPerPixel;
            if (radius < icon.Size * 0.7 || radius > 4 * (view.Width + view.Height)) continue;
            bool rumour = icon.Kind == MarkerKind.Rumour;
            ctx.NewPath();
            ctx.Arc(icon.ScreenX, icon.ScreenY, radius, 0, Math.Tau);
            ctx.SetSourceRGBA(rumour ? InkRed : 0.62, rumour ? InkGreen : 0.10, rumour ? InkBlue : 0.06, rumour ? 0.06 : 0.10);
            ctx.FillPreserve();
            ctx.SetSourceRGBA(rumour ? InkRed : 0.62, rumour ? InkGreen : 0.10, rumour ? InkBlue : 0.06, 0.65);
            ctx.LineWidth = 1.6 * scale;
            ctx.SetDash(rumour ? [4 * scale, 5 * scale] : [], 0);
            ctx.Stroke();
            ctx.SetDash([], 0);
        }
    }

    private static void Way(Context ctx, StrategicMapView view, (double X, double Z) from, (double X, double Z) to, double scale)
    {
        (double ax, double ay) = view.WorldToScreen(from.X, from.Z);
        (double bx, double by) = view.WorldToScreen(to.X, to.Z);
        // Ту саму причину має обрізання трактів: далекий кінець відрізка може не вміститися в координати Cairo.
        double reach = 8 * (view.Width + view.Height), length = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
        if (length > reach)
        {
            bool nearTarget = Math.Abs(bx) + Math.Abs(by) < Math.Abs(ax) + Math.Abs(ay);
            if (nearTarget) (ax, ay) = (bx + (ax - bx) / length * reach, by + (ay - by) / length * reach);
            else (bx, by) = (ax + (bx - ax) / length * reach, ay + (by - ay) / length * reach);
        }

        ctx.MoveTo(ax, ay);
        ctx.LineTo(bx, by);
        ctx.SetSourceRGBA(0.98, 0.93, 0.80, 0.85);
        ctx.LineWidth = 5 * scale;
        ctx.StrokePreserve();
        ctx.SetSourceRGBA(0.62, 0.10, 0.06, 1);
        ctx.LineWidth = 2.4 * scale;
        ctx.SetDash([WayDash[0] * scale, WayDash[1] * scale], 0);
        ctx.Stroke();
        ctx.SetDash([], 0);
    }

    // Важливіші підписи стають першими, решта лягає лише туди, де лишилося місце.
    private void Labels(Context ctx, IReadOnlyList<MapIcon> icons, StrategicMapView view, double scale)
    {
        List<(double X0, double Y0, double X1, double Y1)> taken = [.. icons.Where(i => i.Size >= 20 * scale).Select(i => (Icon: i, Half: i.Size * (i.Pulses ? 0.85 : 0.4)))
            .Select(i => (i.Icon.ScreenX - i.Half, i.Icon.ScreenY - i.Half, i.Icon.ScreenX + i.Half, i.Icon.ScreenY + i.Half))];
        foreach (MapIcon icon in icons.Where(i => i.Name.Length > 0 && Labelled(i, view.Detail)).OrderByDescending(Importance))
        {
            bool mark = icon.Kind is not null || icon.Icon == StrategicAtlas.WoodIcon;
            double size = (Importance(icon) >= 30 ? 15 : icon.Kind is null && icon.Size < 26 * scale ? 11.5 : 13) * scale;
            ctx.SelectFontFace(text.Font, mark ? FontSlant.Italic : FontSlant.Normal, FontWeight.Bold);
            ctx.SetFontSize(size);
            string name = text.NameOf(icon.Name);
            TextExtents extents = ctx.TextExtents(name);
            double x = icon.ScreenX - extents.Width / 2 - extents.XBearing;
            // Подія світиться кільцем, ширшим за знак: підпис має лягти поза ним.
            double half = icon.Size * (icon.Pulses ? 0.95 : 0.5);
            double[] lines = [icon.ScreenY + half + size * 0.95, icon.ScreenY - half - size * 0.35];
            foreach (double y in lines)
            {
                (double X0, double Y0, double X1, double Y1) box = (x - 3, y - size, x + extents.Width + 3, y + size * 0.3);
                if (taken.Any(t => t.X0 < box.X1 && t.X1 > box.X0 && t.Y0 < box.Y1 && t.Y1 > box.Y0)) continue;
                taken.Add(box);
                ctx.MoveTo(x, y);
                ctx.TextPath(name);
                ctx.SetSourceRGBA(PaperRed, PaperGreen, PaperBlue, 0.9);
                ctx.LineWidth = 3.4 * scale;
                ctx.StrokePreserve();
                if (icon.Kind == MarkerKind.Event) ctx.SetSourceRGBA(0.55, 0.07, 0.05, 1);
                else ctx.SetSourceRGBA(InkRed, InkGreen, InkBlue, 1);
                ctx.Fill();
                break;
            }
        }
    }

    private static bool Labelled(MapIcon icon, MapDetail detail) => icon.Kind switch
    {
        null => icon.Icon.StartsWith("crest-", StringComparison.Ordinal) || icon.Icon == StrategicAtlas.WoodIcon || detail >= MapDetail.Wayside && icon.Icon != "bridge",
        MarkerKind.Event or MarkerKind.SpecialSite or MarkerKind.Player => true,
        MarkerKind.WildPlace or MarkerKind.Monument => true,
        _ => false
    };

    private static double Importance(MapIcon icon) => icon.Kind switch
    {
        MarkerKind.Event => 100,
        MarkerKind.Player => 90,
        MarkerKind.SpecialSite => 50,
        null when icon.Icon.StartsWith("crest-", StringComparison.Ordinal) => icon.Size,
        null when icon.Icon == StrategicAtlas.WoodIcon => 20,
        _ => 1
    };

    private void Ruler(Context ctx, StrategicMapView view, double scale)
    {
        double most = 190 * scale * view.BlocksPerPixel, step = Math.Pow(10, Math.Floor(Math.Log10(most)));
        double blocks = new[] { 5, 2, 1 }.Select(m => m * step).First(b => b <= most), length = blocks / view.BlocksPerPixel;
        double x = 18 * scale, y = view.Height - 18 * scale;
        for (int i = 0; i < 4; i++)
        {
            ctx.Rectangle(x + length * i / 4, y - 7 * scale, length / 4, 7 * scale);
            if (i % 2 == 0) ctx.SetSourceRGBA(InkRed, InkGreen, InkBlue, 1);
            else ctx.SetSourceRGBA(PaperRed, PaperGreen, PaperBlue, 1);
            ctx.Fill();
        }

        ctx.Rectangle(x, y - 7 * scale, length, 7 * scale);
        ctx.SetSourceRGBA(InkRed, InkGreen, InkBlue, 1);
        ctx.LineWidth = scale;
        ctx.Stroke();
        ctx.SelectFontFace(text.Font, FontSlant.Normal, FontWeight.Bold);
        ctx.SetFontSize(13 * scale);
        ctx.MoveTo(x, y - 12 * scale);
        ctx.TextPath(text.Distance(blocks));
        ctx.SetSourceRGBA(PaperRed, PaperGreen, PaperBlue, 0.9);
        ctx.LineWidth = 3 * scale;
        ctx.StrokePreserve();
        ctx.SetSourceRGBA(InkRed, InkGreen, InkBlue, 1);
        ctx.Fill();
    }
}
