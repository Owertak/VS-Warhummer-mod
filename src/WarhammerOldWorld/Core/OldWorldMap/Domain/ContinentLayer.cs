using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>Прямокутник у глобальних координатах світу: нуль це спавн, схід +X, південь +Z.</summary>
public sealed record WorldBounds(double MinX, double MinZ, double MaxX, double MaxZ)
{
    public WorldBounds Scaled(double factor) => new(MinX * factor, MinZ * factor, MaxX * factor, MaxZ * factor);

    public bool Contains(double x, double z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

    public bool Overlaps(WorldBounds other) => MinX < other.MaxX && other.MinX < MaxX && MinZ < other.MaxZ && other.MinZ < MaxZ;

    /// <summary>Відстань до найближчого краю зовні. Усередині нуль.</summary>
    public double DistanceTo(double x, double z)
    {
        double dx = Math.Max(Math.Max(MinX - x, x - MaxX), 0), dz = Math.Max(Math.Max(MinZ - z, z - MaxZ), 0);
        return Math.Sqrt(dx * dx + dz * dz);
    }

    public (double X, double Z) Clamp(double x, double z) => (Math.Clamp(x, MinX, MaxX), Math.Clamp(z, MinZ, MaxZ));
}

/// <summary>Опис континенту. Лише дані: новий континент додається файлами, а не кодом.</summary>
/// <param name="WorldBounds">Межі в блоках для розміру Campaign. Для інших розмірів множаться разом із картою.</param>
/// <param name="IsEnabled">Вимкнений слот тримає місце на карті, але на ньому лише океан.</param>
/// <param name="Folder">Папка з картами. У зарезервованого слота її ще немає.</param>
public sealed record ContinentManifest(
    string ContinentId, string NameKey, WorldBounds WorldBounds, bool IsEnabled, string? Folder = null, string Atlas = "atlas.json",
    string Elevation = "elevation.png", string Hydrology = "hydrology.png", string BiomesStrata = "biomes_strata.png", string Cities = "cities");

/// <summary>Реєстр усіх континентів із <c>worldgen/continents/continents_registry.json</c>.</summary>
/// <param name="ReferenceSize">Сторона карти Старого Світу, для якої записано WorldBounds.</param>
/// <param name="ShelfWidth">Ширина шельфу, на якій суходіл за межею континенту спускається в океан.</param>
/// <param name="OceanDepth">Глибина відкритого океану.</param>
public sealed record WarhammerWorldAtlas(double ReferenceSize, double ShelfWidth, double OceanDepth, IReadOnlyList<ContinentManifest> Continents)
{
    public const string RegistryFile = "continents_registry.json";

    public static WarhammerWorldAtlas Parse(ReadOnlySpan<byte> json) => GameData.ParseObject<WarhammerWorldAtlas>(json);

    public IEnumerable<string> FindErrors()
    {
        for (int i = 0; i < Continents.Count; i++)
        {
            ContinentManifest a = Continents[i];
            if (a.IsEnabled && a.Folder is null) yield return $"continent '{a.ContinentId}' is enabled but has no folder";
            foreach (ContinentManifest b in Continents.Skip(i + 1))
            {
                if (a.ContinentId == b.ContinentId) yield return $"continent '{a.ContinentId}' is listed twice";
                if (a.WorldBounds.Overlaps(b.WorldBounds)) yield return $"continents '{a.ContinentId}' and '{b.ContinentId}' overlap";
            }
        }
    }
}

/// <summary>Увімкнений континент із готовим рельєфом. Координати рельєфу такі самі глобальні.</summary>
public sealed record ContinentLayer(ContinentManifest Manifest, WorldBounds Bounds, OldWorldTerrainEngine Terrain);

/// <summary>
/// Складає світ із континентів. Усередині меж відповідає рельєф континенту без жодних змін,
/// за межами земля плавно йде в глибокий океан. Нові шари не зсувають координат старих.
/// </summary>
public sealed class ContinentComposer
{
    private readonly WarhammerWorldAtlas world;
    private readonly double scale;

    public ContinentComposer(WarhammerWorldAtlas world, double mapSize, IReadOnlyList<ContinentLayer> layers)
    {
        string[] errors = [.. world.FindErrors()];
        if (errors.Length > 0) throw new ArgumentException("The continent registry is broken: " + string.Join("; ", errors), nameof(world));
        (this.world, scale, Layers) = (world, mapSize / world.ReferenceSize, layers);
        Slots = [.. world.Continents.Select(c => (c, c.WorldBounds.Scaled(scale)))];
    }

    public IReadOnlyList<ContinentLayer> Layers { get; }

    /// <summary>Усі континенти, також вимкнені, з межами для поточного розміру карти.</summary>
    public IReadOnlyList<(ContinentManifest Manifest, WorldBounds Bounds)> Slots { get; }

    public static ContinentLayer CreateLayer(WarhammerWorldAtlas world, ContinentManifest manifest, OldWorldTerrainEngine terrain)
        => new(manifest, manifest.WorldBounds.Scaled(terrain.Projection.Size / world.ReferenceSize), terrain);

    /// <summary>Активний континент у точці або null, якщо там океан.</summary>
    public ContinentLayer? Resolve(double x, double z) => Layers.FirstOrDefault(l => l.Bounds.Contains(x, z));

    /// <summary>Чий це слот, навіть якщо континент іще вимкнено.</summary>
    public ContinentManifest? SlotAt(double x, double z) => Slots.FirstOrDefault(s => s.Bounds.Contains(x, z)).Manifest;

    public bool IsOpenOcean(double x, double z) => Resolve(x, z) is null;

    public double HeightAt(double x, double z)
    {
        if (Resolve(x, z) is { } inside) return inside.Terrain.HeightAt(x, z);
        double ocean = -world.OceanDepth + Noise.Fbm(x / 220, z / 220, 4001, 3) * 5;
        if (Layers.Count == 0) return ocean;

        ContinentLayer nearest = Layers.MinBy(l => l.Bounds.DistanceTo(x, z))!;
        double distance = nearest.Bounds.DistanceTo(x, z);
        if (distance >= world.ShelfWidth) return ocean;
        (double edgeX, double edgeZ) = nearest.Bounds.Clamp(x, z);
        return Noise.Lerp(nearest.Terrain.HeightAt(edgeX, edgeZ), ocean, Noise.Smooth(0, world.ShelfWidth, distance));
    }

    /// <summary>Найближчий активний шар: його клімат і породи продовжуються на шельф.</summary>
    public ContinentLayer? NearestLayer(double x, double z) => Layers.Count == 0 ? null : Layers.MinBy(l => l.Bounds.DistanceTo(x, z));
}
