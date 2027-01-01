using System.Text.Json;
using System.Text.Json.Serialization;
using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.Map;

namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>Розмір карти. Число в блоках лежить в atlas.json.</summary>
public enum MapSize
{
    /// <summary>24 000 блоків, лише для швидких перевірок. Так само звалась Campaign до версії 0.3.</summary>
    Compact,

    /// <summary>280 000 блоків: справжній Старий Світ, 21-25 тисяч блоків між столицями.</summary>
    GrandOldWorld
}

/// <summary>Характер рельєфу регіону.</summary>
public enum ReliefKind
{
    Hills,
    ForestHills,
    Basin,
    Alpine,
    Swamp,
    Steppe,
    Mesa,
    Broken
}

/// <summary>Одна з десяти великих земель.</summary>
/// <param name="CorruptionRate">Приріст Порчі у відсоткових пунктах за реальну хвилину.</param>
public sealed record AtlasRegion(
    string Id, ProvinceId Province, string NameKey, string StyleId, string OwnerFactionId, CorruptionType CorruptionType,
    float CorruptionRate, int DangerTier, AtlasClimate Climate, ReliefKind Relief);

/// <param name="Temperature">Середньорічна температура на рівні моря, °C.</param>
/// <param name="Rainfall">Опади, 0..1.</param>
public sealed record AtlasClimate(double Temperature, double Rainfall, double Forest, double Shrubs, double Fog);

/// <summary>Відхилення провінції від клімату її регіону.</summary>
public sealed record AtlasClimateOverride(
    double? Temperature = null, double? Rainfall = null, double? Forest = null, double? Shrubs = null, double? Fog = null);

/// <param name="Rock">Код породи гри без префікса, наприклад granite.</param>
public sealed record RockLayer(string Rock, int Thickness);

/// <param name="Seeds">Точки, навколо яких лежить провінція, у частках карти.</param>
public sealed record AtlasProvince(
    string Id, string NameKey, string Region, IReadOnlyList<double[]> Seeds, IReadOnlyList<RockLayer> Strata, AtlasClimateOverride Climate);

/// <param name="At">Частки карти: із заходу на схід і з півночі на південь.</param>
/// <param name="PortSide">З якого боку міста вода, якщо це порт.</param>
/// <param name="Landmark">Орієнтир для /wh_where, якщо місто ним є.</param>
/// <param name="PortOffset">Скільки блоків від центру міста до осі річки чи фарватеру.</param>
/// <param name="SatelliteOf">Місто-господар, якщо це частина більшої столиці, як галявини Атель-Лорену.</param>
public sealed record AtlasCity(
    string Id, string NameKey, string Province, double[] At, int Tier, string StyleId, string LayoutType, bool Flagship,
    CompassDirection? PortSide, LandmarkId? Landmark, double PortOffset = 0, string? SatelliteOf = null);

/// <param name="Bearing">Напрям від міста-господаря у градусах за годинниковою стрілкою від півночі.</param>
/// <param name="Distance">Відстань від міста в блоках. Від розміру карти не залежить.</param>
public sealed record AtlasVillage(
    string Id, string NameKey, string Parent, string Archetype, double Bearing, double Distance, int Tier, string StyleId);

public enum WaterwayKind
{
    River,
    Delta,
    Fjord,
    Fairway
}

/// <param name="Points">Точки русла; "@місто" веде русло повз причал цього міста.</param>
/// <param name="Width">Ширина в блоках. Від розміру карти не залежить.</param>
/// <param name="Depth">Глибина посередині під рівнем моря.</param>
public sealed record AtlasRiver(
    string Id, string NameKey, WaterwayKind Kind, IReadOnlyList<AtlasPoint> Points, double Width, double Depth, bool Navigable, string? Into);

public sealed record AtlasRange(string Id, string NameKey, IReadOnlyList<double[]> Line, double Width, double Height, string Rock);

/// <param name="Floor">Висота дна перевалу над рівнем моря.</param>
public sealed record AtlasPass(string Id, string NameKey, IReadOnlyList<double[]> Line, double Width, double Floor);

public sealed record AtlasWetland(string Id, string NameKey, double[] At, double Radius);

public sealed record AtlasLake(string Id, string NameKey, double[] At, double Radius, double Depth);

public sealed record AtlasSea(string Id, string NameKey, double[] At);

/// <summary>Великий ліс зі своїм ім'ям на стратегічній карті.</summary>
public sealed record AtlasWood(string Id, string NameKey, double[] At);

/// <summary>Великий тракт між містами. Кінцем може бути й село, як-от факторія на узліссі, де закінчується дорога людей.</summary>
public sealed record AtlasRoad(string From, string To);

/// <param name="Points">Коди міст, які з'єднує тунель.</param>
public sealed record AtlasTunnel(string Id, IReadOnlyList<string> Points, int Y);

/// <summary>Орієнтир поза містом: камінь, руїна чи печера.</summary>
public sealed record AtlasPlace(LandmarkId Landmark, ProvinceId Province, double[] At);

public sealed record AtlasZone(ExplorationZoneId Id, ProvinceId Province, double[] At, double Radius, int DangerTier);

/// <summary>Точка русла: або частки карти, або причал міста.</summary>
[JsonConverter(typeof(AtlasPointConverter))]
public readonly record struct AtlasPoint(double U, double V, string? City = null);

public sealed class AtlasPointConverter : JsonConverter<AtlasPoint>
{
    public override AtlasPoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            string text = reader.GetString()!;
            return text.StartsWith('@') ? new AtlasPoint(0, 0, text[1..]) : throw new JsonException($"'{text}' must start with @.");
        }

        double[]? at = JsonSerializer.Deserialize<double[]>(ref reader, options);
        return at is { Length: 2 } ? new AtlasPoint(at[0], at[1]) : throw new JsonException("A point is [u, v] or \"@city\".");
    }

    public override void Write(Utf8JsonWriter writer, AtlasPoint value, JsonSerializerOptions options)
        => throw new NotSupportedException("The atlas is read-only.");
}
