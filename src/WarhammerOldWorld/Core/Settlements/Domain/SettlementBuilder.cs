using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Готове поселення: блоки навколо центру й точки для інших систем.</summary>
public sealed record SettlementBlueprint(string Id, int X, int Z, int Radius, BlockCanvas Canvas, IReadOnlyList<SettlementAnchor> Anchors);

/// <summary>Складає поселення за планом. Той самий план, рельєф і рівень завжди дають ті самі блоки.</summary>
public sealed class SettlementBuilder
{
    private enum Use : byte
    {
        Free,
        Street,
        Reserved,
        House,
        Wall
    }

    /// <summary>Крутіше за це будинок не поставити.</summary>
    private const int MaxHouseSlope = 5;

    private const double StreetSlope = 0.5;
    private const double BridgeClearance = 8;
    private readonly SettlementPlan plan;
    private readonly SettlementCatalog catalog;
    private readonly int tier, seed, reach, side;
    private readonly int[] heights;
    private readonly Use[] uses;
    private readonly BlockCanvas canvas = new();
    private readonly PartPainter painter;
    private readonly double baseHeight;

    private SettlementBuilder(SettlementPlan plan, SettlementCatalog catalog, MaterialSet materials, Func<int, int, double> ground, double baseHeight, int tier, int seed)
    {
        (this.plan, this.catalog, this.baseHeight, this.tier, this.seed) = (plan, catalog, baseHeight, tier, seed);
        reach = plan.Radius + 24;
        side = 2 * reach + 1;
        heights = new int[side * side];
        uses = new Use[side * side];
        for (int z = -reach; z <= reach; z++)
        {
            for (int x = -reach; x <= reach; x++) heights[Index(x, z)] = (int)Math.Round(ground(x, z));
        }

        painter = new PartPainter(canvas, materials, catalog, GroundAt, seed, tier);
    }

    /// <param name="ground">Висота готового ґрунту над морем у координатах від центру.</param>
    public static SettlementBlueprint Build(string id, int x, int z, SettlementPlan plan, SettlementCatalog catalog, MaterialSet materials,
        Func<int, int, double> ground, double baseHeight, int tier)
    {
        var builder = new SettlementBuilder(plan, catalog, materials, ground, baseHeight, tier, Noise.Seed(id));
        builder.Run();
        return new SettlementBlueprint(id, x, z, builder.reach, builder.canvas, builder.painter.Anchors);
    }

    private void Run()
    {
        Reserve();
        foreach (SquarePlan square in plan.Squares ?? []) Pave(square);
        foreach (StreetPlan street in plan.Streets ?? []) Lay(street);
        foreach (WallPlan wall in plan.Walls ?? []) if (wall.Tier <= tier) Wall(wall);
        foreach (HarbourPlan harbour in plan.Harbours ?? []) Harbour(harbour);
        foreach (DistrictPlan district in plan.Districts ?? []) if (district.Tier <= tier) District(district);
        foreach (GatePlan gate in plan.Gates ?? []) Gate(gate);
        foreach (Landmark landmark in plan.Landmarks) if (landmark.Tier <= tier) Raise(landmark);
    }

    private int Index(int x, int z) => (z + reach) * side + x + reach;

    private bool Inside(int x, int z) => x >= -reach && z >= -reach && x <= reach && z <= reach;

    private int GroundAt(int x, int z) => heights[Index(Math.Clamp(x, -reach, reach), Math.Clamp(z, -reach, reach))];

    private Use UseAt(int x, int z) => Inside(x, z) ? uses[Index(x, z)] : Use.Reserved;

    private void Mark(int x, int z, Use use)
    {
        if (Inside(x, z)) uses[Index(x, z)] = use;
    }

    private string Code(string role, int turn = 0) => painter.Materials.Resolve(role, turn);

    // Пам'ятки займають місце до вулиць і будинків, хоч малюються останніми.
    private void Reserve()
    {
        foreach (Landmark landmark in plan.Landmarks.Where(l => l.Keep > 0 && l.Tier <= tier))
        {
            for (int x = -landmark.Keep; x <= landmark.Keep; x++)
            {
                for (int z = -landmark.Keep; z <= landmark.Keep; z++)
                {
                    if (x * x + z * z <= landmark.Keep * landmark.Keep) Mark(landmark.At[0] + x, landmark.At[1] + z, Use.Reserved);
                }
            }
        }

        foreach (GatePlan gate in plan.Gates ?? [])
        {
            for (int x = -9; x <= 9; x++) for (int z = -9; z <= 9; z++) Mark(gate.At[0] + x, gate.At[1] + z, Use.Reserved);
        }
    }

