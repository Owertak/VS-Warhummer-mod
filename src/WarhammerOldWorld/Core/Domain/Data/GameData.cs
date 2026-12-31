using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WarhammerOldWorld.Core.Domain.Data;

/// <summary>
/// Читає таблиці з папки <c>data/</c>, вбудовані у збірку. Невідоме або пропущене поле це помилка,
/// тому одрук у JSON видно одразу в тестах, а не в грі.
/// </summary>
public static class GameData
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) }
    };

    public static IReadOnlyList<T> Load<T>(string fileName)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(fileName)
                              ?? throw new InvalidOperationException($"Embedded table '{fileName}' is missing.");
        return Parse<T>(stream);
    }

    public static IReadOnlyList<T> Parse<T>(Stream json)
        => JsonSerializer.Deserialize<List<T>>(json, Options) ?? throw new JsonException("The table is empty.");
}
