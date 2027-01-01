using WarhammerOldWorld.Core.Animations.Domain;

namespace WarhammerOldWorld.Tests;

public class AnimationTests
{
    private const float Frame = 1f / 60f;

    [Theory]
    [InlineData(0, AnimationDetail.Full)]
    [InlineData(56, AnimationDetail.Full)]
    [InlineData(57, AnimationDetail.Reduced)]
    [InlineData(110, AnimationDetail.Reduced)]
    [InlineData(111, AnimationDetail.Paused)]
    public void Distance_chooses_the_detail(double distance, AnimationDetail expected)
        => Assert.Equal(expected, AnimationLod.For(distance));

    [Fact]
    public void Standing_on_the_border_does_not_flicker()
    {
        AnimationDetail detail = AnimationDetail.Full;
        foreach (double distance in new[] { 55.5, 56.5, 55.8, 57.0, 56.1, 58.0 })
        {
            detail = AnimationLod.Next(detail, distance);
            Assert.Equal(AnimationDetail.Full, detail);
        }

        detail = AnimationLod.Next(detail, 60);
        Assert.Equal(AnimationDetail.Reduced, detail);
        Assert.Equal(AnimationDetail.Reduced, AnimationLod.Next(detail, 54));
        Assert.Equal(AnimationDetail.Full, AnimationLod.Next(detail, 52));
    }

    [Theory]
    [InlineData(AnimationDetail.Full, 300, AnimationDetail.Paused)]
    [InlineData(AnimationDetail.Paused, 5, AnimationDetail.Full)]
    public void Teleport_skips_the_middle_level(AnimationDetail from, double distance, AnimationDetail expected)
        => Assert.Equal(expected, AnimationLod.Next(from, distance));

    [Fact]
    public void Near_model_moves_every_frame()
    {
        AnimationClock clock = Started(10);
        for (int i = 0; i < 10; i++) Assert.Equal(Frame, clock.Advance(Frame, 10), 5);
    }

    [Fact]
    public void Far_model_moves_rarely_but_keeps_the_same_speed()
    {
        AnimationClock clock = Started(80);
        float[] steps = [.. Enumerable.Range(0, 600).Select(_ => clock.Advance(Frame, 80))];
        Assert.InRange(steps.Count(s => s > 0), 110, 160);
        Assert.InRange(steps.Sum(), 9.9, 10.01);
    }

    [Fact]
    public void Distant_model_costs_nothing_and_does_not_jump_on_return()
    {
        AnimationClock clock = Started(200);
        Assert.All(Enumerable.Range(0, 100), _ => Assert.Equal(0, clock.Advance(Frame, 200)));
        Assert.Equal(Frame, clock.Advance(Frame, 20), 5);
    }

    [Fact]
    public void Even_a_distant_model_gets_its_first_pose()
        => Assert.True(new AnimationClock().Advance(Frame, 500) > 0);

    [Fact]
    public void Long_freeze_does_not_spin_the_model_forward()
        => Assert.InRange(Started(10).Advance(30, 10), 0.01f, 0.3f);

    [Theory]
    [InlineData(4.9, false)]
    [InlineData(5, true)]
    [InlineData(20.9, true)]
    [InlineData(21, false)]
    [InlineData(0, false)]
    public void Gate_follows_the_day(double hour, bool open)
        => Assert.Equal(open, GateCycle.ShouldBeOpen(hour, 1000, 0));

    [Fact]
    public void Guard_lets_a_traveller_in_at_night_for_a_while()
    {
        Assert.True(GateCycle.ShouldBeOpen(23, 1000, 1000 + GateCycle.GuardHours));
        Assert.False(GateCycle.ShouldBeOpen(23.6, 1000.6, 1000 + GateCycle.GuardHours));
    }

    [Fact]
    public void Gate_walks_through_all_poses()
    {
        GatePose pose = GatePose.Open;
        pose = GateCycle.Next(pose, false, 0, true);
        Assert.Equal(GatePose.Lowering, pose);
        Assert.Equal(GatePose.Lowering, GateCycle.Next(pose, false, 1, true));
        pose = GateCycle.Next(pose, false, GateCycle.MoveSeconds, true);
        Assert.Equal(GatePose.Lowered, pose);
        Assert.Equal(GatePose.Lowered, GateCycle.Next(pose, false, 999, true));
        pose = GateCycle.Next(pose, true, 0, true);
        Assert.Equal(GatePose.Raising, pose);
        Assert.Equal(GatePose.Open, GateCycle.Next(pose, true, GateCycle.MoveSeconds, true));
    }

    [Fact]
    public void Gate_never_falls_on_someone_in_the_passage()
    {
        Assert.Equal(GatePose.Open, GateCycle.Next(GatePose.Open, false, 100, clear: false));
        Assert.Equal(GatePose.Raising, GateCycle.Next(GatePose.Lowering, false, GateCycle.MoveSeconds, clear: false));
    }

    private static AnimationClock Started(double distance)
    {
        var clock = new AnimationClock();
        clock.Advance(Frame, distance);
        return clock;
    }
}