    private void Raise(Landmark landmark)
    {
        (int x, int z) = (landmark.At[0], landmark.At[1]);
        int y = landmark.Y is { } level ? (int)Math.Round(baseHeight) + level : GroundAt(x, z);
        int before = painter.Anchors.Count;
        painter.Paint(landmark.Parts, new Frame(x, y, z, landmark.Dir));
        for (int i = before; i < painter.Anchors.Count; i++) painter.Anchors[i] = painter.Anchors[i] with { NameKey = landmark.NameKey };
    }

    private void Pave(SquarePlan square)
    {
        double limit = square.Points is null ? square.Radius : square.Points.Max(p => Math.Max(Math.Abs(p[0] - square.At[0]), Math.Abs(p[1] - square.At[1])));
        string paving = Code(square.Block);
        for (int x = (int)(square.At[0] - limit); x <= square.At[0] + limit; x++)
        {
            for (int z = (int)(square.At[1] - limit); z <= square.At[1] + limit; z++)
            {
                bool inside = square.Points is not null ? Geometry.Contains(square.Points, x, z)
                    : (x - square.At[0]) * (x - square.At[0]) + (z - square.At[1]) * (z - square.At[1]) <= square.Radius * square.Radius;
                if (!inside || !Inside(x, z) || GroundAt(x, z) < 1) continue;
                canvas.Set(x, GroundAt(x, z), z, paving);
                Mark(x, z, Use.Reserved);
            }
        }
    }

    private void Lay(StreetPlan street)
    {
        var profile = new PathProfile(street.Points, (x, z) => GroundAt((int)Math.Round(x), (int)Math.Round(z)), street.Bridge ? BridgeClearance : 3, StreetSlope);
        if (!street.Bridge && profile.Bridge.All(b => b)) return;
        PathPainter.Paint(profile, street.Width, GroundAt, (x, y, z, role) =>
        {
            if (Inside(x, z)) canvas.Set(x, y, z, Code(role));
        }, street.Block, (x, z) => Mark(x, z, street.Houses ? Use.Street : Use.Reserved));
    }

    private void Wall(WallPlan wall)
    {
        List<double[]> line = wall.Points is not null ? [.. wall.Points]
            : [.. Enumerable.Range(0, Math.Max(3, wall.Sides)).Select(i => 2 * Math.PI * i / Math.Max(3, wall.Sides)).Select(a => new[] { Math.Sin(a) * wall.Radius, -Math.Cos(a) * wall.Radius })];
        if (!wall.Open) line.Add(line[0]);
        int height = tier switch { 1 => Math.Max(3, wall.Height / 2), 2 => Math.Max(4, wall.Height * 3 / 4), _ => wall.Height };
        double half = wall.Thick / 2.0;
        if (wall.Moat > 0) Moat(wall, line);

        List<(double X, double Z)> samples = [];
        for (int i = 1; i < line.Count; i++)
        {
            double dx = line[i][0] - line[i - 1][0], dz = line[i][1] - line[i - 1][1], length = Math.Sqrt(dx * dx + dz * dz);
            for (double s = 0; s < length; s += 0.7) samples.Add((line[i - 1][0] + dx * s / length, line[i - 1][1] + dz * s / length));
        }

        // Верх муру йде сходинками за рельєфом: найвища земля на відтинку плюс висота.
        const int span = 12;
        int[] tops = [.. Enumerable.Range(0, samples.Count).Select(i =>
        {
            int from = i / span * span, top = int.MinValue;
            for (int k = from; k < Math.Min(from + span, samples.Count); k++) top = Math.Max(top, GroundAt((int)Math.Round(samples[k].X), (int)Math.Round(samples[k].Z)));
            return Math.Max(top, 1) + height;
        })];

        string body = Code(wall.Block), trim = Code(wall.Trim ?? "trim"), merlon = Code("merlon");
        for (int i = 0; i < samples.Count; i++)
        {
            (double sx, double sz) = samples[i];
            for (int x = (int)Math.Floor(sx - half - 1); x <= sx + half + 1; x++)
            {
                for (int z = (int)Math.Floor(sz - half - 1); z <= sz + half + 1; z++)
                {
                    double far = Math.Sqrt((x - sx) * (x - sx) + (z - sz) * (z - sz));
                    if (far > half + 0.2 || !Inside(x, z)) continue;
                    int floor = GroundAt(x, z);
                    if (floor < -1 || canvas.IsSolid(x, tops[i], z)) continue;
                    int top = tops[i];
                    if (wall.Ruin > 0) top -= (int)(height * 1.2 * Math.Max(0, Noise.Perlin(x / 13.0, z / 13.0, seed) + wall.Ruin));
                    if (wall.Palisade) top += (x + z) % 2 == 0 ? 1 : 0;
                    for (int y = floor; y <= top; y++) canvas.Set(x, y, z, y == top && !wall.Palisade ? trim : body);
                    Mark(x, z, Use.Wall);
                }
            }
        }

        if (!wall.Palisade) Crest(wall, samples, tops, half, merlon, body);
        Towers(wall, line, samples, tops, height);
    }

