using System.Reflection;
using System.Text.Json;

namespace WarhammerOldWorld.Tests;

/// <summary>Культурний асет-пак: повні набори, назви двома мовами, моделі й контракт із класами гри.</summary>
public class CulturePackTests
{
    private static readonly string[] Containers = ["cu_chest", "cu_cabinet", "cu_cask", "cu_loot"];
    private static readonly string[] Doors = ["cu_door", "cu_gate"];
    private static readonly Assembly Own = Assembly.GetExecutingAssembly();

    private static readonly Dictionary<string, JsonElement> Blocks = Own.GetManifestResourceNames()
        .Where(n => n.StartsWith("culture-block/", StringComparison.Ordinal))
        .Select(Json).ToDictionary(b => b.GetProperty("code").GetString()!);

    private static readonly Dictionary<string, string> Shapes = Own.GetManifestResourceNames()
        .Where(n => n.StartsWith("culture-shape/", StringComparison.Ordinal))
        .ToDictionary(n => "wholdworld:block/culture/" + n["culture-shape/".Length..^".json".Length].Replace('\\', '/'));

    private static JsonElement Json(string resource)
    {
        using Stream stream = Own.GetManifestResourceStream(resource)!;
        return JsonDocument.Parse(stream).RootElement.Clone();
    }

    /// <summary>Варіанти без поворотів і половин ліжка: лише те, що гравець бачить як різні речі.</summary>
    private static IEnumerable<(string Code, string? Variant)> Variants()
    {
        foreach ((string code, JsonElement block) in Blocks)
        {
            JsonElement? own = block.TryGetProperty("variantgroups", out JsonElement groups)
                ? groups.EnumerateArray().Cast<JsonElement?>().FirstOrDefault(g =>
                    g!.Value.TryGetProperty("code", out JsonElement c) && c.GetString() is "culture" or "kind")
                : null;
            if (own is null) yield return (code, null);
            else
                foreach (JsonElement state in own.Value.GetProperty("states").EnumerateArray())
                    yield return (code, state.GetString());
        }
    }

    [Fact]
    public void PackHoldsAtLeastSixHundredDifferentBlocks() => Assert.True(Variants().Count() >= 600, $"{Variants().Count()}");

    [Fact]
    public void EveryCultureHasTheSameCoreSet()
    {
        var byCulture = Variants().Where(v => v.Variant is not null && v.Code is not ("cu_loot" or "cu_cot"))
            .GroupBy(v => v.Variant!).ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(11, byCulture.Count);
        Assert.All(byCulture.Values, count => Assert.Equal(55, count));
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void EveryBlockHasAName(string language)
    {
        Dictionary<string, string> names = Json($"lang/{language}.json").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);

        string[] nameless = [.. Variants().Select(v => v.Variant is null ? "block-" + v.Code : $"block-{v.Code}-{v.Variant}")
            .Where(key => !names.ContainsKey(key) && !names.ContainsKey(key + "-*"))];

        Assert.Empty(nameless);
    }

    [Fact]
    public void EveryShapeReferenceHasAModel()
    {
        string[] missing = [.. Blocks.Values.SelectMany(ShapePaths).Distinct().Where(path => !Shapes.ContainsKey(path))];

        Assert.Empty(missing);
    }

    private static IEnumerable<string> ShapePaths(JsonElement block)
    {
        if (block.TryGetProperty("shape", out JsonElement single)) yield return single.GetProperty("base").GetString()!;
        if (block.TryGetProperty("shapeByType", out JsonElement typed))
            foreach (JsonProperty entry in typed.EnumerateObject())
                yield return entry.Value.GetProperty("base").GetString()!;
    }

