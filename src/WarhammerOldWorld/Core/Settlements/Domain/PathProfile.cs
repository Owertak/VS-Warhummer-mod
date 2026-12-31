namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>
/// Поздовжній профіль вулиці чи тракту: точки через блок і висота полотна. Над водою полотно стає мостом,
/// а крутий схил згладжується насипом, щоб дорогою можна було пройти без стрибків.
/// </summary>
public sealed class PathProfile
{
    /// <summary>Нижче дна з такою висотою вже вода.</summary>
    private const double WaterEdge = 0.6;

    public PathProfile(IReadOnlyList<double[]> points, Func<double, double, double> ground, double clearance, double maxSlope, int smoothing = 0)
    {
        List<(double, double)> samples = [];
        for (int i = 1; i < points.Count; i++)
        {
            double dx = points[i][0] - points[i - 1][0], dz = points[i][1] - points[i - 1][1], length = Math.Sqrt(dx * dx + dz * dz);
            int steps = Math.Max(1, (int)Math.Ceiling(length));
            for (int s = i == 1 ? 0 : 1; s <= steps; s++) samples.Add((points[i - 1][0] + dx * s / steps, points[i - 1][1] + dz * s / steps));
        }

        Points = samples;
        Deck = [.. samples.Select(p => Math.Max(1, ground(p.Item1, p.Item2)))];
        Bridge = new bool[Deck.Length];
        for (int i = 0; i < Deck.Length; i++) Bridge[i] = ground(samples[i].Item1, samples[i].Item2) < WaterEdge;
        if (smoothing > 0) Soften(smoothing);
        RaiseBridges(clearance);
        for (int i = 1; i < Deck.Length; i++) Deck[i] = Math.Max(Deck[i], Deck[i - 1] - maxSlope);
        for (int i = Deck.Length - 2; i >= 0; i--) Deck[i] = Math.Max(Deck[i], Deck[i + 1] - maxSlope);
    }

    public IReadOnlyList<(double X, double Z)> Points { get; }

    /// <summary>Висота полотна в кожній точці.</summary>
    public double[] Deck { get; }

    public bool[] Bridge { get; }

    // Тракт зрізає пагорби й засипає ямки: беремо середнє суходолу навколо.
    private void Soften(int window)
    {
        double[] source = [.. Deck];
        for (int i = 0; i < Deck.Length; i++)
        {
            if (Bridge[i]) continue;
            double total = 0;
            int count = 0;
            int reach = Math.Min(window, Math.Min(i, Deck.Length - 1 - i));
            for (int k = i - reach; k <= i + reach; k++)
            {
                if (Bridge[k]) continue;
                total += source[k];
                count++;
            }

            Deck[i] = total / count;
        }
    }

    // Довгий міст має високу середину для кораблів, короткий місток через канал лише легкий горб.
    private void RaiseBridges(double clearance)
    {
        for (int start = 0; start < Bridge.Length; start++)
        {
            if (!Bridge[start]) continue;
            int end = start;
            while (end < Bridge.Length && Bridge[end]) end++;
            int length = end - start;
            double a = start > 0 ? Deck[start - 1] : 2, b = end < Deck.Length ? Deck[end] : 2, rise = Math.Min(clearance, 2 + length * 0.28);
            for (int i = start; i < end; i++)
            {
                double t = (i - start + 0.5) / length, line = a + (b - a) * t;
                Deck[i] = Math.Max(Deck[i], line + Math.Max(0, rise - line) * Math.Sin(Math.PI * t));
            }

            start = end;
        }
    }
}
