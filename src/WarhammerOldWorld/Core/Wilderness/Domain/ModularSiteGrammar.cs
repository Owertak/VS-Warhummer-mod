using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Core.Wilderness.Domain;

/// <summary>Креслення з геному. Числа беруться лише з нього, тому план можна викинути з пам'яті й скласти знову.</summary>
public sealed partial class ModularSiteGrammar
{
    /// <summary>Де проходить огорожа, частка радіуса. За нею смуга околиць.</summary>
    private const double WallLine = 0.62;

    private const int Corners = 12;

    /// <summary>Висота насипу під головною будівлею: пагорб і круча.</summary>
    private const double Motte = 5, Crag = 9;

    public IReadOnlyList<GroundOp> GroundOf(SiteGenome genome)
    {
        double rise = genome.Seed.Terrain switch { SiteTerrain.Hill => Motte, SiteTerrain.Cliff => Crag, _ => 0 };
        List<GroundOp> ground = [];
        SiteModule core = cores[genome.Core];
        var axis = new Axis(genome.Seed.Facing);
        double[] at = axis.At(CoreOffset(genome, core), 0);
        if (rise > 0) ground.Add(new GroundOp(GroundShape.Disc, GroundMode.Raise, rise, Slope: 9, At: at, Radius: core.Keep + 3, Rough: 1.5));
        if (genome.Perimeter == PerimeterKind.Earthwork)
        {
            foreach (double[][] piece in Ramparts(genome)) ground.Add(new GroundOp(GroundShape.Line, GroundMode.Raise, 3, Slope: 4, Points: piece, Width: 3, Rough: 0.6));
        }

        return ground;
    }

    /// <summary>Поселення другого рівня: головна будівля, майдан, двори, огорожа й околиці.</summary>
    public SettlementPlan Compose(string id, SiteGenome genome)
    {
        var axis = new Axis(genome.Seed.Facing);
        int radius = genome.Radius;
        double wall = radius * WallLine;
        bool sacked = genome.Condition == SiteConditionState.Sacked;
        SiteModule core = cores[genome.Core];
        double coreAt = CoreOffset(genome, core);
        List<Landmark> landmarks = [Place("core", core.Prefab, axis.Point(coreAt, 0), axis.Front, core.Keep)];

        // Майдан між головною будівлею і брамою.
        double square = Math.Min(wall - 20, coreAt + core.Keep + 9);
        landmarks.Add(Place("well", "well", axis.Point(square, -5), 0, 3));
        landmarks.Add(Place("pole_left", HeraldPole(genome.Heraldry, false), axis.Point(wall + 7, -8)));
        landmarks.Add(Place("pole_right", HeraldPole(genome.Heraldry, true), axis.Point(wall + 7, 8)));
        if (!sacked && genome.Region.Lawful) landmarks.Add(Place("notice", "contract_post", axis.Point(square + 2, 7), axis.Front, 2));
        landmarks.AddRange(Yard(genome, axis, square));
        if (genome.Condition == SiteConditionState.HiddenCult) landmarks.Add(Place("hidden", "hidden_altar", axis.Point(square - 2, 0), axis.Front));

        landmarks.AddRange(Around(genome, axis, core));

        double sway = 3 + 4 * Roll(genome, 31);
        List<StreetPlan> streets =
        [
            new([axis.At(radius + 24, 0), axis.At(wall + 10, 0), axis.At(wall - 4, 0), axis.At((wall + square) / 2, sway), axis.At(square, 0), axis.At(coreAt + core.Keep - 1, 0)], 4, "lane"),
            new([axis.At(square * 0.6, -wall * 0.84), axis.At(square + sway, -wall * 0.45), axis.At(square, 0), axis.At(square - sway, wall * 0.45), axis.At(square * 0.6, wall * 0.84)], 3, "lane")
        ];
        (double density, int floors, string? house) = genome.Condition switch
        {
            SiteConditionState.Prosperous => (0.95, 3, genome.Region.House),
            SiteConditionState.WarFooted => (0.75, 2, genome.Region.House),
            SiteConditionState.Impoverished => (0.5, 1, genome.Region.House),
            SiteConditionState.Sacked => (0.6, 1, "ruined_house"),
            _ => (0.8, 2, genome.Region.House)
        };
        StreetPattern pattern = (int)(Roll(genome, 32) * 4) switch { 0 => StreetPattern.Radial, 1 => StreetPattern.Grid, _ => StreetPattern.Organic };
        double[][] yards = [.. Outline(genome, 0.9)];
        return new SettlementPlan(id, "Wayside", radius, landmarks,
            Skirt: 42,
            Ground: GroundOf(genome),
            Walls: [.. WallsOf(genome)],
            Gates: [new GatePlan(axis.Point(wall, 0), axis.Side, axis.GateKey, "gate_low", axis.Point(radius + 24, 0), 3)],
            Streets: streets,
            Squares: [new SquarePlan(axis.At(square, 0), 8)],
            Districts: [new DistrictPlan("yards", yards, pattern, 20 + 6 * Roll(genome, 33), Roll(genome, 34) * 90, house, density, 1, floors)]);
    }