    // Зубці на зовнішньому краю та дах над бойовим ходом.
    private void Crest(WallPlan wall, List<(double X, double Z)> samples, int[] tops, double half, string merlon, string body)
    {
        double cx = samples.Average(s => s.X), cz = samples.Average(s => s.Z);
        for (int i = 1; i < samples.Count; i++)
        {
            double dx = samples[i].X - samples[i - 1].X, dz = samples[i].Z - samples[i - 1].Z, length = Math.Max(0.01, Math.Sqrt(dx * dx + dz * dz));
            double nx = -dz / length, nz = dx / length;
            if (nx * (samples[i].X - cx) + nz * (samples[i].Z - cz) < 0) (nx, nz) = (-nx, -nz);
            int x = (int)Math.Round(samples[i].X + nx * (half - 0.3)), z = (int)Math.Round(samples[i].Z + nz * (half - 0.3));
            if (!canvas.IsSolid(x, tops[i], z) || canvas.IsSolid(x, tops[i] + 1, z)) continue;
            if (wall.Covered)
            {
                bool post = (x + z) % 4 == 0;
                canvas.Set(x, tops[i] + 1, z, body);
                if (post) for (int y = 2; y <= 3; y++) canvas.Set(x, tops[i] + y, z, Code("frame"));
                for (int w = 0; w <= wall.Thick; w++)
                {
                    int rx = (int)Math.Round(samples[i].X + nx * (half + 0.6 - w)), rz = (int)Math.Round(samples[i].Z + nz * (half + 0.6 - w));
                    canvas.Set(rx, tops[i] + 4 + (w == 0 || w == wall.Thick ? 0 : 1), rz, Code("roof"));
                }
            }
            else if ((x + z) % 2 == 0) canvas.Set(x, tops[i] + 1, z, merlon);
        }
    }

    private void Towers(WallPlan wall, List<double[]> line, List<(double X, double Z)> samples, int[] tops, int height)
    {
        if (wall.TowerRadius <= 0) return;
        double since = wall.Every;
        for (int i = 0; i < samples.Count; i++)
        {
            since += 0.7;
            bool vertex = line.Any(p => Math.Abs(p[0] - samples[i].X) < 0.36 && Math.Abs(p[1] - samples[i].Z) < 0.36);
            if (since < wall.Every && !(vertex && since > wall.Every * 0.5)) continue;
            (int x, int z) = ((int)Math.Round(samples[i].X), (int)Math.Round(samples[i].Z));
            if (GroundAt(x, z) < -1 || (plan.Gates ?? []).Any(g => Math.Abs(g.At[0] - x) < 13 && Math.Abs(g.At[1] - z) < 13)) continue;
            since = 0;
            Tower(wall, x, z, tops[i] - height, height + wall.TowerRise);
        }
    }

