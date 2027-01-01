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

    /// <summary>Один об'єкт, вбудований у DLL.</summary>
    public static T LoadObject<T>(string fileName) where T : class
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(fileName)
                              ?? throw new InvalidOperationException($"Embedded table '{fileName}' is missing.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return ParseObject<T>(memory.ToArray());
    }

    /// <summary>Читає один об'єкт, наприклад атлас або план міста, з тими самими суворими правилами.</summary>
    public static T ParseObject<T>(ReadOnlySpan<byte> json) where T : class
    {
        // Редактори у Windows інколи додають BOM, якого System.Text.Json не приймає.
        if (json.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) json = json[3..];
        return JsonSerializer.Deserialize<T>(json, Options) ?? throw new JsonException("The document is empty.");
    }

    public static IReadOnlyList<T> Parse<T>(Stream json)
        => JsonSerializer.Deserialize<List<T>>(json, Options) ?? throw new JsonException("The table is empty.");
}