    /// <summary>Зупинка при тракті: заїзд, вежа варти, капличка чи межовий знак.</summary>
    public SettlementPlan Compose(string id, WaysidePost post, SiteSeed seed, SiteHeraldry heraldry)
    {
        var axis = new Axis(seed.Facing);
        bool mirrored = Noise.Unit(seed.Column, seed.Row, seed.Seed + 41) < 0.5;
        List<Landmark> landmarks = [];
        foreach (SiteModule module in post.Modules)
        {
            (int ahead, int aside) = (module.At![0], mirrored ? -module.At[1] : module.At[1]);
            // Бічні будівлі дивляться на подвір'я, решта на дорогу.
            int turn = Math.Abs(aside) > 14 ? axis.FrontTowards(0, -Math.Sign(aside)) : axis.Front;
            landmarks.Add(Place(module.Id, module.Prefab, axis.Point(ahead, aside), turn, module.Keep));
        }

        List<WallPlan> walls = [];
        if (post.Wall != "none")
        {
            double line = post.Radius - 2;
            double[][] points = [.. Enumerable.Range(0, Corners + 1).Select(i => seed.Facing + 0.3 + (2 * Math.PI - 0.6) * i / Corners).Select(a => new[] { Math.Cos(a) * line, Math.Sin(a) * line })];
            walls.Add(post.Wall switch
            {
                "stone" => new WallPlan(points, Height: 7, Thick: 2, Every: 30, TowerRadius: 3, TowerRise: 3, Open: true),
                "stakes" => new WallPlan(points, Height: 5, Thick: 1, TowerRadius: 0, Block: "orc_stake", Open: true, Palisade: true),
                _ => new WallPlan(points, Height: 3, Thick: 1, TowerRadius: 0, Block: "base", Open: true, Palisade: true)
            });
            landmarks.Add(Place("pole", HeraldPole(heraldry, mirrored), axis.Point(line - 3, 11)));
        }

        bool yard = post.Radius > 24;
        return new SettlementPlan(id, "WaysidePost", post.Radius, landmarks,
            Skirt: yard ? 30 : 18,
            Walls: walls,
            Streets: [new([axis.At(post.Radius + 22, 0), axis.At(6, 0)], 3, "lane")],
            Squares: yard ? [new SquarePlan(axis.At(5, 0), 11, "lane")] : []);
    }

    /// <summary>Дике місце: збірка посередині й дрібниці, розкидані за числом клітинки.</summary>
    public static SettlementPlan Compose(string id, WildernessPoi poi, int seed)
    {
        List<Landmark> landmarks = [Place("heart", poi.Prefab, [0, 0], Mod(seed, 4), poi.Keep)];
        int salt = 0;
        double angle = Noise.Unit(seed, 1, 51) * 2 * Math.PI;
        int total = Math.Max(1, poi.Extras.Sum(e => e.N));
        foreach (PoiExtra extra in poi.Extras)
        {
            for (int i = 0; i < extra.N; i++, salt++)
            {
                angle += 2 * Math.PI / total;
                double far = poi.Keep + 4 + Noise.Unit(seed, salt, 52) * 5, turn = angle + (Noise.Unit(seed, salt, 53) - 0.5) * 0.8;
                landmarks.Add(Place($"{extra.Prefab}_{salt}", extra.Prefab, [(int)Math.Round(Math.Cos(turn) * far), (int)Math.Round(Math.Sin(turn) * far)], Mod(seed + salt, 4)));
            }
        }

        return new SettlementPlan(id, "Wild", poi.Radius, landmarks, Skirt: 18, Ground: poi.Ground);
    }

    private double CoreOffset(SiteGenome genome, SiteModule core) => Math.Max(-0.3 * genome.Radius, -genome.Radius * WallLine + core.Keep + 2);

