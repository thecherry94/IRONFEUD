using System;
using IronFeud.Logic.Mech;
using Xunit;

namespace IronFeud.Tests;

/// <summary>
/// Measured 2026-12-13 ("aiming is still erratic"): running over the raid map, the aim ray's reach jumped between a
/// crest at ~50 m and the horizon several times in a few seconds, and the guns' twist target moved at 50-70 °/s
/// after it (none of that on flat ground).
/// </summary>
public class ConvergenceTests
{
    private const float H = 1f / 120f;

    [Fact]
    public void ItClosesInFast_AndLetsGoSlowly()
    {
        var c = new ConvergenceTracker();
        for (int i = 0; i < 60; i++) c.Step(60f, 0f, H);   // half a second onto something near
        Assert.InRange(c.Distance, 60f, 63f);
        for (int i = 0; i < 12; i++) c.Step(800f, 0f, H);  // a tenth of a second of sky over a crest
        Assert.InRange(c.Distance, 60f, 85f);
        for (int i = 0; i < 4 * 120; i++) c.Step(800f, 0f, H);
        Assert.InRange(c.Distance, 760f, 800f);            // looking far for good, it gets there
    }

    [Fact]
    public void AnEnemyBesideTheRay_HoldsTheGunsAtItsRange()
    {
        var c = new ConvergenceTracker();
        for (int i = 0; i < 120; i++) c.Step(220f, 220f, H);   // on the target
        for (int i = 0; i < 240; i++) c.Step(700f, 220f, H);   // slid off it onto the ground far behind
        Assert.InRange(c.Distance, 215f, 225f);
        for (int i = 0; i < 120; i++) c.Step(90f, 220f, H);    // a crest in front of it: the ray stops there
        Assert.InRange(c.Distance, 88f, 95f);
    }

    [Fact]
    public void HoldingNeedsTheRayNearTheTarget()
    {
        Assert.True(ConvergenceTracker.Holds(0.02f, 300f, 1.5f));   // a light at 300 m, 6 m off the ray
        Assert.False(ConvergenceTracker.Holds(0.06f, 300f, 1.5f));  // 18 m off
        Assert.True(ConvergenceTracker.Holds(0.09f, 40f, 2.4f));    // close up, two radii
    }
}
