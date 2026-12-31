using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>
/// Підземні ходи скавенів між містами. Глибоко під кожним містом гніздо, а за муром замаскований лаз нагору.
/// </summary>
public sealed class WarpTunnels
{
    private const int Chunk = 32, SeaLevel = 110, NestRadius = 8;
    private const double Radius = 2.4;
    private readonly Dictionary<(int, int), List<(double X, double Y, double Z, int Step)>> samples = [];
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
            for (int i = 1; i < stops.Length; i++) Dig(stops[i - 1], stops[i], y, Noise.Seed(tunnel.Id) + i);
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
        if (samples.TryGetValue((chunkX, chunkZ), out List<(double X, double Y, double Z, int Step)>? near))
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

    private void Dig((int X, int Z) from, (int X, int Z) to, int y, int seed)
    {
        double dx = to.X - from.X, dz = to.Z - from.Z, length = Math.Sqrt(dx * dx + dz * dz);
        if (length < 1) return;
        int steps = (int)Math.Ceiling(length / 1.2);
        for (int i = 0; i <= steps; i++)
        {
            double t = (double)i / steps, ease = Math.Min(1, Math.Min(i, steps - i) / 60.0);
            double sway = (Noise.Perlin(i / 90.0, 0.5, seed) * 34 + Noise.Perlin(i / 22.0, 3.5, seed) * 5) * ease;
            double x = from.X + dx * t - dz / length * sway, z = from.Z + dz * t + dx / length * sway, h = y + Noise.Perlin(i / 60.0, 7.5, seed) * 4 * ease;
            for (int cx = (int)Math.Floor((x - 3) / Chunk); cx <= (int)Math.Floor((x + 3) / Chunk); cx++)
            {
                for (int cz = (int)Math.Floor((z - 3) / Chunk); cz <= (int)Math.Floor((z + 3) / Chunk); cz++)
                {
                    if (!samples.TryGetValue((cx, cz), out List<(double, double, double, int)>? list)) samples[(cx, cz)] = list = [];
                    list.Add((x, h, z, i));
                }
            }
        }
    }
}