    private void Tower(WallPlan wall, int x, int z, int floor, int h)
    {
        int r = wall.TowerRadius;
        bool ruined = wall.Ruin > 0 && Noise.Unit(x, z, seed) < wall.Ruin;
        if (ruined) h = h * 2 / 3;
        List<Part> parts = [];
        if (wall.Palisade)
        {
            parts.Add(new Part(PartKind.Prefab, Id: "watch_platform"));
        }
        else if (wall.Square)
        {
            parts.Add(new Part(PartKind.Box, [-r, 0, -r], [2 * r + 1, h, 2 * r + 1], Block: wall.Block, Trim: wall.Trim ?? "trim", Hollow: true, Floors: Math.Max(1, h / 6), Windows: "loophole", Every: 4));
            parts.Add(new Part(PartKind.Box, [-r - 1, h, -r - 1], [2 * r + 3, 1, 2 * r + 3], Block: wall.Trim ?? "trim", Crenel: true, Foot: false));
            if (!ruined && wall.Roof is TowerRoof.Pyramid or TowerRoof.Cone) parts.Add(new Part(PartKind.Pyramid, [-r - 1, h + 3, -r - 1], [2 * r + 3, 2 * r + 3], H: r * 2 + 3, Block: "roof", Trim: "finial", Hollow: true));
        }
        else
        {
            parts.Add(new Part(PartKind.Tower, R: r, H: h, Block: wall.Block, Trim: wall.Trim ?? "trim", Hollow: true, Floors: Math.Max(1, h / 6), Windows: "loophole", Crenel: true));
            if (!ruined && wall.Roof is TowerRoof.Cone or TowerRoof.Pyramid) parts.Add(new Part(PartKind.Cone, [0, h + 2, 0], R: r + 1, H: r * 3 + 2, Block: "roof", Trim: "finial", Hollow: true));
        }

        if (!ruined && wall.Roof is TowerRoof.Onion) parts.Add(new Part(PartKind.Onion, [0, h + 1, 0], R: r, H: r * 2 + 3, Block: "dome", Trim: "finial"));
        if (wall.Roof is TowerRoof.Spikes) parts.Add(new Part(PartKind.Box, [0, h + 1, 0], [1, 5, 1], Block: "spike", N: 6, Around: r, Foot: false));
        painter.Paint(parts, new Frame(x, floor, z, 0));
        for (int dx = -r - 1; dx <= r + 1; dx++) for (int dz = -r - 1; dz <= r + 1; dz++) if (dx * dx + dz * dz <= (r + 1) * (r + 1)) Mark(x + dx, z + dz, Use.Wall);
    }

    private void Moat(WallPlan wall, List<double[]> line)
    {
        double inner = wall.Thick / 2.0 + 3, outer = inner + wall.Moat;
        double[][] ring = [.. line];
        for (int x = -reach; x <= reach; x++)
        {
            for (int z = -reach; z <= reach; z++)
            {
                double distance = Geometry.DistanceToLine(ring, x, z);
                if (distance < inner || distance > outer || !wall.Open && Geometry.Contains(ring, x, z) || UseAt(x, z) == Use.Street) continue;
                int floor = GroundAt(x, z), level = Math.Max(1, floor) - 5;
                if (floor < 1) continue;
                for (int y = floor; y > level; y--) canvas.Set(x, y, z, y <= floor - 2 ? Code("moat") : "air");
                Mark(x, z, Use.Reserved);
            }
        }
    }

    private void Gate(GatePlan gate)
    {
        // Збірка брами дивиться на південь, решту сторін дає поворот.
        int turn = gate.Side switch { CompassDirection.West => 1, CompassDirection.North => 2, CompassDirection.East => 3, _ => 0 };
        string id = painter.Materials.Style.Prefabs?.GetValueOrDefault(gate.Style) ?? gate.Style;
        painter.Paint(catalog.Prefab(id).Parts, new Frame(gate.At[0], Math.Max(1, GroundAt(gate.At[0], gate.At[1])), gate.At[1], turn));
        (int dx, int dz) = OldWorldHydrologyEngine.Direction(gate.Side);
        (int sx, int sz) = (gate.At[0] + dx * 9 - dz * (gate.Width / 2 + 2), gate.At[1] + dz * 9 + dx * (gate.Width / 2 + 2));
        int sy = Math.Max(1, GroundAt(sx, sz)) + 1;
        canvas.Set(sx, sy, sz, Code("signpost"));
        painter.Anchors.Add(new SettlementAnchor("Signpost", sx, sy, sz, gate.NameKey));
    }

