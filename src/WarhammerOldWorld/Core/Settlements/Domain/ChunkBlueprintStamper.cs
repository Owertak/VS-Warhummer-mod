namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>
/// Вирізає з міст, трактів і тунелів рівно один чанк. Кожен чанк рахується сам по собі, тому їх можна
/// створювати в будь-якому порядку, а на стиках нічого не рветься.
/// </summary>
public sealed class ChunkBlueprintStamper(SettlementEngine settlements)
{
    public const int Size = 32;
    private readonly MaterialSet burrow = new(settlements.Catalog.Style("skaven_underempire"), "skavenblight");
    private readonly Dictionary<string, MaterialSet> roadMaterials = settlements.Sites.Where(s => s.IsCity).ToDictionary(s => s.Id, settlements.MaterialsOf);

    /// <param name="put">x, y, z відносно центру карти та рівня моря й код блока.</param>
    public void Stamp(int chunkX, int chunkZ, Action<int, int, int, string> put)
    {
        settlements.Tunnels.Paint(chunkX, chunkZ, (x, y, z, role) => put(x, y, z, burrow.Resolve(role)));
        settlements.Roads.Paint(chunkX, chunkZ, (x, z) => (int)Math.Round(settlements.Terrain.HeightAt(x, z)),
            (road, x, y, z, role) => put(x, y, z, roadMaterials[road.StyleCity].Resolve(role)));

        foreach (SettlementSite site in settlements.SitesNear(chunkX * Size, chunkZ * Size, Size))
        {
            BlockCanvas canvas = settlements.Blueprint(site).Canvas;
            foreach ((int x, int y, int z, ushort block) in canvas.CellsIn(chunkX * Size - site.X, chunkZ * Size - site.Z, Size))
            {
                put(site.X + x, y, site.Z + z, canvas.Palette[block]);
            }
        }
    }

    /// <summary>Чи варто взагалі рахувати цей чанк.</summary>
    public bool Touches(int chunkX, int chunkZ) => settlements.SitesNear(chunkX * Size, chunkZ * Size, Size).Any();
}
