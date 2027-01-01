using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Tests;

public class ContinentComposerTests
{
    private static readonly WarhammerWorldAtlas World = WarhammerWorldAtlas.Parse(OldWorld.Read("continents/continents_registry.json"));
    private static readonly ContinentComposer Composer = Create(World);

    private static ContinentComposer Create(WarhammerWorldAtlas world)
        => new(world, world.ReferenceSize, [ContinentComposer.CreateLayer(world, world.Continents[0], OldWorld.Natural)]);

    [Fact]
    public void Nine_continents_are_registered_and_only_the_Old_World_is_enabled()
    {
        Assert.Equal(["old_world_and_norsca", "ulthuan", "naggaroth", "lustria", "southlands", "dark_lands", "mountains_of_mourn", "cathay", "chaos_wastes_north"], World.Continents.Select(c => c.ContinentId));
        Assert.Equal("old_world_and_norsca", Assert.Single(World.Continents, c => c.IsEnabled).ContinentId);
    }

    [Fact]
    public void Continent_bounds_never_overlap()
    {
        Assert.Empty(World.FindErrors());
        WarhammerWorldAtlas broken = World with { Continents = [World.Continents[0], World.Continents[1] with { WorldBounds = World.Continents[0].WorldBounds }] };
        Assert.Throws<ArgumentException>(() => Create(broken));
    }

    [Fact]
    public void Old_World_layer_covers_exactly_the_atlas_and_keeps_its_heights()
    {
        WorldBounds bounds = Composer.Layers[0].Bounds;
        (double x, double z) = OldWorld.Natural.Projection.ToBlocks(0, 0);
        Assert.Equal(x, bounds.MinX, 0.5);
        Assert.Equal(z, bounds.MinZ, 0.5);
        Assert.All(OldWorld.Atlas.Cities, c =>
        {
            (int cx, int cz) = OldWorld.Center(c.Id);
            Assert.Equal("old_world_and_norsca", Composer.Resolve(cx, cz)?.Manifest.ContinentId);
            Assert.Equal(OldWorld.Natural.HeightAt(cx, cz), Composer.HeightAt(cx, cz));
        });
    }

    [Theory]
    [InlineData("ulthuan")]
    [InlineData("naggaroth")]
    [InlineData("lustria")]
    [InlineData("southlands")]
    [InlineData("dark_lands")]
    [InlineData("cathay")]
    [InlineData("mountains_of_mourn")]
    [InlineData("chaos_wastes_north")]
    public void Disabled_continent_is_deep_ocean(string id)
    {
        WorldBounds slot = Composer.Slots.First(s => s.Manifest.ContinentId == id).Bounds;
        double x = (slot.MinX + slot.MaxX) / 2, z = (slot.MinZ + slot.MaxZ) / 2;
        Assert.True(Composer.IsOpenOcean(x, z));
        Assert.Equal(id, Composer.SlotAt(x, z)?.ContinentId);
        Assert.True(Composer.HeightAt(x, z) < -25);
    }

    [Fact]
    public void Slots_keep_the_canonical_compass()
    {
        WorldBounds old = Of("old_world_and_norsca"), ulthuan = Of("ulthuan");
        Assert.True(ulthuan.MaxX < old.MinX);
        Assert.True(Of("naggaroth").MaxX < ulthuan.MinX && Of("naggaroth").MinZ < ulthuan.MinZ);
        Assert.True(Of("lustria").MaxX < ulthuan.MinX && Of("lustria").MaxZ > ulthuan.MaxZ);
        Assert.True(Of("southlands").MinZ > old.MaxZ);
        Assert.True(Of("dark_lands").MinX > old.MaxX && Of("cathay").MinX > Of("dark_lands").MaxX);
        Assert.True(Of("mountains_of_mourn").MinX > Of("dark_lands").MaxX && Of("mountains_of_mourn").MaxX < Of("cathay").MinX);
        Assert.True(Of("chaos_wastes_north").MaxZ < old.MinZ);

        static WorldBounds Of(string id) => World.Continents.First(c => c.ContinentId == id).WorldBounds;
    }

    [Fact]
    public void Land_beyond_the_border_slopes_into_the_ocean_without_a_cliff()
    {
        WorldBounds bounds = Composer.Layers[0].Bounds;
        double previous = Composer.HeightAt(bounds.MaxX, 0);
        for (int d = 1; d <= World.ShelfWidth; d++)
        {
            double height = Composer.HeightAt(bounds.MaxX + d, 0);
            Assert.True(Math.Abs(height - previous) < 1.5, $"step {height - previous:0.0} at {d}");
            previous = height;
        }

        Assert.True(previous < -25);
    }

    [Theory]
    [InlineData(12000)]
    [InlineData(40000)]
    public void Bounds_scale_with_the_map(double size)
    {
        var composer = new ContinentComposer(World, size, []);
        Assert.Equal(World.Continents[1].WorldBounds.MinX * size / World.ReferenceSize, composer.Slots[1].Bounds.MinX, 6);
        Assert.True(composer.IsOpenOcean(0, 0));
    }

    [Fact]
    public void Manifest_file_repeats_the_registry_entry()
    {
        ContinentManifest manifest = GameData.ParseObject<ContinentManifest>(OldWorld.Read(OldWorld.Folder + "manifest.json"));
        Assert.Equal(World.Continents[0], manifest);
    }
}
