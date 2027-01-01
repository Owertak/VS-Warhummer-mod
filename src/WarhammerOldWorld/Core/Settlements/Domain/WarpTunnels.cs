using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>
/// Підземні ходи скавенів між містами. Глибоко під кожним містом гніздо, а за муром замаскований лаз нагору.
/// </summary>
public sealed class WarpTunnels
{
    private const int Chunk = 32, SeaLevel = 110, NestRadius = 8;
    private const double Radius = 2.4;
    private const double StepLength = 1.2, MaxSway = 42;
    private readonly List<Leg> legs = [];
    private readonly List<(int X, int Y, int Z)> nests = [];
    private readonly OldWorldTerrainEngine terrain;

    public WarpTunnels(OldWorldTerrainEngine terrain, SettlementEngine settlements)
    {
        this.terrain = terrain;
        foreach (AtlasTunnel tunnel in terrain.Atlas.Tunnels)
        {
            // У таблиці висота світу, тут рахуємо від рівня моря.
            int y = tunnel.Y - SeaLevel + 1;
            (int X, int Z)[] stops = [.. tunnel.Points.Select(settlements.Find).OfType<SettlementSite>().Select(HatchOf)];
            foreach ((int x, int z) in stops) if (!nests.Any(n => n.X == x && n.Z == z)) nests.Add((x, y, z));
            for (int i = 1; i < stops.Length; i++) legs.Add(new Leg(stops[i - 1], stops[i], y, Noise.Seed(tunnel.Id) + i));
        }
    }

    /// <summary>Гнізда під містами. Лаз на поверхню стоїть просто над кожним.</summary>
    public IReadOnlyList<(int X, int Y, int Z)> Nests => nests;

    public static (int X, int Z) HatchOf(SettlementSite site)
    {
        double angle = Noise.Unit(site.X, site.Z, 911) * 2 * Math.PI, distance = site.Plan.Radius + 12;
        return (site.X + (int)(Math.Cos(angle) * distance), site.Z + (int)(Math.Sin(angle) * distance));
    }

    /// <summary>Порожнини, підпори й ліхтарі одного чанка. Ролі зі стилю скавенів.</summary>
    public void Paint(int chunkX, int chunkZ, Action<int, int, int, string> put)
    {
        if (Near(chunkX, chunkZ) is { Count: > 0 } near)
        {
            HashSet<(int, int, int)> open = [];
            foreach ((double px, double py, double pz, int step) in near)
            {
                for (int x = (int)Math.Ceiling(px - Radius); x <= px + Radius; x++)
                {
                    for (int z = (int)Math.Ceiling(pz - Radius); z <= pz + Radius; z++)
                    {
                        for (int y = 0; y <= 3; y++)
                        {
                            double d = (x - px) * (x - px) + (z - pz) * (z - pz) + (y - 1) * (y - 1) * 0.7;
                            if (d <= Radius * Radius && open.Add((x, (int)Math.Round(py) + y, z))) Put(x, (int)Math.Round(py) + y, z, "air");
                        }
                    }
                }
            }

            foreach ((double px, double py, double pz, int step) in near)
            {
                if (step % 24 == 0) Put((int)Math.Round(px), (int)Math.Round(py) - 1, (int)Math.Round(pz), "warp_glow");
            }
        }

        foreach ((int nx, int ny, int nz) in nests)
        {
            if (nx + NestRadius < chunkX * Chunk || nx - NestRadius >= (chunkX + 1) * Chunk || nz + NestRadius < chunkZ * Chunk || nz - NestRadius >= (chunkZ + 1) * Chunk) continue;
            for (int x = -NestRadius; x <= NestRadius; x++)
            {
                for (int z = -NestRadius; z <= NestRadius; z++)
                {
                    for (int y = 0; y <= 5; y++) if (x * x + z * z + y * y * 2.2 <= NestRadius * NestRadius) Put(nx + x, ny + y, nz + z, "air");
                }
            }

            foreach ((int dx, int dz, string role) in (ReadOnlySpan<(int, int, string)>)[(4, 3, "warpstone"), (-5, 2, "crate"), (-4, -4, "bones"), (3, -5, "bones"), (5, -2, "warp_lamp"), (-2, 5, "warp_lamp")])
            {
                Put(nx + dx, ny - 1, nz + dz, "scaffold_floor");
                Put(nx + dx, ny, nz + dz, role);
            }

            int top = (int)Math.Round(terrain.HeightAt(nx, nz));
            for (int y = ny; y < top; y++)
            {
                Put(nx, y, nz, "ladder");
                Put(nx, y, nz - 1, "scaffold_floor");
            }

            Put(nx, top, nz, "hatch");
        }

        void Put(int x, int y, int z, string role)
        {
            if (x >> 5 == chunkX && z >> 5 == chunkZ) put(x, y, z, role);
        }
    }

    // Ходи тягнуться десятки тисяч блоків, тому рахуємо лише кроки біля потрібного чанка.
    private List<(double X, double Y, double Z, int Step)> Near(int chunkX, int chunkZ)
    {
        List<(double X, double Y, double Z, int Step)> near = [];
        double cx = (chunkX + 0.5) * Chunk, cz = (chunkZ + 0.5) * Chunk;
        const double margin = Chunk / 2.0 + 3;
        foreach (Leg leg in legs)
        {
            double dx = leg.To.X - leg.From.X, dz = leg.To.Z - leg.From.Z, length = Math.Sqrt(dx * dx + dz * dz);
            if (length < 1) continue;
            double along = ((cx - leg.From.X) * dx + (cz - leg.From.Z) * dz) / length, aside = Math.Abs((cx - leg.From.X) * dz - (cz - leg.From.Z) * dx) / length;
            if (aside > MaxSway + margin * 1.5) continue;
            int steps = (int)Math.Ceiling(length / StepLength), reach = (int)((MaxSway + margin * 1.5) / StepLength), middle = (int)(along / length * steps);
            for (int i = Math.Max(0, middle - reach); i <= Math.Min(steps, middle + reach); i++)
            {
                double t = (double)i / steps, ease = Math.Min(1, Math.Min(i, steps - i) / 60.0);
                double sway = (Noise.Perlin(i / 90.0, 0.5, leg.Seed) * 34 + Noise.Perlin(i / 22.0, 3.5, leg.Seed) * 5) * ease;
                double x = leg.From.X + dx * t - dz / length * sway, z = leg.From.Z + dz * t + dx / length * sway;
                if (Math.Abs(x - cx) <= margin && Math.Abs(z - cz) <= margin) near.Add((x, leg.Y + Noise.Perlin(i / 60.0, 7.5, leg.Seed) * 4 * ease, z, i));
            }
        }

        return near;
    }

    private readonly record struct Leg((int X, int Z) From, (int X, int Z) To, int Y, int Seed);
}
