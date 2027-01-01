using System.Collections.Concurrent;
using System.Reflection;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Tests;

/// <summary>Справжня карта мода для тестів. Завантажується один раз, бо розпакувати 4096x4096 не миттєво.</summary>
internal static class OldWorld
{
    public const string Folder = "oldworld/";

    private static readonly Lazy<OldWorldRasters> LazyRasters = new(() => OldWorldRasters.Load(name => Read(Folder + name)));
    private static readonly Lazy<OldWorldTerrainEngine> LazyNatural = new(() => CreateTerrain(MapSize.GrandOldWorld));

    private static readonly ConcurrentDictionary<MapSize, Lazy<WarhammerWorld>> Worlds = new();

    public static OldWorldAtlas Atlas => OldWorldAtlas.BuiltIn;

    public static OldWorldRasters Rasters => LazyRasters.Value;

    /// <summary>Рельєф Великого Старого Світу без поселень.</summary>
    public static OldWorldTerrainEngine Natural => LazyNatural.Value;

    /// <summary>Увесь світ Великого Старого Світу: рельєф, міста, тракти, клімат і породи.</summary>
    public static WarhammerWorld World => At(MapSize.GrandOldWorld);

    public static WarhammerWorld At(MapSize size)
        => Worlds.GetOrAdd(size, s => new Lazy<WarhammerWorld>(() => WarhammerWorld.Load(Read, List, s))).Value;

    public static OldWorldTerrainEngine CreateTerrain(MapSize size)
    {
        MapProjection projection = MapProjection.For(Atlas, size);
        return new OldWorldTerrainEngine(Atlas, Rasters, projection, new VectorHydrologySpline(Atlas, projection));
    }

    public static byte[] Read(string path)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(path)
                              ?? throw new FileNotFoundException(path);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    public static IEnumerable<string> List(string folder)
        => Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith(folder + "/", StringComparison.Ordinal)).Order();

    public static (int X, int Z) Center(string cityId, OldWorldTerrainEngine? terrain = null)
        => (terrain ?? Natural).Projection.CenterOf(Atlas.FindCity(cityId)!);
}
