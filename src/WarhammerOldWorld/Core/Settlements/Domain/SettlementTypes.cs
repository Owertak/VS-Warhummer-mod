using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Вид деталі, з якої складають пам'ятки.</summary>
public enum PartKind
{
    /// <summary>Коробка: стіни з вікнами й поверхами або суцільний брус.</summary>
    Box,

    /// <summary>Кругла чи восьмикутна вежа.</summary>
    Tower,
    Cone,
    Dome,
    Onion,
    Pyramid,

    /// <summary>Двосхилий дах.</summary>
    Gable,

    /// <summary>Наскрізний отвір під аркою.</summary>
    Arch,
    Stairs,

    /// <summary>Балка, стіна, міст чи ланцюг між двома точками.</summary>
    Line,
    Ring,

    /// <summary>Воксельна статуя з figures.json.</summary>
    Figure,

    /// <summary>Міст на биках до самої землі.</summary>
    Viaduct,
    Tree,

    /// <summary>Арка з ребер.</summary>
    Ribs,
    Scatter,
    Prefab,
    House,

    /// <summary>Колодязь зі сходами до підземелля на рівні H світу, внизу зала. Сюди підключиться Підімперія й Глибинні шляхи.</summary>
    Shaft,

    /// <summary>Точка для інших систем: ShipyardAnchor, ContractBoard, Signpost.</summary>
    Anchor
}

/// <summary>
/// Одна деталь будівлі. Поля спільні для всіх видів, кожен вид читає свої.
/// Координати від точки пам'ятки: x на схід, y вгору від землі, z на південь.
/// </summary>
/// <param name="Block">Роль матеріалу зі styles.json або повний код блока.</param>
/// <param name="Trim">Матеріал кутів, зубців і обідків.</param>
/// <param name="Dir">Поворот деталі чвертями за годинниковою стрілкою.</param>
/// <param name="N">Скільки разів повторити деталь зі зсувом Step або по колу Around.</param>
/// <param name="Tier">Рівень міста, з якого деталь з'являється.</param>
public sealed record Part(
    PartKind Kind, int[]? At = null, int[]? Size = null, int R = 0, int H = 0, string Block = "wall", string? Trim = null,
    bool Hollow = false, int Floors = 0, string? Windows = null, int Every = 3, bool Crenel = false, int[]? To = null, int Width = 1,
    int Thick = 1, int Arc = 0, string? Id = null, int Dir = 0, int Scale = 1, int N = 1, int[]? Step = null, int Around = 0,
    int Pitch = 1, int Tier = 1, double Chance = 1, bool Foot = true, bool Sides = false, string? Door = null);

/// <summary>Місце з власною назвою або безіменна будівля.</summary>
/// <param name="NameKey">Ключ назви. Унікальні пам'ятки міста це ті, що мають назву.</param>
/// <param name="Y">Висота над рівнем міста; без неї пам'ятка стоїть на землі.</param>
/// <param name="Keep">Радіус, у якому не будують звичайних будинків.</param>
public sealed record Landmark(string Id, int[] At, IReadOnlyList<Part> Parts, string? NameKey = null, int Dir = 0, int? Y = null, int Keep = 0, int Tier = 1);

public enum TowerRoof
{
    Flat,
    Cone,
    Pyramid,
    Onion,
    Spikes
}

/// <summary>Міський мур по ламаній або колу.</summary>
/// <param name="Every">Крок між вежами.</param>
/// <param name="Moat">Ширина рову. Нуль означає, що рову немає.</param>
/// <param name="Open">Мур не замикається, наприклад біля набережної чи скелі.</param>
public sealed record WallPlan(
    IReadOnlyList<double[]>? Points = null, double Radius = 0, int Sides = 0, int Height = 9, int Thick = 3, int Every = 34, int TowerRadius = 4,
    int TowerRise = 5, TowerRoof Roof = TowerRoof.Cone, bool Square = false, bool Covered = false, string Block = "wall", string? Trim = null,
    int Moat = 0, bool Open = false, double Ruin = 0, bool Palisade = false, int Tier = 1);

/// <param name="Side">Куди дивиться брама.</param>
/// <param name="Style">Код збірки з prefabs.json, що стоїть у проїзді.</param>
/// <param name="Road">Точка за містом, де закінчується тракт.</param>
/// <param name="Inner">Брама старого муру всередині міста: міжміські тракти до неї не ведуть.</param>
public sealed record GatePlan(int[] At, CompassDirection Side, string NameKey, string Style = "gatehouse", int[]? Road = null, int Width = 5, bool Inner = false);