    // Речі на майдані розповідають, як живеться селу.
    private static IEnumerable<Landmark> Yard(SiteGenome genome, Axis axis, double square)
    {
        string[] things = genome.Condition switch
        {
            SiteConditionState.Prosperous => ["stall_gold", "stall_blue", "stall", "small_tree"],
            SiteConditionState.WarFooted => ["tent_white", "campfire", "watch_platform", "tent_red"],
            SiteConditionState.Impoverished => ["dead_tree", "campfire"],
            SiteConditionState.Sacked => ["burnt_house", "burnt_house", "broken_coach", "gibbet_pole"],
            _ => ["stall", "small_tree"]
        };
        for (int i = 0; i < things.Length; i++)
        {
            int side = i % 2 == 0 ? 1 : -1;
            yield return Place($"yard_{i}", things[i], axis.Point(square - 8 + i / 2 * 9, side * (14 + i / 2 * 5)), axis.FrontTowards(0, -side), 4);
        }
    }

    private IEnumerable<Landmark> Around(SiteGenome genome, Axis axis, SiteModule core)
    {
        List<SiteModule> modules = [.. genome.Specializations.SelectMany(s => specializations[s].Modules)];
        HashSet<string> special = [.. modules.Select(m => m.Id)];
        modules.AddRange(genome.Outskirts.Where(o => !special.Contains(o)).Select(o => outskirts[o]));
        double wall = genome.Radius * WallLine;
        // Заможний край оре все довкола: вільне місце за муром заповнює клаптик полів.
        string[] crops = [.. genome.Region.Outskirts.Where(o => o is "field" or "vineyard" or "orchard")];
        int patches = crops.Length == 0 ? 0 : genome.Condition switch { SiteConditionState.Prosperous or SiteConditionState.HiddenCult => 9, SiteConditionState.WarFooted => 7, _ => 0 };
        for (int i = modules.Count; i < patches; i++) modules.Add(outskirts[crops[(i + (int)(Roll(genome, 50) * crops.Length)) % crops.Length]]);
        // Сектори обабіч дороги вільні: звідти заїжджають.
        double angle = axis.Angle + 0.55;
        double free = 2 * Math.PI - 1.1, width = modules.Sum(m => 2 * Math.Asin(Math.Min(0.95, (m.Keep + 2) / (wall + m.Keep + 4))));
        double gap = Math.Max(0, (free - width) / modules.Count);
        for (int i = 0; i < modules.Count; i++)
        {
            SiteModule module = modules[i];
            double far = Math.Min(wall + module.Keep + 4, genome.Radius + 22 - module.Keep), half = Math.Asin(Math.Min(0.95, (module.Keep + 2) / far));
            double at = module.Water ? genome.Seed.Edge : angle + half + gap * Roll(genome, 60 + i);
            if (!module.Water && angle + 2 * half > axis.Angle + 2 * Math.PI - 0.4) yield break;
            if (!module.Water) angle += 2 * half + gap;
            (double x, double z) = (Math.Cos(at), Math.Sin(at));
            yield return Place($"{module.Id}_{i}", module.Prefab, [(int)Math.Round(x * far), (int)Math.Round(z * far)], Axis.Turn(-x, -z), module.Keep);
        }
    }

    private static IEnumerable<WallPlan> WallsOf(SiteGenome genome)
    {
        double ruin = genome.Condition switch { SiteConditionState.Sacked => 0.55, SiteConditionState.Impoverished => 0.2, _ => 0 };
        foreach (double[][] piece in Ramparts(genome))
        {
            switch (genome.Perimeter)
            {
                case PerimeterKind.Hedge:
                    yield return new WallPlan(piece, Height: 4, Thick: 2, TowerRadius: 0, Block: "hedge", Open: true, Palisade: true);
                    break;
                case PerimeterKind.Palisade:
                    yield return new WallPlan(piece, Height: 8, Thick: 1, Every: 40, TowerRadius: 3, Block: genome.Region.Lawful ? "timber" : "orc_stake", Open: true, Palisade: true, Ruin: ruin);
                    break;
                case PerimeterKind.Stone:
                    yield return new WallPlan(piece, Height: 10, Thick: 2, Every: 36, TowerRadius: 3, TowerRise: 4, Open: true, Ruin: ruin);
                    break;
                case PerimeterKind.Earthwork:
                    yield return new WallPlan(piece, Height: 4, Thick: 1, TowerRadius: 0, Block: "orc_stake", Open: true, Palisade: true, Ruin: ruin);
                    break;
                case PerimeterKind.Moat:
                    yield return new WallPlan(piece, Height: 8, Thick: 2, Every: 44, TowerRadius: 3, TowerRise: 3, Square: true, Moat: 4, Open: true, Ruin: ruin);
                    break;
            }
        }
    }