    private void Harbour(HarbourPlan harbour)
    {
        (int wx, int wz) = OldWorldHydrologyEngine.Direction(harbour.Water);
        (int lx, int lz) = (Math.Sign(harbour.To[0] - harbour.From[0]), Math.Sign(harbour.To[1] - harbour.From[1]));
        int length = Math.Max(Math.Abs(harbour.To[0] - harbour.From[0]), Math.Abs(harbour.To[1] - harbour.From[1])), top = harbour.Height;
        string quay = Code(harbour.Block), planks = Code(harbour.Pier), post = Code("pier_post");

        for (int i = 0; i <= length; i++)
        {
            for (int d = 0; d < harbour.Depth; d++)
            {
                (int x, int z) = (harbour.From[0] + lx * i - wx * d, harbour.From[1] + lz * i - wz * d);
                int floor = GroundAt(x, z);
                if (!Inside(x, z) || floor > top + 1) continue;
                for (int y = Math.Min(floor, top); y <= top; y++) canvas.Set(x, y, z, quay);
                Mark(x, z, Use.Street);
            }

            if (i % 7 == 3) canvas.Set(harbour.From[0] + lx * i, top + 1, harbour.From[1] + lz * i, Code("bollard"));
        }

        for (int pier = 0; pier < harbour.Piers; pier++)
        {
            int along = length * (2 * pier + 1) / (2 * harbour.Piers);
            for (int d = 1; d <= harbour.PierLength; d++)
            {
                for (int w = -1; w <= 1; w++)
                {
                    (int x, int z) = (harbour.From[0] + lx * (along + w) + wx * d, harbour.From[1] + lz * (along + w) + wz * d);
                    if (!Inside(x, z) || GroundAt(x, z) > top) continue;
                    canvas.Set(x, top, z, planks);
                    if (w == 0 || d % 4 != 0) continue;
                    for (int y = top - 1; y > GroundAt(x, z); y--) canvas.Set(x, y, z, post);
                    if (d % 8 == 0) canvas.Set(x, top + 1, z, post);
                }
            }
        }

        // Верфі потрібна глибока вода: шукаємо її назовні від причалу між пірсами.
        for (int anchor = 0; anchor < harbour.Anchors; anchor++)
        {
            int along = harbour.Piers > 0 ? length * (anchor + 1) / (harbour.Anchors + 1) : length / 2;
            for (int d = 4; d <= 40; d++)
            {
                (int x, int z) = (harbour.From[0] + lx * along + wx * d, harbour.From[1] + lz * along + wz * d);
                if (!Inside(x, z) || GroundAt(x, z) > -3 || canvas[x, 0, z] != BlockCanvas.Untouched) continue;
                canvas.Set(x, 1, z, Code("shipyard_anchor"));
                painter.Anchors.Add(new SettlementAnchor(SettlementEngine.ShipyardAnchor, x, 0, z));
                break;
            }
        }

        int turn = harbour.Water switch { CompassDirection.West => 1, CompassDirection.North => 2, CompassDirection.East => 3, _ => 0 };
        for (int crane = 0; crane < harbour.Cranes; crane++)
        {
            int along = length * (2 * crane + 1) / (2 * harbour.Cranes) + 5;
            painter.Paint(catalog.Prefab(harbour.Crane).Parts, new Frame(harbour.From[0] + lx * along - wx * 3, top + 1, harbour.From[1] + lz * along - wz * 3, turn));
        }

        if (harbour.Warehouse is null) return;
        HouseType type = catalog.House(harbour.Warehouse);
        for (int i = 6; i + type.Width[1] < length; i += type.Width[1] + 7)
        {
            (int x, int z) = (harbour.From[0] + lx * i - wx * harbour.Depth, harbour.From[1] + lz * i - wz * harbour.Depth);
            TryHouse(type, x, z, turn, type.Width[1], type.Depth[0], 1, null);
        }
    }

    private void District(DistrictPlan district)
    {
        double density = district.Density * (tier switch { 1 => 0.45, 2 => 0.75, _ => 1 });
        int x0 = (int)district.Points.Min(p => p[0]), x1 = (int)district.Points.Max(p => p[0]);
        int z0 = (int)district.Points.Min(p => p[1]), z1 = (int)district.Points.Max(p => p[1]);
        double cx = district.Points.Average(p => p[0]), cz = district.Points.Average(p => p[1]);
        string lane = Code(district.Lane);
        for (int z = z0; z <= z1; z++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (UseAt(x, z) != Use.Free || GroundAt(x, z) < 1 || !Geometry.Contains(district.Points, x, z) || !IsLane(district, x, z, cx, cz)) continue;
                canvas.Set(x, GroundAt(x, z), z, lane);
                Mark(x, z, Use.Street);
            }
        }

