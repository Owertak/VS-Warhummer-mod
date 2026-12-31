namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Кладе полотно за профілем: бруківку, насип, поруччя мосту, бики й кам'яні арки під ним.</summary>
public static class PathPainter
{
    private const int PierStep = 16;

    /// <param name="put">Ставить блок за роллю матеріалу.</param>
    /// <param name="mark">Повідомляє про кожну клітинку полотна.</param>
    /// <param name="samples">Лише ці точки профілю, наприклад поблизу одного чанка.</param>
    public static void Paint(PathProfile path, int width, Func<int, int, int> ground, Action<int, int, int, string> put, string surface, Action<int, int>? mark = null,
        IEnumerable<int>? samples = null)
    {
        foreach (((int x, int z), (int sample, double far)) in Cells(path, width / 2.0, samples))
        {
            bool bridge = path.Bridge[sample], rail = far > width / 2.0 - 0.55;
            int deck = (int)Math.Round(path.Deck[sample]), floor = ground(x, z);
            if (!bridge && floor > deck) deck = floor;
            put(x, deck, z, bridge && rail ? "bridge" : surface);
            for (int y = 1; y <= 4; y++) if (bridge || floor > deck) put(x, deck + y, z, y == 1 && rail && bridge ? "rail" : "air");
            mark?.Invoke(x, z);

            int next = (int)Math.Round(path.Deck[Math.Min(sample + 1, path.Deck.Length - 1)]), last = (int)Math.Round(path.Deck[Math.Max(sample - 1, 0)]);
            if (Math.Max(next, last) > deck && !(rail && bridge)) put(x, deck + 1, z, "slab");
            if (!bridge)
            {
                for (int y = deck - 1; y >= floor; y--) put(x, y, z, "bridge");
                continue;
            }

            int at = sample % PierStep, toPier = Math.Min(at, PierStep - at);
            int thick = toPier <= 1 ? deck - floor + 2 : 1 + Math.Max(0, 5 - toPier);
            for (int y = deck - 1; y >= Math.Max(floor - 1, deck - thick); y--) put(x, y, z, "bridge");
        }
    }

    /// <summary>Клітинки полотна з найближчою точкою профілю.</summary>
    public static IReadOnlyDictionary<(int X, int Z), (int Sample, double Distance)> Cells(PathProfile path, double half, IEnumerable<int>? samples = null)
    {
        Dictionary<(int, int), (int, double)> cells = [];
        foreach (int i in samples ?? Enumerable.Range(0, path.Points.Count))
        {
            (double px, double pz) = path.Points[i];
            for (int x = (int)Math.Ceiling(px - half); x <= px + half; x++)
            {
                for (int z = (int)Math.Ceiling(pz - half); z <= pz + half; z++)
                {
                    double d = Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                    if (d <= half && (!cells.TryGetValue((x, z), out (int, double Distance) known) || d < known.Distance)) cells[(x, z)] = (i, d);
                }
            }
        }

        return cells;
    }
}
