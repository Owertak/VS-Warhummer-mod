using System.Text.Json;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

// Використання: PreviewExport <тека worldgen> <colors.json> <вихід> <команда> [коди...]
// Команди: city <id...>  ізометрія у <вихід>/<id>.rgb;  world  рельєф і дороги;  stats  числа по всіх поселеннях.
string root = args[0], output = args[2];
Directory.CreateDirectory(output);
byte[] Read(string path) => File.ReadAllBytes(Path.Combine(root, path));
IEnumerable<string> List(string folder) => Directory.GetFiles(Path.Combine(root, folder), "*.json").Order().Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'));

const string continent = "continents/old_world_and_norsca/";
OldWorldAtlas atlas = OldWorldAtlas.BuiltIn;
MapProjection projection = MapProjection.For(atlas, MapSize.Campaign);
var natural = new OldWorldTerrainEngine(atlas, OldWorldRasters.Load(name => Read(continent + name)), projection, new OldWorldHydrologyEngine(atlas, projection));
var clock = System.Diagnostics.Stopwatch.StartNew();
var engine = new SettlementEngine(natural, new SettlementCatalog(Read, List, continent));
Console.WriteLine($"engine {clock.ElapsedMilliseconds} ms, roads {engine.Roads.Roads.Count}, cut off: {string.Join(' ', engine.Roads.CutOff)}");

switch (args[3])
{
    case "city":
        Dictionary<string, int[]> colors = JsonSerializer.Deserialize<Dictionary<string, int[]>>(File.ReadAllText(args[1]))!;
        foreach (string id in args.Skip(4))
        {
            // Код@чверті[@стеля]: з якого боку дивитися й на якій висоті зрізати скелю, щоб побачити печеру.
            string[] view = id.Split('@');
            SettlementSite site = engine.Find(view[0]) ?? throw new ArgumentException($"Немає поселення {id}");
            IsoRenderer.Render(engine, site, colors, Path.Combine(output, view[0] + ".rgb"), view.Length > 1 ? int.Parse(view[1]) : 0, view.Length > 2 ? int.Parse(view[2]) : int.MaxValue);
        }

        break;
    // Усі коди блоків, які справді ставлять поселення: звірка з асетами.
    case "codes":
        foreach (string code in engine.Sites.SelectMany(s => engine.Blueprint(s, 3).Canvas.Palette).Distinct().Order(StringComparer.Ordinal)) Console.WriteLine(code);
        break;
    case "stats":
        foreach (SettlementSite site in engine.Sites.Where(s => args.Length < 5 || args.Contains(s.Id)))
        {
            clock.Restart();
            SettlementBlueprint blueprint = engine.Blueprint(site);
            Console.WriteLine($"{site.Id} base={site.Ground.BaseHeight} blocks={blueprint.Canvas.Count} y={blueprint.Canvas.MinY}..{blueprint.Canvas.MaxY} palette={blueprint.Canvas.Palette.Count} ms={clock.ElapsedMilliseconds} {string.Join(' ', blueprint.Anchors.Select(a => a.Type).GroupBy(t => t).Select(g => $"{g.Key}x{g.Count()}"))}");
        }

        break;
    case "world":
        const int size = 1600;
        using (var writer = new BinaryWriter(File.Create(Path.Combine(output, "world.bin"))))
        {
            for (int j = 0; j < size; j++)
            {
                for (int i = 0; i < size; i++)
                {
                    (double x, double z) = projection.ToBlocks((i + 0.5) / size, (j + 0.5) / size);
                    writer.Write((float)engine.Terrain.HeightAt(x, z));
                }
            }
        }

        File.WriteAllLines(Path.Combine(output, "roads.txt"), engine.Roads.Roads.Select(r => string.Join(' ', r.Path.Points.Where((_, i) => i % 20 == 0 || i == r.Path.Points.Count - 1)
            .Select(p => projection.ToMap(p.X, p.Z)).Select(p => FormattableString.Invariant($"{p.U:0.00000},{p.V:0.00000}")).Prepend(r.Width.ToString()))));
        break;
}