    /// <summary>Огорожа шматками: розрив біля брами, а біля води чи кручі ще один, бо там захищає сама земля.</summary>
    private static IEnumerable<double[][]> Ramparts(SiteGenome genome)
    {
        double wall = genome.Radius * WallLine, gate = 6.5 / wall;
        double start = genome.Seed.Facing + gate, end = genome.Seed.Facing + 2 * Math.PI - gate;
        if (genome.Seed.Terrain is SiteTerrain.Cliff or SiteTerrain.River)
        {
            double edge = genome.Seed.Edge;
            while (edge < start) edge += 2 * Math.PI;
            if (edge - 0.5 > start + 0.3 && edge + 0.5 < end - 0.3)
            {
                yield return Piece(start, edge - 0.5);
                yield return Piece(edge + 0.5, end);
                yield break;
            }
        }

        yield return Piece(start, end);

        double[][] Piece(double from, double to)
        {
            int steps = Math.Max(1, (int)Math.Round((to - from) / (2 * Math.PI) * Corners));
            return [.. Enumerable.Range(0, steps + 1).Select(i => from + (to - from) * i / steps).Select((a, i) => Corner(genome, a, i == 0 || i == steps ? 1 : 0.96 + 0.1 * Roll(genome, 80 + i)))];
        }
    }

    private static IEnumerable<double[]> Outline(SiteGenome genome, double share)
        => Enumerable.Range(0, Corners).Select(i => Corner(genome, 2 * Math.PI * i / Corners, share));

    private static double[] Corner(SiteGenome genome, double angle, double share)
    {
        double far = genome.Radius * WallLine * share;
        return [Math.Cos(angle) * far, Math.Sin(angle) * far];
    }

    private static double Roll(SiteGenome genome, int salt) => Noise.Unit(genome.Seed.Column, genome.Seed.Row, genome.Seed.Seed + salt);

    private static Landmark Place(string id, string prefab, int[] at, int dir = 0, int keep = 0)
        => Place(id, [new Part(PartKind.Prefab, Id: prefab)], at, dir, keep);

    private static Landmark Place(string id, IReadOnlyList<Part> parts, int[] at, int dir = 0, int keep = 0) => new(id, at, parts, Dir: dir, Keep: keep);

    // Прапор у двох кольорах герба: за ним сусідні села розрізняють здалеку.
    private static Part[] HeraldPole(SiteHeraldry arms, bool flipped)
    {
        (string first, string second) = flipped ? (arms.Second, arms.Field) : (arms.Field, arms.Second);
        Part Cloth(int x, int y, int w, int h, string block) => new(PartKind.Box, [x, y, 0], [w, h, 1], Block: block, Foot: false);
        Part[] cloth = arms.Division switch
        {
            0 => [Cloth(1, 7, 2, 4, first), Cloth(3, 7, 2, 4, second)],
            1 => [Cloth(1, 9, 4, 2, first), Cloth(1, 7, 4, 2, second)],
            2 => [Cloth(1, 7, 4, 4, first), Cloth(1, 10, 1, 1, second), Cloth(2, 9, 1, 1, second), Cloth(3, 8, 1, 1, second), Cloth(4, 7, 1, 1, second)],
            _ => [Cloth(1, 9, 2, 2, first), Cloth(3, 9, 2, 2, second), Cloth(1, 7, 2, 2, second), Cloth(3, 7, 2, 2, first)]
        };
        return [new Part(PartKind.Box, [0, 0, 0], [1, 12, 1], Block: "timber"), .. cloth, new Part(PartKind.Box, [0, 12, 0], [1, 1, 1], Block: "gold", Foot: false)];
    }

    /// <summary>Осі місця: «вперед» до дороги, «вбік» уздовж неї.</summary>
    private readonly record struct Axis(double Angle)
    {
        private double X => Math.Cos(Angle);

        private double Z => Math.Sin(Angle);

        /// <summary>Поворот збірки, чий фасад у файлі дивиться на південь.</summary>
        public int Front => Turn(X, Z);

        public CompassDirection Side => Front switch { 1 => CompassDirection.West, 2 => CompassDirection.North, 3 => CompassDirection.East, _ => CompassDirection.South };

        public string GateKey => Front switch { 1 => "wholdworld:gate-west", 2 => "wholdworld:gate-north", 3 => "wholdworld:gate-east", _ => "wholdworld:gate-south" };

        public double[] At(double ahead, double aside) => [X * ahead - Z * aside, Z * ahead + X * aside];

        public int[] Point(double ahead, double aside) => [.. At(ahead, aside).Select(v => (int)Math.Round(v))];

        public int FrontTowards(double ahead, double aside) => Turn(X * ahead - Z * aside, Z * ahead + X * aside);

        public static int Turn(double x, double z) => Math.Abs(x) > Math.Abs(z) ? x > 0 ? 3 : 1 : z > 0 ? 0 : 2;
    }
}
