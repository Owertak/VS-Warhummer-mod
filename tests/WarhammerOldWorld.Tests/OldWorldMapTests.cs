using WarhammerOldWorld.Core.Domain.Map;

namespace WarhammerOldWorld.Tests;

public class OldWorldMapTests
{
    private const int SurfaceY = 110;
    private readonly OldWorldProvinceRegistry map = new(worldScale: 1.0);

    [Theory]
    [InlineData(LandmarkId.Altdorf, ProvinceId.Reikland)]
    [InlineData(LandmarkId.Nuln, ProvinceId.WissenlandNuln)]
    [InlineData(LandmarkId.Middenheim, ProvinceId.Middenland)]
    [InlineData(LandmarkId.CastleDrakenhof, ProvinceId.Sylvania)]
    [InlineData(LandmarkId.KarazAKarak, ProvinceId.WorldsEdgeMountains)]
    [InlineData(LandmarkId.BlackCrag, ProvinceId.Badlands)]
    [InlineData(LandmarkId.BrassKeep, ProvinceId.ChaosWastes)]
    public void Surface_landmark_lies_in_its_canonical_province(LandmarkId landmark, ProvinceId expected)
    {
        LandmarkAnchor anchor = map.GetLandmark(landmark);

        Assert.Equal(expected, map.GetProvinceAt(anchor.X, SurfaceY, anchor.Z).Id);
        Assert.Equal(expected, anchor.Province);
    }

    [Fact]
    public void Skavenblight_lies_in_the_Under_Empire_below_ground()
    {
        LandmarkAnchor anchor = map.GetLandmark(LandmarkId.Skavenblight);

        Assert.Equal(ProvinceId.UnderEmpire, anchor.Province);
        Assert.Equal(ProvinceId.UnderEmpire, map.GetProvinceAt(anchor.X, 30, anchor.Z).Id);
    }

    [Theory]
    [InlineData(59, ProvinceId.UnderEmpire)]
    [InlineData(60, ProvinceId.Reikland)]
    public void Under_Empire_starts_strictly_below_y_60(double y, ProvinceId expected)
        => Assert.Equal(expected, map.GetProvinceAt(0, y, 0).Id);

    [Fact]
    public void World_spawn_is_in_Reikland()
        => Assert.Equal(ProvinceId.Reikland, map.GetProvinceAt(0, SurfaceY, 0).Id);

    [Fact]
    public void Far_north_is_Chaos_Wastes_because_north_is_negative_z()
        => Assert.Equal(ProvinceId.ChaosWastes, map.GetProvinceAt(0, SurfaceY, -7500).Id);

    [Fact]
    public void World_scale_moves_anchors_and_borders_together()
    {
        var half = new OldWorldProvinceRegistry(worldScale: 0.5);
        LandmarkAnchor full = map.GetLandmark(LandmarkId.CastleDrakenhof);
        LandmarkAnchor scaled = half.GetLandmark(LandmarkId.CastleDrakenhof);

        Assert.Equal(full.X * 0.5, scaled.X, 6);
        Assert.Equal(ProvinceId.Sylvania, half.GetProvinceAt(scaled.X, SurfaceY, scaled.Z).Id);
        Assert.Equal(4000, half.WorldRadius);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void Invalid_world_scale_is_rejected(double scale)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new OldWorldProvinceRegistry(scale));

    [Fact]
    public void Every_landmark_fits_inside_the_8000_block_radius()
    {
        Assert.Equal(8000, map.WorldRadius);
        Assert.All(map.Landmarks, l => Assert.True(Math.Sqrt(l.X * l.X + l.Z * l.Z) <= map.WorldRadius, l.Id.ToString()));
    }

    [Fact]
    public void Sylvania_is_reachable_on_foot_from_Altdorf()
    {
        LandmarkAnchor altdorf = map.GetLandmark(LandmarkId.Altdorf);
        LandmarkAnchor drakenhof = map.GetLandmark(LandmarkId.CastleDrakenhof);
        double distance = Math.Sqrt(Math.Pow(altdorf.X - drakenhof.X, 2) + Math.Pow(altdorf.Z - drakenhof.Z, 2));

        Assert.InRange(distance, 2500, 5000);
    }

    [Fact]
    public void Every_province_has_valid_data_and_a_landmark()
    {
        Assert.Equal(Enum.GetValues<ProvinceId>().Order(), map.Provinces.Select(p => p.Id).Order());
        Assert.All(map.Provinces, p =>
        {
            Assert.InRange(p.DangerTier, 1, 5);
            Assert.NotEmpty(p.OwnerFactionId);
            Assert.NotEmpty(p.CanonicalLandmarks);
            Assert.All(p.CanonicalLandmarks, id => Assert.Equal(p.Id, map.GetLandmark(id).Province));
        });
    }

    [Fact]
    public void Nearest_landmark_reports_distance_and_compass_direction()
    {
        LandmarkAnchor altdorf = map.GetLandmark(LandmarkId.Altdorf);

        LandmarkBearing bearing = map.FindNearestLandmark(altdorf.X - 100, altdorf.Z);

        Assert.Equal(LandmarkId.Altdorf, bearing.Landmark.Id);
        Assert.Equal(100, bearing.Distance, 6);
        Assert.Equal(CompassDirection.East, bearing.Direction);
    }

    [Theory]
    [InlineData(0, -10, CompassDirection.North)]
    [InlineData(10, -10, CompassDirection.NorthEast)]
    [InlineData(10, 0, CompassDirection.East)]
    [InlineData(10, 10, CompassDirection.SouthEast)]
    [InlineData(0, 10, CompassDirection.South)]
    [InlineData(-10, 10, CompassDirection.SouthWest)]
    [InlineData(-10, 0, CompassDirection.West)]
    [InlineData(-10, -10, CompassDirection.NorthWest)]
    [InlineData(-1, -10, CompassDirection.North)]
    [InlineData(0, 0, CompassDirection.Here)]
    public void Compass_uses_game_axes(double dx, double dz, CompassDirection expected)
        => Assert.Equal(expected, Compass.FromOffset(dx, dz));

    [Fact]
    public void Map_has_at_least_fifteen_canonical_places_each_in_its_own_province()
    {
        Assert.True(map.Landmarks.Count >= 15);
        Assert.All(map.Landmarks, l => Assert.Equal(
            l.Province, map.GetProvinceAt(l.X, l.Province == ProvinceId.UnderEmpire ? 30 : SurfaceY, l.Z).Id));
        Assert.Equal(map.Landmarks.Select(l => l.Id).Order(), map.Provinces.SelectMany(p => p.CanonicalLandmarks).Order());
    }

    [Fact]
    public void Exploration_zones_lie_in_their_provinces_and_scale_with_the_world()
    {
        var half = new OldWorldProvinceRegistry(worldScale: 0.5);

        Assert.Equal(Enum.GetValues<ExplorationZoneId>().Order(), map.Zones.Select(z => z.Id).Order());
        Assert.All(map.Zones, z =>
        {
            Assert.Equal(z.Province, map.GetProvinceAt(z.X, SurfaceY, z.Z).Id);
            Assert.Equal(z.Id, map.FindZoneAt(z.X, z.Z)?.Id);
            Assert.Equal(z.Id, half.FindZoneAt(z.X / 2, z.Z / 2)?.Id);
        });
    }

    [Fact]
    public void Point_outside_all_zones_has_no_zone() => Assert.Null(map.FindZoneAt(0, 0));
}