    [Fact]
    public void ContainersMatchTheTypedContainerOfTheGame()
    {
        foreach (string code in Containers)
        {
            JsonElement block = Blocks[code];
            Assert.Equal("BlockGenericTypedContainer", block.GetProperty("class").GetString());
            Assert.Equal("GenericTypedContainer", block.GetProperty("entityClass").GetString());
            foreach (JsonProperty entry in block.GetProperty("attributesByType").EnumerateObject())
            {
                string type = entry.Value.GetProperty("defaultType").GetString()!;
                Assert.True(entry.Value.GetProperty("quantitySlots").GetProperty(type).GetInt32() > 0, entry.Name);

                JsonElement model = Json(Shapes[entry.Value.GetProperty("shape").GetProperty(type).GetString()!]);
                Assert.Contains(block.GetProperty("texturesByType").GetProperty(entry.Name).EnumerateObject().Select(t => t.Name),
                    key => key.StartsWith(type + "-", StringComparison.Ordinal));
                foreach (JsonProperty texture in model.GetProperty("textures").EnumerateObject())
                    Assert.True(block.GetProperty("texturesByType").GetProperty(entry.Name).TryGetProperty($"{type}-{texture.Name}", out _), entry.Name + " " + texture.Name);
            }
        }
    }

    [Fact]
    public void ChestsCabinetsAndDoorsOpenAndCloseAgain()
    {
        foreach ((string code, string animation) in new[] { ("chest", "lidopen"), ("cabinet", "lidopen"), ("door", "opened"), ("gate", "opened") })
        {
            foreach (string path in Shapes.Keys.Where(p => p.EndsWith("/" + code, StringComparison.Ordinal)))
            {
                JsonElement moving = Assert.Single(Json(Shapes[path]).GetProperty("animations").EnumerateArray(), a => a.GetProperty("code").GetString() == animation);
                Assert.Equal("Rewind", moving.GetProperty("onActivityStopped").GetString());
            }
        }
    }

    [Fact]
    public void DoorsUseTheDoorBehaviourOfTheGame()
    {
        foreach (string code in Doors)
            Assert.Contains(Blocks[code].GetProperty("entityBehaviors").EnumerateArray(), b => b.GetProperty("name").GetString() == "Door");
    }

    [Fact]
    public void ContainersTurnWithThePlayerAndEachCultureHasItsOwnIcon()
    {
        foreach (string code in Containers)
        {
            JsonElement block = Blocks[code];
            foreach (JsonProperty entry in block.GetProperty("attributesByType").EnumerateObject())
            {
                string type = entry.Value.GetProperty("defaultType").GetString()!;
                Assert.StartsWith("22.5deg", entry.Value.GetProperty("rotatatableInterval").GetProperty(type).GetString());
                Assert.Equal(block.GetProperty("variantgroups")[0].GetProperty("code").GetString(), entry.Value.GetProperty("variantByGroupInventory").GetString());
            }

            // Гра після ламання віддає east із типом: у творчому інвентарі має лежати такий самий стос.
            JsonElement stacks = Assert.Single(block.GetProperty("creativeinventoryStacksByType").EnumerateObject()).Value[0].GetProperty("stacks");
            Assert.All(stacks.EnumerateArray(), stack =>
            {
                Assert.EndsWith("-east", stack.GetProperty("code").GetString());
                Assert.True(stack.GetProperty("attributes").TryGetProperty("type", out _));
            });
        }
    }

    [Fact]
    public void FacedBlocksLookAtThePlayerWhoPlacesThem()
    {
        JsonElement chair = Blocks["cu_chair"];
        Assert.Equal(0, chair.GetProperty("shapeByType").GetProperty("*-empire-north").GetProperty("rotateY").GetInt32());
        Assert.Equal(180, chair.GetProperty("shapeByType").GetProperty("*-empire-south").GetProperty("rotateY").GetInt32());

        foreach (JsonElement block in Blocks.Values.Where(b => b.TryGetProperty("behaviors", out JsonElement list)
                     && list.EnumerateArray().Any(x => x.GetProperty("name").GetString() == "HorizontalOrientable")))
        {
            Assert.Equal("north", block.GetProperty("behaviors")[0].GetProperty("properties").GetProperty("dropBlockFace").GetString());
            Assert.All(block.GetProperty("creativeinventory").GetProperty("wholdworld").EnumerateArray(),
                pattern => Assert.EndsWith("-north", pattern.GetString()));
        }
    }
}
