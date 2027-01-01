using System.Text;
using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Wilderness.Domain;
using Xunit;

namespace WarhammerOldWorld.Tests;

public sealed class WildernessTests
{
    private static readonly SettlementEngine Engine = OldWorld.World.Home.Settlements;
    private static readonly WildernessAndCorridorPopulator Wild = Engine.Wilderness;
    private static readonly SettlementCatalog Catalog = Engine.Catalog;
    private static readonly Lazy<WaysideSpot[]> Corridor = new(() => [.. Wild.Corridor]);
    private static readonly Lazy<WaysideSpot[]> Inland = new(() => [.. Wild.Inland]);

    private static double Distance(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    [Fact]
    public void Every_province_has_exactly_one_landscape()
    {
        string[] covered = [.. Catalog.Landscapes.Profiles.SelectMany(p => p.Provinces)];
        Assert.Equal(covered.Length, covered.Distinct().Count());
        Assert.Equal(OldWorld.Atlas.Provinces.Select(p => p.Id).Order(), covered.Order());
    }

    [Fact]
    public void Every_landscape_has_enough_parts_to_stay_varied()
    {
        foreach (RegionLandscapeProfile profile in Catalog.Landscapes.Profiles)
        {
            Assert.InRange(profile.Cores.Distinct().Count(), 5, 8);
            Assert.InRange(profile.Perimeters.Distinct().Count(), 2, 6);
            Assert.True(profile.Outskirts.Distinct().Count() >= 4, profile.Id);
            Assert.True(profile.Specializations.Count >= 1, profile.Id);
            Assert.True(profile.Wild.Count >= 6, profile.Id);
            Assert.Equal(6, profile.Crests.Count);
        }
    }

    [Fact]
    public void All_twelve_specializations_are_used_somewhere()
    {
        Assert.Equal(12, Catalog.Landscapes.Specializations.Count);
        HashSet<string> used = [.. Catalog.Landscapes.Profiles.SelectMany(p => p.Specializations)];
        Assert.All(Catalog.Landscapes.Specializations, s => Assert.Contains(s.Id, used));
    }

    [Fact]
    public void Every_module_post_and_poi_points_to_a_real_prefab()
    {
        IEnumerable<string> prefabs = Catalog.Landscapes.Cores.Concat(Catalog.Landscapes.Outskirts).Concat(Catalog.Landscapes.Specializations.SelectMany(s => s.Modules))
            .Concat(Catalog.Landscapes.Posts.SelectMany(p => p.Modules)).Select(m => m.Prefab)
            .Concat(Catalog.Pois.Pois.SelectMany(p => p.Extras.Select(e => e.Prefab).Append(p.Prefab)));
        Assert.All(prefabs.Distinct(), id => Assert.NotEmpty(Catalog.Prefab(id).Parts));
    }

    [Fact]
    public void There_are_more_than_twenty_kinds_of_wild_places_and_regions_use_them_all()
    {
        Assert.True(Catalog.Pois.Pois.Count >= 20);
        HashSet<string> used = [.. Catalog.Landscapes.Profiles.SelectMany(p => p.Wild.Keys)];
        Assert.Empty(Catalog.Pois.Pois.Select(p => p.Id).Except(used).Except(["crypt_ruin"]));
        Assert.Empty(used.Except(Catalog.Pois.Pois.Select(p => p.Id)));
    }

    [Theory]
    [InlineData("altdorf", "ubersreik")]
    [InlineData("altdorf", "middenheim")]
    [InlineData("altdorf", "talabheim")]
    [InlineData("grunburg", "nuln")]
    [InlineData("carroburg", "marienburg")]
    [InlineData("carcassonne", "karak_izor")]
    [InlineData("bechafen", "kislev")]
    [InlineData("mousillon", "bordeleaux")]
    public void A_23k_corridor_has_four_villages_and_a_dozen_stops(string from, string to)
    {
        VectorRoadSpline road = Engine.Roads.Roads.Single(r => r.From == from && r.To == to);
        Assert.InRange(road.Length, 19000, 27000);
        WaysideSpot[] own = [.. Corridor.Value.Where(s => s.Id.StartsWith($"{from}~{to}~", StringComparison.Ordinal))];
        Assert.True(own.Count(s => s.Kind == SiteKind.Wayside) >= 4);
        Assert.True(own.Count(s => s.Kind == SiteKind.Post) >= 12);
        Assert.True(own.Count(s => s.Post?.Id == s.Region.Inn) >= 3);
    }

    [Fact]
    public void Long_legs_are_never_empty_even_in_the_mountains()
    {
        foreach (VectorRoadSpline road in Engine.Roads.Roads.Where(r => r.IsHighway && r.Length > 19000))
        {
            int stops = Corridor.Value.Count(s => s.Id.StartsWith($"{road.From}~{road.To}~", StringComparison.Ordinal));
            Assert.True(stops >= 7, $"{road.From}-{road.To}: {stops}");
        }
    }

    [Fact]
    public void Villages_far_from_roads_exist_too()
    {
        Assert.True(Inland.Value.Length > 400);
        Assert.All(Inland.Value, s => Assert.DoesNotContain(Engine.Sites, c => Distance(c.X, c.Z, s.X, s.Z) < 1500));
    }

    [Fact]
    public void Bretonnia_is_dense_with_small_castles()
    {
        WaysideSpot[] land = [.. Corridor.Value.Concat(Inland.Value).Where(s => s.Region.Id == "bretonnia" && s.Genome is not null)];
        Assert.True(land.Count(s => s.Genome!.Core is "motte_keep" or "round_keep" or "square_donjon" or "shell_keep") >= 40);
    }

    [Fact]
    public void Neighbours_never_share_the_same_look()
    {
        WaysideSpot[] settled = [.. Corridor.Value.Concat(Inland.Value).Where(s => s.Genome is not null)];
        foreach (WaysideSpot spot in settled)
        {
            WaysideSpot[] near = [.. settled.Where(o => o != spot && Distance(o.X, o.Z, spot.X, spot.Z) < 12000)];
            Assert.DoesNotContain(near, o => o.Genome!.Signature == spot.Genome!.Signature);
        }
    }

    [Fact]
    public void Consecutive_villages_of_one_road_have_different_cores()
    {
        foreach (IGrouping<string, WaysideSpot> road in Corridor.Value.Where(s => s.Genome is not null).GroupBy(s => s.Id[..s.Id.LastIndexOf('~')]))
        {
            WaysideSpot[] row = [.. road.OrderBy(s => s.Seed.Column)];
            for (int i = 1; i < row.Length; i++)
            {
                if (row[i].Region == row[i - 1].Region && row[i].Seed.Column == row[i - 1].Seed.Column + 1) Assert.NotEqual(row[i - 1].Genome!.Core, row[i].Genome!.Core);
            }
        }
    }

    [Fact]
    public void Every_condition_and_perimeter_occurs_in_the_world()
    {
        SiteGenome[] genomes = [.. Corridor.Value.Concat(Inland.Value).Select(s => s.Genome).OfType<SiteGenome>()];
        Assert.Equal(Enum.GetValues<SiteConditionState>(), genomes.Select(g => g.Condition).Distinct().Order());
        Assert.Equal(Enum.GetValues<PerimeterKind>(), genomes.Select(g => g.Perimeter).Distinct().Order());
        Assert.Equal(Enum.GetValues<SiteTerrain>(), genomes.Select(g => g.Seed.Terrain).Distinct().Order());
    }

    [Fact]
    public void No_wayside_place_stands_in_water_or_on_a_city()
    {
        foreach (WaysideSpot spot in Corridor.Value.Concat(Inland.Value))
        {
            Assert.True(Engine.Terrain.HeightAt(spot.X, spot.Z) > 0, spot.Id);
            Assert.DoesNotContain(Engine.Sites, c => Distance(c.X, c.Z, spot.X, spot.Z) < c.Plan.Radius + spot.Radius);
        }
    }

    [Fact]
    public void Stops_do_not_overlap_each_other()
    {
        WaysideSpot[] all = Corridor.Value;
        for (int i = 0; i < all.Length; i++)
        {
            for (int j = i + 1; j < all.Length; j++)
            {
                if (Math.Abs(all[i].X - all[j].X) > 200) continue;
                Assert.True(Distance(all[i].X, all[i].Z, all[j].X, all[j].Z) > all[i].Radius + all[j].Radius, $"{all[i].Id} {all[j].Id}");
            }
        }
    }

    [Fact]
    public void Roadside_places_touch_their_road_but_do_not_stand_on_it()
    {
        foreach (WaysideSpot spot in Corridor.Value)
        {
            Assert.Null(Engine.Roads.Nearest(spot.X, spot.Z) is { Distance: < 10 } hit ? hit.Road.From : null);
            double reach = spot.Radius + 24;
            (double x, double z) = (spot.X + Math.Cos(spot.Seed.Facing) * reach * 0.9, spot.Z + Math.Sin(spot.Seed.Facing) * reach * 0.9);
            Assert.True(Engine.Roads.Nearest(x, z) is { Distance: < 20 }, spot.Id);
        }
    }

    [Fact]
    public void Wild_places_are_dense_and_keep_to_their_cell()
    {
        int land = 0, found = 0;
        for (int cx = -60; cx < 20; cx += 2)
        {
            for (int cz = -60; cz < 20; cz += 2)
            {
                if (Engine.Terrain.HeightAt((cx + 0.5) * 850, (cz + 0.5) * 850) < 3) continue;
                land++;
                if (Wild.WildAt(cx, cz) is not { } place) continue;
                found++;
                double reach = place.Ground.Reach;
                Assert.True(place.X - reach >= cx * 850 && place.X + reach <= (cx + 1) * 850 && place.Z - reach >= cz * 850 && place.Z + reach <= (cz + 1) * 850);
            }
        }

        Assert.True(found > land * 0.75, $"{found} of {land}");
    }

    [Fact]
    public void The_same_place_comes_back_after_it_was_forgotten()
    {
        WaysideSpot first = Enumerable.Range(-50, 30).Select(i => Wild.WildAt(i, -20)).OfType<WaysideSpot>().First();
        string[] id = first.Id.Split('~');
        // Кеш має 4096 комірок: цей обхід витісняє кожну з них.
        for (int x = 0; x < 100; x++) for (int z = 0; z < 100; z++) Wild.WildAt(x - 120, z - 120);
        WaysideSpot again = Wild.WildAt(int.Parse(id[1]), int.Parse(id[2]))!;
        Assert.Equal((first.Id, first.X, first.Z, first.Poi!.Id, first.Name), (again.Id, again.X, again.Z, again.Poi!.Id, again.Name));
    }

    [Fact]
    public void Two_engines_sow_the_same_world()
    {
        var other = new WildernessAndCorridorPopulator(OldWorld.Natural.WithSettlements([.. Engine.Sites.Select(s => s.Ground)]), Engine.Sites, Engine.Roads, Catalog.Landscapes, Catalog.Pois);
        Assert.Equal(Corridor.Value.Take(60).Select(s => (s.Id, s.X, s.Z, s.Name)), other.Corridor.Take(60).Select(s => (s.Id, s.X, s.Z, s.Name)));
    }

    [Fact]
    public void Chunks_of_a_village_add_up_to_the_whole_village()
    {
        WaysideSpot spot = Corridor.Value.First(s => s.Kind == SiteKind.Wayside);
        SettlementSite site = Engine.SiteOf(spot);
        BlockCanvas whole = Engine.Blueprint(site).Canvas;
        int seen = 0;
        Engine.Cities.Stamp(site, -32, -32, 64, (x, y, z, code) =>
        {
            seen++;
            Assert.Equal(whole.CodeAt(x, y, z), code);
        });
        Assert.True(seen > 500);
    }

    [Fact]
    public void A_chunk_inside_a_village_is_stamped_and_an_empty_one_is_not()
    {
        ChunkBlueprintStamper stamper = OldWorld.World.Home.Stamper;
        WaysideSpot spot = Corridor.Value.First(s => s.Kind == SiteKind.Wayside);
        Assert.True(stamper.Touches(spot.X >> 5, spot.Z >> 5));
        Assert.False(stamper.Touches(-5600, 2900));
    }

    [Fact]
    public void Ground_under_a_village_is_level_enough_to_build()
    {
        foreach (WaysideSpot spot in Corridor.Value.Where(s => s.Genome is { Seed.Terrain: SiteTerrain.Plain }).Take(25))
        {
            double[] heights = [.. Enumerable.Range(0, 12).Select(i => Engine.Terrain.HeightAt(spot.X + 30 * Math.Cos(i * Math.PI / 6), spot.Z + 30 * Math.Sin(i * Math.PI / 6)))];
            Assert.True(heights.Max() - heights.Min() < 6, spot.Id);
        }
    }

    [Fact]
    public void Inns_have_a_station_a_board_and_a_stable()
    {
        foreach (WaysideSpot spot in Corridor.Value.Where(s => s.Post?.Id == "coaching_inn").Take(5))
        {
            string[] anchors = [.. Engine.Plan(Engine.SiteOf(spot)).Anchors.Select(a => a.Type)];
            Assert.Contains("StagecoachStationAnchor", anchors);
            Assert.Contains("ContractBoard", anchors);
            Assert.Contains(spot.Post!.Modules, m => m.Prefab == "stables");
            Assert.Contains(spot.Post.Modules, m => m.Prefab == "stall");
        }
    }

    [Fact]
    public void A_hidden_cult_has_an_altar_below_the_square()
    {
        WaysideSpot spot = Corridor.Value.Concat(Inland.Value).First(s => s.Genome?.Condition == SiteConditionState.HiddenCult);
        SettlementAnchor altar = Assert.Single(Engine.Plan(Engine.SiteOf(spot)).Anchors, a => a.Type == "HiddenCultAnchor");
        Assert.True(altar.Y < spot.Ground.BaseHeight - 5);
    }

    [Fact]
    public void Specializations_leave_their_anchor_in_the_village()
    {
        foreach (SiteSpecialization trade in Catalog.Landscapes.Specializations)
        {
            // Колодязь до підземелля сам ставить якір входу.
            IEnumerable<string?> anchors = trade.Modules.SelectMany(m => Catalog.Prefab(m.Prefab).Parts)
                .Select(p => p.Kind == PartKind.Shaft ? "UnderwayEntranceAnchor" : p.Kind == PartKind.Anchor ? p.Id : null);
            Assert.Contains(trade.Anchor, anchors);
        }
    }

    [Fact]
    public void Sowing_a_village_is_fast_and_memory_stays_bounded()
    {
        WaysideSpot[] some = [.. Corridor.Value.Take(300)];
        long before = GC.GetTotalMemory(true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (WaysideSpot spot in some) Engine.SiteOf(spot);
        Assert.True(clock.ElapsedMilliseconds < 2000, $"{clock.ElapsedMilliseconds} ms");
        Assert.True(GC.GetTotalMemory(true) - before < 40_000_000);
        for (int i = 0; i < 20000; i++) Wild.WildAt(i % 200 - 150, i / 200 - 90);
        Assert.True(GC.GetTotalMemory(true) - before < 60_000_000);
    }

    [Fact]
    public void Names_are_built_from_keys_and_resolve_with_their_arguments()
    {
        WaysideSpot inn = Corridor.Value.First(s => s.Post?.Id == "coaching_inn");
        Assert.Equal(3, PlaceName.Keys(inn.Name).Length);
        Assert.Equal("t(a,b)", PlaceName.Resolve("t|a|b", (key, args) => args.Length == 0 ? key : $"{key}({string.Join(',', args)})"));
        Assert.Equal("plain", PlaceName.Resolve("plain", (key, _) => key));
    }

    [Fact]
    public void A_place_is_found_by_its_code()
    {
        WaysideSpot wild = Enumerable.Range(-50, 30).Select(i => Wild.WildAt(i, -22)).OfType<WaysideSpot>().First();
        Assert.Equal(wild.Id, Engine.Find(wild.Id)!.Id);
        Assert.Equal(Inland.Value[0].Id, Engine.Find(Inland.Value[0].Id)!.Id);
        Assert.Equal(Corridor.Value[0].Id, Engine.Find(Corridor.Value[0].Id)!.Id);
        Assert.Null(Engine.Find("nowhere~at~all"));
    }

    [Fact]
    public void Broken_landscape_data_is_refused()
        => Assert.ThrowsAny<Exception>(() => GameData.ParseObject<WildernessPois>(Encoding.UTF8.GetBytes("""{"version":1,"pois":[{"id":"x"}]}""")));

    [Fact]
    public void Special_sites_have_plans_places_and_boss_anchors()
    {
        Assert.True(Catalog.SpecialSites.Count >= 12);
        foreach (SpecialWorldSite special in Catalog.SpecialSites)
        {
            SettlementSite site = Engine.Find(special.Id)!;
            Assert.Equal(SiteKind.Special, site.Kind);
            Assert.InRange(special.Danger, 1, 5);
            Assert.NotEmpty(Engine.Plan(site).Anchors);
            Assert.NotEmpty(site.Plan.UniqueLandmarks);
            Assert.DoesNotContain(Engine.Sites, o => o != site && Distance(o.X, o.Z, site.X, site.Z) < o.Plan.Radius + site.Plan.Radius);
        }
    }

    [Theory]
    [InlineData("mordheim", "WarpstoneMeteoriteAnchor")]
    [InlineData("drachenfels", "DrachenfelsThroneAnchor")]
    [InlineData("blood_keep", "ArenaBellAnchor")]
    [InlineData("black_fire_pass", "SulphurVeinAnchor")]
    [InlineData("mount_gunbad", "BrightstoneAnchor")]
    [InlineData("mount_gunbad", "GromrilVeinAnchor")]
    [InlineData("bugmans_brewery", "RuneVatsAnchor")]
    [InlineData("hel_fenn", "BattlefieldAnchor")]
    [InlineData("ladys_lake", "GrailAltarAnchor")]
    [InlineData("ursuns_altar", "UrsunShrineAnchor")]
    [InlineData("black_pit", "ArachnarokAnchor")]
    [InlineData("galleon_reefs", "SeaRuinAnchor")]
    [InlineData("ogham_megaliths", "OghamStoneAnchor")]
    [InlineData("dark_citadel", "BelakorThroneAnchor")]
    [InlineData("drychas_grove", "DrychaAnchor")]
    public void A_special_site_carries_its_own_anchor(string id, string anchor)
        => Assert.Contains(Engine.Plan(Engine.Find(id)!).Anchors, a => a.Type == anchor);

    [Fact]
    public void Relief_of_special_sites_matches_their_legend()
    {
        double At(string id, double x, double z) => Engine.Terrain.HeightAt(Engine.Find(id)!.X + x, Engine.Find(id)!.Z + z) - Engine.Find(id)!.Ground.BaseHeight;
        Assert.True(At("mordheim", 10, -12) < -10);
        Assert.True(At("black_pit", 0, 0) < -15);
        Assert.True(Engine.Find("drachenfels")!.Ground.BaseHeight > 60);
        Assert.True(Engine.Terrain.HeightAt(Engine.Find("galleon_reefs")!.X + 20, Engine.Find("galleon_reefs")!.Z + 2) < 0);
        Assert.True(At("dark_citadel", 0, -20) > 20);
    }

    [Fact]
    public void Colossi_of_the_pass_are_seventy_blocks_tall()
    {
        SettlementSite pass = Engine.Find("black_fire_pass")!;
        Assert.True(Engine.Blueprint(pass).Canvas.MaxY - pass.Ground.BaseHeight >= 70);
    }
}