public sealed record StreetPlan(IReadOnlyList<double[]> Points, int Width = 4, string Block = "paving", bool Houses = true, bool Bridge = true);

public enum StreetPattern
{
    None,
    Grid,
    Radial,
    Rings,
    Organic
}

/// <summary>Район: сітка провулків і свій характер забудови.</summary>
/// <param name="Points">Межа району.</param>
/// <param name="House">Код типу будинків із houses.json, типово від культури міста.</param>
/// <param name="Ceiling">Вище за це над рівнем міста не будувати: за кварталом може стояти скеля.</param>
public sealed record DistrictPlan(
    string Id, IReadOnlyList<double[]> Points, StreetPattern Pattern = StreetPattern.Organic, double Spacing = 24, double Angle = 0,
    string? House = null, double Density = 0.85, int MinFloors = 1, int MaxFloors = 3, string Lane = "lane", int Tier = 1, double? Ceiling = null);

public sealed record SquarePlan(double[] At, double Radius, string Block = "paving", IReadOnlyList<double[]>? Points = null);

/// <summary>Причал уздовж води: набережна, склади, крани й місця для верфі.</summary>
/// <param name="From">Край набережної біля води.</param>
/// <param name="Water">У який бік вода.</param>
/// <param name="Anchors">Скільки якорів верфі поставити.</param>
public sealed record HarbourPlan(
    int[] From, int[] To, CompassDirection Water, int Depth = 10, int Cranes = 2, int Piers = 3, int PierLength = 14, int Anchors = 1,
    string Block = "quay", string Pier = "planks", string Crane = "port_crane", string? Warehouse = "warehouse", int Height = 2);

/// <summary>
/// Зовнішність міста. Python малює за цими числами текстури, тому кольори записані тут, а не в коді.
/// </summary>
/// <param name="Wall">Мур: візерунок, основний колір і колір розчину чи акценту.</param>
/// <param name="Motif">Знак міста на прапорі та фризі.</param>
public sealed record CityTextureProfile(
    string[] Wall, string[] Roof, string[] Paving, string[] House, string[] Base, string Timber, string[] Window, string[] Banner, string Motif,
    double Soot = 0, double Moss = 0, double Snow = 0, double Gold = 0,
    string? Donor = null);

