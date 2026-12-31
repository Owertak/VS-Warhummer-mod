using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Taverns.Domain;

/// <summary>Призначення блока в таверні. Який саме блок стоїть на цьому місці, вирішує стиль держави.</summary>
public enum TavernRole
{
    Foundation,
    Floor,
    Plinth,
    FramePost,
    FrameBeam,
    Infill,
    Window,
    Door,
    RoofSlope,
    RoofFill,
    Chimney,
    Hearth,
    Table,
    Bench,
    Chair,
    Counter,
    Barrel,
    HangingLantern,
    WallLantern,
    Sign,
    Banner,
    ContractBoard,

    /// <summary>Прилавок зброяра посеред шинквасу.</summary>
    ArmsStall
}

/// <summary>Сторони за годинниковою стрілкою; північ це -Z, схід це +X.</summary>
public enum TavernSide
{
    North,
    East,
    South,
    West
}

/// <summary>Архітектура таверни однієї держави, рядок таблиці <c>data/tavern_styles.json</c>.</summary>
/// <param name="CommandName">Коротка назва для команди /wh_spawn_tavern.</param>
/// <param name="RoofRise">На скільки блоків дах піднімається за крок: 1 звичайний, 2 стрімкий.</param>
/// <param name="Chimneys">Один димар або два, як у майстернях Нульна.</param>
/// <param name="LogWalls">Суцільні стіни зі зрубу замість каркаса із заповненням.</param>
/// <param name="Blocks">Код блока для кожної ролі. {side} і {axis} підставляються за напрямом.</param>
public sealed record TavernStyle(
    string StateId, string CommandName, int RoofRise, int Chimneys, bool LogWalls, IReadOnlyDictionary<TavernRole, string> Blocks)
{
    public string BlockCode(TavernRole role, TavernSide side) => Blocks[role]
        .Replace("{side}", side switch
        {
            TavernSide.North => "north",
            TavernSide.East => "east",
            TavernSide.South => "south",
            _ => "west"
        })
        .Replace("{axis}", side is TavernSide.North or TavernSide.South ? "ns" : "we");
}

public static class TavernStyleRegistry
{
    public static IReadOnlyList<TavernStyle> All { get; } = GameData.Load<TavernStyle>("tavern_styles.json");

    public static TavernStyle? FindByCommandName(string name)
        => All.FirstOrDefault(s => string.Equals(s.CommandName, name, StringComparison.OrdinalIgnoreCase));

    public static TavernStyle Get(string stateId) => All.First(s => s.StateId == stateId);
}