/// <summary>Ізометрія 2:1. Кожен видимий блок це ромб зверху й дві бокові грані.</summary>
internal static class IsoRenderer
{
    public static void Render(SettlementEngine engine, SettlementSite site, IReadOnlyDictionary<string, int[]> colors, string path, int turn = 0, int lid = int.MaxValue)
    {
        const int half = 2;
        BlockCanvas canvas = engine.Blueprint(site).Canvas;
        int reach = site.Plan.Radius + 24, side = 2 * reach + 1, top = Math.Max(canvas.MaxY, 30) + 4, bottom = -14;
        for (int x = -reach; x <= reach; x += 8) for (int z = -reach; z <= reach; z += 8) top = Math.Max(top, (int)engine.Terrain.HeightAt(site.X + x, site.Z + z) + 4);
        top = Math.Min(top, lid);
        int width = side * 2 * half + 8, height = side * half + (top - bottom) * 2 * half + 8;
        byte[] image = new byte[width * height * 3];
        for (int i = 0; i < image.Length; i += 3) (image[i], image[i + 1], image[i + 2]) = (196, 206, 214);
        int[][] palette = [.. canvas.Palette.Select(code => Color(code, colors))];
        int[] ground = new int[side * side];
        for (int i = 0; i < ground.Length; i++)
        {
            (int gx, int gz) = Turn(i % side - reach, i / side - reach);
            ground[i] = Math.Min(lid - 1, (int)Math.Round(engine.Terrain.HeightAt(site.X + gx, site.Z + gz)));
        }

        AtlasProvince province = engine.Terrain.ProvinceAt(site.X, site.Z);
        int[] grass = Color("ground:" + province.Region, colors), rock = Color("rock:" + province.Region, colors), water = [58, 96, 124];

        // Дивимося з південного сходу: далекі клітинки малюємо першими.
        for (int sum = -2 * reach; sum <= 2 * reach; sum++)
        {
            for (int x = Math.Max(-reach, sum - reach); x <= Math.Min(reach, sum + reach); x++)
            {
                int z = sum - x, floor = ground[(z + reach) * side + x + reach];
                int start = lid < int.MaxValue ? bottom : Math.Max(bottom, Math.Min(floor, Math.Min(Near(x + 1, z), Near(x, z + 1))) - 1);
                for (int y = start; y < top; y++)
                {
                    ushort block = At(x, y, z);
                    int[]? color = block == BlockCanvas.Air ? null : block > 1 ? palette[block] : y <= floor ? y == floor && floor > 0 ? grass : rock : y <= 0 ? water : null;
                    if (color is null || Solid(x + 1, y, z) && Solid(x, y, z + 1) && Solid(x, y + 1, z)) continue;
                    int sx = (x - z) * half + width / 2, sy = (x + z + 2 * reach) * half / 2 + (top - y) * half;
                    double grain = 1 + ((x * 7 + y * 13 + z * 5) % 5 - 2) * 0.018, fog = 0.9 + 0.1 * Math.Clamp((y + 10) / 40.0, 0, 1);
                    for (int px = -half; px < half; px++)
                    {
                        for (int py = 0; py < 2 * half; py++)
                        {
                            double light = py < half && !Solid(x, y + 1, z) ? 1.12 : px < 0 ? 0.92 : 0.7;
                            Pixel(sx + px, sy + py, color, light * grain * fog);
                        }
                    }
                }
            }
        }

        using var file = new BinaryWriter(File.Create(path));
        file.Write(width);
        file.Write(height);
        file.Write(image);

        // Камера завжди на південному сході, тож крутимо саме місто.
        (int X, int Z) Turn(int x, int z) => (turn & 3) switch { 1 => (z, -x), 2 => (-x, -z), 3 => (-z, x), _ => (x, z) };

        ushort At(int x, int y, int z)
        {
            if (y >= lid) return BlockCanvas.Air;
            (int cx, int cz) = Turn(x, z);
            return canvas[cx, y, cz];
        }

        int Near(int x, int z) => Math.Abs(x) > reach || Math.Abs(z) > reach ? bottom : ground[(z + reach) * side + x + reach];

        bool Solid(int x, int y, int z)
        {
            ushort block = At(x, y, z);
            return block > 1 || block == 0 && Math.Abs(x) <= reach && Math.Abs(z) <= reach && y <= Math.Max(0, Near(x, z));
        }

        void Pixel(int px, int py, int[] c, double light)
        {
            if (px < 0 || py < 0 || px >= width || py >= height) return;
            int at = (py * width + px) * 3;
            for (int k = 0; k < 3; k++) image[at + k] = (byte)Math.Clamp(c[k] * light, 0, 255);
        }
    }

    private static int[] Color(string code, IReadOnlyDictionary<string, int[]> colors)
    {
        if (colors.TryGetValue(code, out int[]? exact)) return exact;
        // Довший початок коду точніший: city_roof-north-altdorf шукає також city_roof|altdorf.
        string name = code[(code.IndexOf(':') + 1)..], family = name.Split('-')[0], tail = name.Split('-')[^1];
        foreach (string key in (ReadOnlySpan<string>)[name, family + "|" + tail, family]) if (colors.TryGetValue(key, out int[]? found)) return found;
        uint h = (uint)Noise.Seed(family);
        return [90 + (int)(h % 60), 80 + (int)(h / 60 % 60), 70 + (int)(h / 3600 % 60)];
    }
}
