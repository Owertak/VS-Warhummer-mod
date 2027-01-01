using System.Text.RegularExpressions;
using Xunit;

namespace WarhammerOldWorld.Tests;

/// <summary>
/// Тести не бачать клієнта гри, тому це перевірка самого коду. У 1.22 під час PostRenderInteractiveElements і PostRender
/// шейдер gui вже не активний: 0.3.1 вилетіла саме так, малюючи підказку карти.
/// </summary>
public sealed partial class ClientRenderTests
{
    private static readonly string Sources = Find();

    private static string Find()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "src", "WarhammerOldWorld");
            if (Directory.Exists(path)) return path;
        }

        throw new DirectoryNotFoundException("src/WarhammerOldWorld");
    }

    private static IEnumerable<string> Files => Directory.EnumerateFiles(Sources, "*.cs", SearchOption.AllDirectories)
        .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    /// <summary>Тіло методу від першої дужки до парної, або вираз після =&gt;.</summary>
    private static IEnumerable<string> Bodies(string code, Regex header)
    {
        foreach (Match match in header.Matches(code))
        {
            int start = match.Index + match.Length;
            while (char.IsWhiteSpace(code[start])) start++;
            if (code[start] != '{')
            {
                yield return code[start..code.IndexOf(';', start)];
                continue;
            }

            int depth = 0, end = start;
            do depth += code[end] == '{' ? 1 : code[end] == '}' ? -1 : 0;
            while (++end < code.Length && depth > 0);
            yield return code[start..end];
        }
    }

    [GeneratedRegex(@"\boverride\s+void\s+(?:PostRender\w*|OnFinalizeFrame)\s*\([^)]*\)")]
    private static partial Regex LateRender();

    [GeneratedRegex(@"\bRender2D\w*\s*\(|\bRender2DTexture")]
    private static partial Regex Draws();

    [GeneratedRegex(@"\b([A-Z]\w*)\s*\(")]
    private static partial Regex Call();

    [Fact]
    public void Nothing_draws_2d_after_the_gui_shader_is_off()
    {
        List<string> bad = [];
        foreach (string file in Files)
        {
            string code = File.ReadAllText(file);
            foreach (string body in Bodies(code, LateRender()))
            {
                // Разом із власними методами файлу, які звідти викликають: малювання не сховати на крок глибше.
                HashSet<string> seen = [];
                Queue<string> open = new([body]);
                while (open.TryDequeue(out string? part))
                {
                    if (Draws().IsMatch(part)) bad.Add(Path.GetFileName(file));
                    foreach (string name in Call().Matches(part).Select(m => m.Groups[1].Value).Where(seen.Add))
                    {
                        var own = new Regex($@"\b(?:private|protected|internal|public)\b[^;{{}}=()]*\s{name}\s*\([^)]*\)");
                        foreach (string next in Bodies(code, own)) open.Enqueue(next);
                    }
                }
            }
        }

        Assert.Empty(bad.Distinct());
    }

    [Fact]
    public void Fonts_are_never_disposed_by_hand()
    {
        // CairoFont.Dispose гри падає на ненамальованому шрифті, а сама гра його не викликає.
        Assert.All(Files, file => Assert.DoesNotMatch(@"[Ff]ont\??\.Dispose\(\)", File.ReadAllText(file)));
    }

    [Fact]
    public void Worldgen_writes_blocks_only_through_the_safe_helper()
    {
        string[] direct = [.. Files.Where(f => File.ReadAllText(f).Contains("SetBlockUnsafe(", StringComparison.Ordinal)).Select(f => Path.GetFileName(f)!)];
        Assert.Equal(["ChunkWrite.cs"], direct);
        Assert.Contains("id == 0 && data.GetBlockIdUnsafe(index) == 0", File.ReadAllText(Files.Single(f => Path.GetFileName(f) == "ChunkWrite.cs")));
    }

    [Fact]
    public void The_map_draws_its_tooltip_while_the_gui_shader_is_on()
    {
        string code = File.ReadAllText(Files.Single(f => Path.GetFileName(f) == "StrategicMapElement.cs"));
        string render = Bodies(code, new Regex(@"override\s+void\s+RenderInteractiveElements\s*\([^)]*\)")).Single();
        Assert.Contains("DrawTip()", render);
        Assert.DoesNotContain("PostRenderInteractiveElements(float", code);
    }
}
