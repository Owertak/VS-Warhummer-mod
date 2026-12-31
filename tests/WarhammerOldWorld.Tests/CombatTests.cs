using WarhammerOldWorld.Core.Domain.Combat;

namespace WarhammerOldWorld.Tests;

public class CombatTests
{
    [Theory]
    [InlineData(WarhammerDamageType.Silver, CreatureTraits.Undead, 1.5f)]
    [InlineData(WarhammerDamageType.Silver, CreatureTraits.Undead | CreatureTraits.Vampire, 2f)]
    [InlineData(WarhammerDamageType.Fire, CreatureTraits.Troll, 1.75f)]
    [InlineData(WarhammerDamageType.Fire, CreatureTraits.Undead, 1.25f)]
    [InlineData(WarhammerDamageType.Runic, CreatureTraits.Daemon, 1.5f)]
    [InlineData(WarhammerDamageType.Unholy, CreatureTraits.Undead, 0.5f)]
    [InlineData(WarhammerDamageType.Physical, CreatureTraits.Undead, 1f)]
    [InlineData(WarhammerDamageType.Silver, CreatureTraits.None, 1f)]
    public void Damage_matrix(WarhammerDamageType type, CreatureTraits traits, float expected)
        => Assert.Equal(expected, DamageModifierCalculator.GetMultiplier(type, traits));

    [Fact]
    public void Blackpowder_pierces_most_of_the_armor()
    {
        float sword = DamageModifierCalculator.Compute(10, WarhammerDamageType.Physical, CreatureTraits.None, armor: 0.5f);
        float musket = DamageModifierCalculator.Compute(10, WarhammerDamageType.Blackpowder, CreatureTraits.None, armor: 0.5f);

        Assert.Equal(5f, sword, 4);
        Assert.Equal(8f, musket, 4);
    }

    [Theory]
    [InlineData(-3, 0, 0)]
    [InlineData(10, 5, 0)]
    [InlineData(10, -1, 10)]
    public void Damage_inputs_are_clamped(float damage, float armor, float expected)
        => Assert.Equal(expected, DamageModifierCalculator.Compute(damage, WarhammerDamageType.Physical, CreatureTraits.None, armor));

    private static CombatStaminaState Stamina() => new(new CombatStaminaSettings
    {
        Max = 100, RegenPerSecond = 20, RegenDelaySeconds = 1, DodgeCost = 25, BlockCost = 10, ParryCost = 15, DodgeInvulnerabilitySeconds = 0.35f
    });

    [Fact]
    public void Dodge_costs_stamina_and_grants_short_invulnerability()
    {
        CombatStaminaState state = Stamina();

        Assert.True(state.TryDodge());
        Assert.Equal(75, state.Current);
        Assert.True(state.IsInvulnerable);
        state.Tick(0.3f);
        Assert.True(state.IsInvulnerable);
        state.Tick(0.1f);
        Assert.False(state.IsInvulnerable);
    }

    [Fact]
    public void Dodge_cannot_be_chained_during_invulnerability()
    {
        CombatStaminaState state = Stamina();
        state.TryDodge();

        Assert.False(state.TryDodge());
        Assert.Equal(75, state.Current);
    }

    [Fact]
    public void Block_and_parry_have_their_own_costs()
    {
        CombatStaminaState state = Stamina();

        Assert.True(state.TryBlock());
        Assert.True(state.TryParry());
        Assert.Equal(75, state.Current);
        Assert.False(state.IsInvulnerable);
    }

    [Fact]
    public void Exhausted_fighter_cannot_act_and_loses_nothing()
    {
        CombatStaminaState state = Stamina();
        for (int i = 0; i < 9; i++) state.TryBlock();

        Assert.False(state.TryParry());
        Assert.Equal(10, state.Current);
        Assert.True(state.TryBlock());
        Assert.False(state.TryBlock());
        Assert.Equal(0, state.Current);
    }

    [Fact]
    public void Regeneration_waits_for_the_delay_then_clamps_at_max()
    {
        CombatStaminaState state = Stamina();
        state.TryDodge();

        state.Tick(1f);
        Assert.Equal(75, state.Current);
        state.Tick(0.5f);
        Assert.Equal(85, state.Current, 4);
        state.Tick(60f);
        Assert.Equal(100, state.Current);
    }

    [Fact]
    public void Regeneration_does_not_depend_on_tick_size()
    {
        CombatStaminaState one = Stamina(), many = Stamina();
        one.TryDodge();
        many.TryDodge();

        one.Tick(1.5f);
        for (int i = 0; i < 15; i++) many.Tick(0.1f);

        Assert.Equal(one.Current, many.Current, 3);
    }
}
