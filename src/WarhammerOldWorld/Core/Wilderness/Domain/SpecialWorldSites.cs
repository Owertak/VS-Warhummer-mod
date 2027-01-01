namespace WarhammerOldWorld.Core.Wilderness.Domain;

/// <summary>Єдине у світі місце: Мордгайм, Драхенфельс, Кривавий замок. Має власне креслення й знак на карті.</summary>
/// <param name="At">Частки карти, як в atlas.json.</param>
/// <param name="Plan">Файл у теці sites.</param>
/// <param name="MaterialCity">Місто, чиї текстури носять стіни, або сам план, якщо він має свої.</param>
/// <param name="LoreKey">Оповідь для карти.</param>
/// <param name="Encounter">Хто тут чатує. Читають наступні спринти.</param>
/// <param name="Turn">Поворот креслення чвертями, щоб брама дивилася на тракт.</param>
/// <param name="Icon">Знак на стратегічній карті.</param>
public sealed record SpecialWorldSite(
    string Id, string NameKey, double[] At, string Plan, string StyleId, string MaterialCity, int Danger, string Icon, string LoreKey, string Encounter,
    int Turn = 0);

/// <summary>Вміст special_world_sites.json.</summary>
public sealed record SpecialWorldSites(int Version, IReadOnlyList<SpecialWorldSite> Sites)
{
    public const string FileName = "special_world_sites.json", PlansFolder = "sites";
}
