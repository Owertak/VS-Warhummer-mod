namespace WarhammerOldWorld.Core.Simulation.Domain;

public readonly record struct LabelBox(double X0, double Y0, double X1, double Y1)
{
    public bool Overlaps(LabelBox other) => X0 < other.X1 && X1 > other.X0 && Y0 < other.Y1 && Y1 > other.Y0;
}

/// <summary>Один підпис, що просить місця.</summary>
/// <param name="X">Середина знака.</param>
/// <param name="Half">Половина знака: підпис лягає поза нею. Нуль для підписів без знака, вони стають по центру.</param>
public sealed record LabelRequest(string Text, double X, double Y, double Half, double Width, double Height, double Priority);

/// <param name="Index">Номер запиту у вхідному списку.</param>
/// <param name="Leader">Підпис відсунуто далі від знака, тому потрібна виноска.</param>
public sealed record PlacedLabel(int Index, LabelBox Box, bool Leader);

/// <summary>Розводить підписи без наїздів. Той самий вхід завжди дає той самий вихід: важливіші стають першими.</summary>
public static class LabelLayout
{
    /// <summary>Вісім боків: знизу, зверху, праворуч, ліворуч і чотири кути.</summary>
    private static readonly (int X, int Y)[] Sides = [(0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, 1), (1, -1), (-1, -1)];

    private const double Gap = 2, FarGap = 16;

    /// <param name="obstacles">Знаки, яких підпис не має закривати.</param>
    public static List<PlacedLabel> Place(IReadOnlyList<LabelRequest> requests, IEnumerable<LabelBox> obstacles, double width, double height)
    {
        List<LabelBox> taken = [.. obstacles];
        List<PlacedLabel> placed = [];
        foreach (int i in Enumerable.Range(0, requests.Count)
            .OrderByDescending(i => requests[i].Priority).ThenBy(i => requests[i].Text, StringComparer.Ordinal).ThenBy(i => i))
        {
            foreach ((LabelBox box, bool leader) in Candidates(requests[i]))
            {
                if (box.X0 < 0 || box.Y0 < 0 || box.X1 > width || box.Y1 > height || taken.Any(box.Overlaps)) continue;
                taken.Add(box);
                placed.Add(new PlacedLabel(i, box, leader));
                break;
            }
        }

        return placed;
    }

    private static IEnumerable<(LabelBox Box, bool Leader)> Candidates(LabelRequest r)
    {
        double w = r.Width / 2, h = r.Height / 2;
        if (r.Half <= 0)
        {
            foreach (double dy in (double[])[0, -r.Height, r.Height]) yield return (Around(r.X, r.Y + dy), false);
            yield break;
        }

        foreach (double gap in (double[])[Gap, FarGap])
        {
            foreach ((int sx, int sy) in Sides)
            {
                yield return (Around(r.X + sx * (r.Half + w + gap), r.Y + sy * (r.Half + h + gap)), gap == FarGap);
            }
        }

        LabelBox Around(double x, double y) => new(x - w, y - h, x + w, y + h);
    }
}
