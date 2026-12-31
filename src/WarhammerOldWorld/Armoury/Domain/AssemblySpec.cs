using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Armoury.Domain;

/// <param name="Code">Повний код предмета з доменом.</param>
public sealed record AssemblyPart(string Code, int Quantity = 1);

public enum AssemblyCategory
{
    Melee,
    Ranged,
    Artillery
}

/// <summary>Складання готового виробу з частин на верстаку зброяра, рядок таблиці <c>data/assembly.json</c>.</summary>
/// <param name="Output">Повний код виробу.</param>
public sealed record AssemblySpec(string Output, AssemblyCategory Category, IReadOnlyList<AssemblyPart> Parts)
{
    /// <param name="count">Скільки предметів із таким кодом має гравець.</param>
    public bool CanAssemble(Func<string, int> count) => Parts.All(part => count(part.Code) >= part.Quantity);
}

public static class AssemblyRegistry
{
    private static readonly Dictionary<string, AssemblySpec> ByOutput = GameData.Load<AssemblySpec>("assembly.json").ToDictionary(a => a.Output);

    public static IReadOnlyCollection<AssemblySpec> All => ByOutput.Values;

    public static AssemblySpec? Find(string output) => ByOutput.GetValueOrDefault(output);
}
