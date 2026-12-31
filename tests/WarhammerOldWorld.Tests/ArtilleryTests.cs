using WarhammerOldWorld.Artillery.Domain;

namespace WarhammerOldWorld.Tests;

public class ArtilleryTests
{
    [Fact]
    public void Every_artillery_kind_has_exactly_one_spec()
        => Assert.Equal(Enum.GetValues<ArtilleryPieceKind>().Order(), ArtilleryPieceRegistry.All.Select(p => p.Kind).Order());

    [Fact]
    public void Battering_ram_does_not_shoot()
        => Assert.All(ArtilleryPieceRegistry.All, p => Assert.Equal(p.Kind != ArtilleryPieceKind.BatteringRam, p.IsRanged));

    [Fact]
    public void Flat_ground_range_is_longest_at_45_degrees()
    {
        double at45 = BallisticArcCalculator.Range(30, 45);

        Assert.Equal(30 * 30 / BallisticArcCalculator.Gravity, at45, 6);
        Assert.True(at45 > BallisticArcCalculator.Range(30, 40));
        Assert.True(at45 > BallisticArcCalculator.Range(30, 50));
    }

    [Theory]
    [InlineData(40, 0)]
    [InlineData(60, 10)]
    [InlineData(50, -15)]
    public void Both_solved_arcs_hit_the_target(double distance, double height)
    {
        FiringSolution? solution = BallisticArcCalculator.Solve(35, distance, height);

        Assert.NotNull(solution);
        Assert.True(solution.LowAngle < solution.HighAngle);
        Assert.Equal(height, BallisticArcCalculator.HeightAt(35, solution.LowAngle, distance), 6);
        Assert.Equal(height, BallisticArcCalculator.HeightAt(35, solution.HighAngle, distance), 6);
    }

    [Fact]
    public void Target_out_of_range_has_no_solution()
        => Assert.Null(BallisticArcCalculator.Solve(10, 500, 0));

    [Fact]
    public void Mortar_uses_the_high_arc_and_cannon_the_low_one()
    {
        ArtilleryPieceSpec mortar = ArtilleryPieceRegistry.Get(ArtilleryPieceKind.Mortar);
        ArtilleryPieceSpec cannon = ArtilleryPieceRegistry.Get(ArtilleryPieceKind.Cannon);

        Assert.InRange(BallisticArcCalculator.Aim(mortar, 60, 0)!.Value, mortar.MinElevation, mortar.MaxElevation);
        Assert.True(BallisticArcCalculator.Aim(mortar, 60, 0) > 45);
        Assert.True(BallisticArcCalculator.Aim(cannon, 60, 0) < 45);
    }

    [Fact]
    public void Piece_cannot_aim_outside_its_elevation_limits()
    {
        ArtilleryPieceSpec mortar = ArtilleryPieceRegistry.Get(ArtilleryPieceKind.Mortar);

        // Впритул мортирі потрібен кут, крутіший за дозволений.
        Assert.Null(BallisticArcCalculator.Aim(mortar, 1, 0));
        Assert.Null(BallisticArcCalculator.Aim(ArtilleryPieceRegistry.Get(ArtilleryPieceKind.BatteringRam), 5, 0));
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 90)]
    [InlineData(0, -1, 180)]
    [InlineData(-1, 0, -90)]
    public void Garrison_gun_rolls_out_facing_the_way_it_stood(int x, int z, double degrees)
        => Assert.Equal(degrees, GunLaying.YawToward(x, z) * 180 / Math.PI, 3);
}
