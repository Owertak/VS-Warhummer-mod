using System.Text;
using System.Text.Json;
using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Domain.VisualIdentity;
using WarhammerOldWorld.LordsAndSquads.Domain;
using WarhammerOldWorld.Naval.Domain;

namespace WarhammerOldWorld.Tests;

public class VisualIdentityTests
{
    private static readonly string[] FlagshipStates =
        ["empire_reikland", "empire_nuln", "empire_middenland", "sylvania_von_carstein", "dwarfs_barak_varr"];

    [Theory]
    [InlineData("empire_reikland", WeaponMotif.TwinTailedComet)]
    [InlineData("empire_nuln", WeaponMotif.BrassCogworks)]
    [InlineData("empire_middenland", WeaponMotif.UlricWolf)]
    [InlineData("sylvania_von_carstein", WeaponMotif.VampiricBatGothic)]
    [InlineData("dwarfs_karaz_a_karak", WeaponMotif.DwarfGeometricRune)]
    [InlineData("dwarfs_barak_varr", WeaponMotif.DwarfGeometricRune)]
    [InlineData("dwarfs_zhufbar", WeaponMotif.DwarfGeometricRune)]
    [InlineData("skaven_skryre", WeaponMotif.WarpPipes)]
    [InlineData("chaos_norsca", WeaponMotif.ChaosSpikes)]
    [InlineData("greenskins_black_crag", WeaponMotif.OrcScrapBolts)]
    public void State_has_its_canonical_motif(string stateId, WeaponMotif expected)
        => Assert.Equal(expected, StateVisualRegistry.Get(stateId).WeaponMotif);

    [Fact]
    public void No_two_states_share_a_palette()
        => Assert.Equal(StateVisualRegistry.All.Count, StateVisualRegistry.All
            .Select(s => (s.PrimaryHex, s.SecondaryHex, s.MetalAccentHex, s.WoodToneHex)).Distinct().Count());

    [Fact]
    public void No_two_states_share_a_primary_color()
        => Assert.Equal(StateVisualRegistry.All.Count, StateVisualRegistry.All.Select(s => s.PrimaryHex).Distinct().Count());

    [Fact]
    public void Flagship_states_differ_in_motif_walls_roof_and_shipyard()
    {
        StateVisualProfile[] states = [.. FlagshipStates.Select(StateVisualRegistry.Get)];

        Assert.Equal(states.Length, states.Select(s => s.WeaponMotif).Distinct().Count());
        Assert.Equal(states.Length, states.Select(s => s.Architecture.Walls).Distinct().Count());
        Assert.Equal(states.Length, states.Select(s => s.Architecture.Roof).Distinct().Count());
        Assert.Equal(states.Length, states.Select(s => s.Shipyard.Dock).Distinct().Count());
        Assert.Equal(states.Length, states.Select(s => s.Shipyard.Crane).Distinct().Count());
        Assert.Equal(states.Length, states.Select(s => s.Shipyard.Lighting).Distinct().Count());
    }

    [Fact]
    public void No_two_shipyards_have_the_same_specification()
        => Assert.Equal(StateVisualRegistry.All.Count, StateVisualRegistry.All
            .Select(s => (s.Shipyard.Dock, s.Shipyard.Crane, s.Shipyard.Lighting, string.Join(',', s.Shipyard.SupportedVesselIds),
                s.Shipyard.RequiredRank)).Distinct().Count());

    [Fact]
    public void Shipyards_build_only_existing_ships_of_their_own_faction()
        => Assert.All(StateVisualRegistry.All, s =>
        {
            Assert.NotEmpty(s.Shipyard.SupportedVesselIds);
            Assert.All(s.Shipyard.SupportedVesselIds, id => Assert.Equal(s.ParentFactionId, NavalVesselRegistry.Get(id).FactionId));
        });

    [Fact]
    public void Shipyard_opens_only_at_the_required_rank()
    {
        ShipyardDesignSpec shipyard = StateVisualRegistry.Get("empire_nuln").Shipyard;

        Assert.False(shipyard.IsOpenTo(shipyard.RequiredRank - 1));
        Assert.True(shipyard.IsOpenTo(shipyard.RequiredRank));
        Assert.True(shipyard.IsOpenTo(CareerRank.Marshal));
    }

    [Fact]
    public void Colors_are_valid_and_muted()
        => Assert.All(StateVisualRegistry.All, s => Assert.All(
            new[] { s.PrimaryHex, s.SecondaryHex, s.MetalAccentHex, s.WoodToneHex }, hex =>
            {
                Assert.Matches("^#[0-9A-F]{6}$", hex);
                int[] rgb = [.. new[] { 1, 3, 5 }.Select(i => Convert.ToInt32(hex.Substring(i, 2), 16))];
                Assert.True(rgb.Max() - rgb.Min() <= 110, $"{s.StateId}: {hex} is too saturated for the game's palette");
            }));

    [Fact]
    public void Every_province_owner_has_a_visual_profile()
        => Assert.All(new OldWorldProvinceRegistry(1).Provinces, p => Assert.True(StateVisualRegistry.TryGet(p.OwnerFactionId, out _), p.OwnerFactionId));

    [Theory]
    [InlineData("""[{"id": "a", "typo": 1}]""")]
    [InlineData("""[{"id": "a"}]""")]
    [InlineData("""[{"id": "a", "nameKey": "k", "archetype": "Pirate", "homeStateId": "s", "requiredRank": "Baron"}]""")]
    public void Mistyped_data_table_is_rejected(string json)
        => Assert.Throws<JsonException>(() => GameData.Parse<CompanionDefinition>(new MemoryStream(Encoding.UTF8.GetBytes(json))));
}
