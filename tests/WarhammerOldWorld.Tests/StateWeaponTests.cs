using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.VisualIdentity;

namespace WarhammerOldWorld.Tests;

public class StateWeaponTests
{
    [Theory]
    [InlineData("witchhunter_silver_rapier", WarhammerDamageType.Silver)]
    [InlineData("reikland_greatsword", WarhammerDamageType.Physical)]
    [InlineData("middenland_ulric_axe", WarhammerDamageType.Physical)]
    [InlineData("sylvania_vampire_blade", WarhammerDamageType.Unholy)]
    public void Weapon_damage_types(string code, WarhammerDamageType expected)
        => Assert.Equal(expected, StateWeaponRegistry.Get(code).DamageType);

    [Fact]
    public void Weapons_belong_to_known_states()
        => Assert.All(StateWeaponRegistry.All, w => Assert.NotNull(StateVisualRegistry.Get(w.StateId)));

    [Fact]
    public void Each_weapon_has_its_own_role()
    {
        Assert.Equal("reikland_greatsword", StateWeaponRegistry.All.Where(IsImperial).MaxBy(w => w.SweepDamageShare)!.Code);
        Assert.Equal("middenland_ulric_axe", StateWeaponRegistry.All.MaxBy(w => w.StaggerBonus)!.Code);
        Assert.True(StateWeaponRegistry.Get("sylvania_vampire_blade").CorruptionPerMinute > 0);
        Assert.DoesNotContain(StateWeaponRegistry.All.Where(IsImperial), w => w.CorruptionPerMinute > 0);
        Assert.DoesNotContain(StateWeaponRegistry.All.Where(IsImperial), w => w.DamageType == WarhammerDamageType.Unholy);
    }

    private static bool IsImperial(StateWeaponSpec weapon) => weapon.StateId.StartsWith("empire_", StringComparison.Ordinal);

    [Fact]
    public void Silver_rapier_beats_undead_but_not_the_living()
    {
        WarhammerDamageType silver = StateWeaponRegistry.Get("witchhunter_silver_rapier").DamageType;

        Assert.Equal(15, DamageModifierCalculator.Compute(10, silver, CreatureTraits.Undead, 0));
        Assert.Equal(10, DamageModifierCalculator.Compute(10, silver, CreatureTraits.None, 0));
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(0.8f)]
    [InlineData(1f)]
    public void Heavy_armor_stops_steel_better_than_shot(float armor)
        => Assert.True(
            DamageModifierCalculator.Compute(10, WarhammerDamageType.Blackpowder, CreatureTraits.None, armor)
            >= DamageModifierCalculator.Compute(10, WarhammerDamageType.Physical, CreatureTraits.None, armor) + 3);

    [Fact]
    public void Axe_staggers_longer_than_other_weapons()
    {
        StaggerResult axe = StaggerCalculator.Compute(5, StateWeaponRegistry.Get("middenland_ulric_axe").StaggerBonus, false);
        StaggerResult sword = StaggerCalculator.Compute(5, StateWeaponRegistry.Get("reikland_greatsword").StaggerBonus, false);

        Assert.True(axe.Seconds > sword.Seconds);
        Assert.Equal(0, axe.ShieldDamage);
    }

    [Fact]
    public void Axe_wears_down_a_raised_shield()
    {
        float bonus = StateWeaponRegistry.Get("middenland_ulric_axe").StaggerBonus;

        Assert.True(StaggerCalculator.Compute(5, bonus, targetBlocking: true).ShieldDamage >= 10);
        Assert.Equal(StaggerResult.None, StaggerCalculator.Compute(5, 0, targetBlocking: true));
    }

    [Fact]
    public void Stagger_never_becomes_a_permanent_stun()
        => Assert.Equal(StaggerCalculator.MaxSeconds, StaggerCalculator.Compute(500, 1, false).Seconds);

    [Theory]
    [InlineData(0, 2, true)]    // прямо перед бійцем
    [InlineData(1.5, 1.5, true)]
    [InlineData(0, 4, false)]   // задалеко
    [InlineData(0, -1, false)]  // за спиною
    [InlineData(2, 0.1, false)] // збоку, поза дугою
    public void Sweep_hits_an_arc_in_front(double dx, double dz, bool expected)
        => Assert.Equal(expected, SweepArc.Contains(facingX: 0, facingZ: 1, dx, dz, radius: 3));

    [Fact]
    public void Carried_vampire_blade_corrupts_even_in_a_clean_land()
    {
        var calculator = new CorruptionCalculator(new CorruptionSettings());
        CorruptionExposure clean = new(CorruptionType.None, 0, true, 0, 600);
        float rate = StateWeaponRegistry.Get("sylvania_vampire_blade").CorruptionPerMinute;

        CorruptionState state = calculator.Advance(CorruptionState.Clean, clean.WithCarriedSource(CorruptionType.Vampiric, rate));

        Assert.Equal(CorruptionType.Vampiric, state.Type);
        Assert.InRange(state.Value, 0.1f, 5f);
    }

    [Fact]
    public void Carried_source_adds_to_a_corrupted_land_and_the_stronger_one_names_it()
    {
        CorruptionExposure chaos = new(CorruptionType.Chaos, 2, false, 0, 60);

        CorruptionExposure both = chaos.WithCarriedSource(CorruptionType.Vampiric, 0.1f);

        Assert.Equal(2.1f, both.RatePerMinute, 4);
        Assert.Equal(CorruptionType.Chaos, both.Type);
        Assert.Equal(chaos, chaos.WithCarriedSource(CorruptionType.Vampiric, 0));
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(Math.PI / 2, 1, 0)]
    [InlineData(Math.PI, 0, -1)]
    public void SweepHitsWhatTheAttackerFaces(double yaw, double dx, double dz)
    {
        (double x, double z) = SweepArc.Facing(yaw);

        Assert.True(SweepArc.Contains(x, z, dx * 2, dz * 2, 3));
        Assert.False(SweepArc.Contains(x, z, dx * -2, dz * -2, 3));
    }

    [Theory]
    [InlineData(1.0, 0.1)]
    [InlineData(5.0, 0.5)]
    [InlineData(9.5, 0.95)]
    public void FastShotHitsATargetAnywhereAlongItsPath(double targetZ, double expected)
        => Assert.Equal(expected, SegmentHit.Fraction((0, 1.6, 0), (0, 1.6, 10), (-0.3, 0, targetZ), (0.3, 2, targetZ + 0.6))!.Value, 6);

    [Theory]
    [InlineData(0.5, 5)]
    [InlineData(-0.3, 10.1)]
    [InlineData(-0.3, -1)]
    public void ShotMissesTargetsBesideOrBeyondItsPath(double targetX, double targetZ)
        => Assert.Null(SegmentHit.Fraction((0, 1.6, 0), (0, 1.6, 10), (targetX, 0, targetZ), (targetX + 0.6, 2, targetZ + 0.6)));

    [Fact]
    public void ShotFiredFromInsideAHitboxHitsImmediately()
        => Assert.Equal(0, SegmentHit.Fraction((0, 1, 0), (0, 1, 5), (-1, 0, -1), (1, 2, 1)));
}