        HouseType type = catalog.House(district.House ?? plan.House ?? painter.Materials.Style.House);
        for (int z = z0; z <= z1; z++)
        {
            for (int x = x0; x <= x1; x++)
            {
                if (UseAt(x, z) != Use.Free || !Geometry.Contains(district.Points, x, z)) continue;
                for (int turn = 0; turn < 4; turn++)
                {
                    // Фасад дивиться на вулицю: 0 південь, 1 захід, 2 північ, 3 схід.
                    (int fx, int fz) = turn switch { 0 => (0, 1), 1 => (-1, 0), 2 => (0, -1), _ => (1, 0) };
                    if (UseAt(x + fx, z + fz) != Use.Street) continue;
                    if (Noise.Unit(x * 3 + turn, z, seed + 17) > density) break;
                    int width = Pick(type.Width, x, z, 21), depth = Pick(type.Depth, x, z, 22), floors = Pick([district.MinFloors, district.MaxFloors], x, z, 23);
                    if (TryHouse(type, x, z, turn, width, depth, floors, district.Points) || TryHouse(type, x, z, turn, type.Width[0], type.Depth[0], floors, district.Points)) break;
                }
            }
        }
    }

    private int Pick(int[] range, int x, int z, int salt) => range[0] + (int)(Noise.Unit(x, z, seed + salt) * (range[1] - range[0] + 1));

    private bool IsLane(DistrictPlan district, int x, int z, double cx, double cz)
    {
        double angle = district.Angle * Math.PI / 180, dx = x - cx, dz = z - cz;
        double u = dx * Math.Cos(angle) + dz * Math.Sin(angle), v = -dx * Math.Sin(angle) + dz * Math.Cos(angle), s = district.Spacing;
        switch (district.Pattern)
        {
            case StreetPattern.None:
                return false;
            case StreetPattern.Grid:
                return Near(u, s) || Near(v, s * 2.1);
            case StreetPattern.Rings:
                double r = Math.Sqrt(x * x + z * z);
                return Near(r, s) || Spoke(Math.Atan2(z, x), r, Math.Max(4, (int)(r / s) * 3));
            case StreetPattern.Radial:
                double d = Math.Sqrt(dx * dx + dz * dz);
                return Spoke(Math.Atan2(dz, dx) + angle, d, 7) || Near(d, s * 1.4);
            default:
                double wu = u + 9 * Noise.Perlin(x / 37.0, z / 37.0, seed + 31), wv = v + 9 * Noise.Perlin(x / 37.0, z / 37.0, seed + 32);
                return Near(wu, s) || Near(wv + (Math.Floor(wu / s) % 2 == 0 ? 0 : s * 0.8), s * 1.7);
        }

        static bool Near(double value, double step) => Math.Abs(value - Math.Round(value / step) * step) < 1.3;
        static bool Spoke(double at, double r, int count) => Math.Abs(at * count / (2 * Math.PI) - Math.Round(at * count / (2 * Math.PI))) * 2 * Math.PI / count * r < 1.3;
    }

    // x, z це лівий кут фасаду.
    private bool TryHouse(HouseType type, int x, int z, int turn, int width, int depth, int floors, IReadOnlyList<double[]>? border)
    {
        (int bx, _, int bz) = new Frame(0, 0, 0, turn).Map(0, 0, depth - 1);
        var frame = new Frame(x - bx, 0, z - bz, turn);
        int low = int.MaxValue, high = int.MinValue;
        for (int lx = 0; lx < width; lx++)
        {
            for (int lz = 0; lz < depth; lz++)
            {
                (int wx, _, int wz) = frame.Map(lx, 0, lz);
                if (UseAt(wx, wz) != Use.Free || border is not null && !Geometry.Contains(border, wx, wz)) return false;
                int floor = GroundAt(wx, wz);
                (low, high) = (Math.Min(low, floor), Math.Max(high, floor));
            }
        }

        if (low < 1 || high - low > MaxHouseSlope) return false;
        for (int lx = 0; lx < width; lx++)
        {
            for (int lz = 0; lz < depth; lz++)
            {
                (int wx, _, int wz) = frame.Map(lx, 0, lz);
                Mark(wx, wz, Use.House);
            }
        }

        HouseBuilder.Build(painter, type, frame with { Y = high }, width, depth, floors, (int)(Noise.Hash(x, z, seed) & 0x7fffffff));

        // Ґанок: сходинки від порога до вулиці.
        for (int step = 0, y = high; step < MaxHouseSlope + 1; step++, y--)
        {
            (int wx, _, int wz) = frame.Map(width / 2, 0, depth + step);
            if (GroundAt(wx, wz) >= y) break;
            if (canvas.IsSolid(wx, y, wz)) break;
            canvas.Set(wx, y, wz, Code("step", turn));
            painter.Support(wx, y, wz, type.Base);
        }

        return true;
    }
}