/// <summary>План міста або типу села. Один формат для обох, тому нове місто чи село це лише новий файл.</summary>
/// <param name="Radius">Радіус забудови. За ним поселення плавно сходить у рельєф.</param>
/// <param name="BaseHeight">Рівень землі над морем. Без нього береться з рельєфу.</param>
/// <param name="Roughness">Наскільки зберегти природний рельєф усередині, 0..1.</param>
public sealed record SettlementPlan(
    string Id, string LayoutType, int Radius, IReadOnlyList<Landmark> Landmarks, double? BaseHeight = null, int Skirt = 45,
    IReadOnlyList<GroundOp>? Ground = null, IReadOnlyList<WallPlan>? Walls = null, IReadOnlyList<GatePlan>? Gates = null,
    IReadOnlyList<StreetPlan>? Streets = null, IReadOnlyList<SquarePlan>? Squares = null, IReadOnlyList<DistrictPlan>? Districts = null,
    IReadOnlyList<HarbourPlan>? Harbours = null, CityTextureProfile? Textures = null, string? House = null)
{
    /// <summary>Місця, яких немає в жодному іншому місті.</summary>
    public IEnumerable<Landmark> UniqueLandmarks => Landmarks.Where(l => l.NameKey is not null);

    /// <summary>Той самий план, повернутий чвертями за годинниковою стрілкою. Так одне креслення села має чотири вигляди.</summary>
    public SettlementPlan Rotate(int quarters)
    {
        SettlementPlan plan = this;
        for (int i = 0; i < (quarters & 3); i++) plan = plan.Quarter();
        return plan;
    }

    private SettlementPlan Quarter() => this with
    {
        Landmarks = [.. Landmarks.Select(l => l with { At = Turn(l.At), Dir = l.Dir + 1 })],
        Ground = Ground?.Select(g => g with
        {
            At = g.At is null ? null : Turn(g.At),
            Points = Turn(g.Points),
            Half = g.Half is null ? null : [g.Half[1], g.Half[0]]
        }).ToArray(),
        Walls = Walls?.Select(w => w with { Points = Turn(w.Points) }).ToArray(),
        Gates = Gates?.Select(g => g with { At = Turn(g.At), Side = Turn(g.Side), Road = g.Road is null ? null : Turn(g.Road) }).ToArray(),
        Streets = Streets?.Select(s => s with { Points = Turn(s.Points)! }).ToArray(),
        Squares = Squares?.Select(s => s with { At = Turn(s.At), Points = Turn(s.Points) }).ToArray(),
        Districts = Districts?.Select(d => d with { Points = Turn(d.Points)!, Angle = d.Angle + 90 }).ToArray(),
        Harbours = Harbours?.Select(h => h with { From = Turn(h.From), To = Turn(h.To), Water = Turn(h.Water) }).ToArray()
    };

    private static double[] Turn(double[] p) => [-p[1], p[0]];

    private static int[] Turn(int[] p) => [-p[1], p[0]];

    private static double[][]? Turn(IReadOnlyList<double[]>? points) => points?.Select(Turn).ToArray();

    private static CompassDirection Turn(CompassDirection side) => side switch
    {
        CompassDirection.North => CompassDirection.East,
        CompassDirection.East => CompassDirection.South,
        CompassDirection.South => CompassDirection.West,
        CompassDirection.West => CompassDirection.North,
        _ => side
    };

    /// <summary>
    /// Відбиток планування. Рахується з форми міста, а не з назви, тому дві копії під різними іменами мали б однаковий.
    /// </summary>
    public string LayoutSignature
    {
        get
        {
            var text = new System.Text.StringBuilder(LayoutType).Append('|').Append(Radius);
            foreach (WallPlan w in Walls ?? []) text.Append("|w").Append(w.Radius).Append(',').Append(w.Sides).Append(',').Append(w.Height).Append(Line(w.Points));
            foreach (StreetPlan s in Streets ?? []) text.Append("|s").Append(s.Width).Append(Line(s.Points));
            foreach (DistrictPlan d in Districts ?? []) text.Append("|d").Append(d.Pattern).Append(Line(d.Points));
            foreach (GroundOp g in Ground ?? []) text.Append("|g").Append(g.Shape).Append(g.Height).Append(g.Radius).Append(Line(g.Points));
            foreach (Landmark l in Landmarks) text.Append("|l").Append(string.Join(',', l.At)).Append('x').Append(l.Parts.Count);
            byte[] hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text.ToString()));
            return Convert.ToHexString(hash, 0, 8);
        }
    }

    private static string Line(IReadOnlyList<double[]>? points)
        => points is null ? "" : string.Join(';', points.Select(p => FormattableString.Invariant($"{p[0]:0}:{p[1]:0}")));
}

/// <summary>Тип будинку. Числа задають силует: вузькі сільванські вежі, низькі довгі хати Норски чи кам'яні куби гномів.</summary>
/// <param name="Jetty">На скільки блоків кожен поверх нависає над нижнім.</param>
/// <param name="Decor">Блок на гребені або куті даху.</param>
/// <param name="Ruin">Частка зруйнованих стін.</param>
public sealed record HouseType(
    string Id, int[] Width, int[] Depth, HouseRoof Roof, int FloorHeight = 4, int Jetty = 0, int Pitch = 1, string Base = "base", string Facade = "facade",
    string Frame = "frame", string RoofBlock = "roof", string Floor = "floor", bool Chimney = true, string? Decor = null, double Ruin = 0, int Post = 3,
    double Turret = 0, bool SideRidge = false, int BaseFloors = 1);

public enum HouseRoof
{
    Gable,
    Hip,
    Flat,
    Dome,
    Cone,
    Hull,
    Leaf,
    Tent
}

/// <summary>Матеріали культури: роль на код блока з підстановками {city}, {side} та {axis}.</summary>
public sealed record SettlementStyle(string Id, string House, IReadOnlyDictionary<string, string> Blocks, IReadOnlyDictionary<string, string>? Prefabs = null);

public sealed record Prefab(string Id, IReadOnlyList<Part> Parts);

/// <summary>Воксельна фігура: шари знизу вгору, рядки з півночі на південь, символ це роль із легенди.</summary>
public sealed record Figure(string Id, IReadOnlyDictionary<string, string> Legend, IReadOnlyList<string[]> Layers);

/// <summary>Точка, яку використовують інші системи: верф Етапу 3, дошка контрактів, дороговказ.</summary>
/// <param name="Level">Рівень того, що тут стоятиме: наприклад, ливарня T2, T3 чи T4. Нуль, якщо рівень не важить.</param>
public sealed record SettlementAnchor(string Type, int X, int Y, int Z, string? NameKey = null, int Level = 0);
