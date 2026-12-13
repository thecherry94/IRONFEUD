using System;
using System.Numerics;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Logic.Mech.Weapons;
using Xunit;
using Xunit.Abstractions;

namespace IronFeud.Tests;

/// <summary>
/// A mech that is out goes over the way it was hit and running, and lies there (docs/packages/03-deaths-and-debris.md).
/// Before: it slumped on the spot with a random lean, whatever killed it.
/// </summary>
public class WreckFallTests
{
    private const float H = 1f / 120f;
    private readonly ITestOutputHelper _o;
    public WreckFallTests(ITestOutputHelper o) => _o = o;

    private static MechSim Mech(MechModel model, float throttle = 0f, float seconds = 0f)
    {
        var sim = new MechSim(MechChassis.Design(model), 1);
        sim.Locomotion.Reset(Vector3.Zero, 0f);
        for (int i = 0; i < seconds * 120; i++) sim.Step(new MechInput { Throttle = throttle }, H);
        return sim;
    }

    private static void Kill(MechSim sim, MechSection section, Vector3 travel, WeaponSpec spec)
    {
        for (int i = 0; i < 200 && !sim.IsOut; i++) sim.ApplyHit(section, spec.Damage, travel, spec);
        Assert.True(sim.IsOut);
    }

    /// <summary>Steps until the wreck lies still; returns the seconds it took.</summary>
    private static float Settle(MechSim sim)
    {
        float t = 0f;
        for (; t < 8f && !(sim.Locomotion.FallDown || !sim.Locomotion.Falling && t > 3f); t += H) sim.Step(default, H);
        for (int i = 0; i < 120; i++) sim.Step(default, H);
        return t;
    }

    [Theory]
    [InlineData(1f, 0f)]
    [InlineData(-1f, 0f)]
    [InlineData(0f, 1f)]
    [InlineData(0.7f, -0.7f)]
    public void AStandingMech_IsThrownOverAlongTheKillingShot(float x, float z)
    {
        var sim = Mech(MechModel.Bascinet);
        Vector3 stood = sim.Pose.TorsoWorldPosition, travel = Vector3.Normalize(new Vector3(x, 0f, z));
        Kill(sim, MechSection.Torso, travel, WeaponSpec.HeavyCannon);
        float took = Settle(sim);
        Vector3 moved = sim.Pose.TorsoWorldPosition - stood;
        Assert.True(sim.Locomotion.FallDown, "it lies");
        Assert.InRange(took, 0.8f, 3.5f);
        Assert.True(Vector3.Dot(new Vector3(moved.X, 0f, moved.Z), travel) > 0.6f * sim.Chassis.HipHeight, $"torso moved {moved} along {travel}");
        Assert.True(sim.Pose.TorsoWorldPosition.Y < 0.5f * stood.Y, $"torso at {sim.Pose.TorsoWorldPosition.Y:0.0} m, stood at {stood.Y:0.0}");
        Assert.True(sim.Pose.TorsoWorldPosition.Y > 0.3f * sim.Chassis.TorsoHitRadius, "not sunk into the ground");
    }

    [Fact]
    public void ARunningMech_FallsTheWayItRan_AndSlidesOn()
    {
        var sim = Mech(MechModel.Sicklefoot, throttle: 1f, seconds: 6f);
        Vector3 at = sim.Locomotion.Body.Position;
        Kill(sim, MechSection.Torso, new Vector3(1f, 0f, 0f), WeaponSpec.SmallLaser); // a light touch from the side
        Settle(sim);
        Assert.InRange(MathF.Abs(MathUtil.WrapAngle(sim.Locomotion.FallHeading - 0f)), 0f, 0.5f); // it ran along heading 0 (-z)
        Assert.True(at.Z - sim.Locomotion.Body.Position.Z > 3f, $"slid {at.Z - sim.Locomotion.Body.Position.Z:0.0} m");
        Assert.Equal(0f, sim.Locomotion.Body.V);
    }

    [Fact]
    public void APilotKill_PowersDownAndFallsForward_LeglessDropsWhereItStands()
    {
        var shot = Mech(MechModel.Harrow);
        Kill(shot, MechSection.Cockpit, new Vector3(1f, 0f, 0f), WeaponSpec.Laser);
        Assert.Equal(MechStatus.PilotKilled, shot.Damage.Status);
        Settle(shot);
        Assert.InRange(MathF.Abs(MathUtil.WrapAngle(shot.Locomotion.FallHeading)), 0f, 0.3f);
        Assert.True(shot.Locomotion.FallDown);
        for (int i = 0; i < 6 * 120; i++) shot.Step(default, H); // long after: the slump has finished
        Assert.True(WreckShape.Clearance(shot.Pose, null) > -0.15f, $"face down, {-WreckShape.Clearance(shot.Pose, null):0.00} m in the ground");

        var legless = Mech(MechModel.Harrow);
        for (int i = 0; i < 400 && !legless.IsOut; i++)
        {
            legless.ApplyHit(MechSection.LegLeft, 20f, Vector3.UnitX, WeaponSpec.HeavyCannon);
            legless.ApplyHit(MechSection.LegRight, 20f, Vector3.UnitX, WeaponSpec.HeavyCannon);
        }
        Assert.True(legless.Damage.Legless);
        Settle(legless);
        Assert.False(legless.Locomotion.Falling);
        Assert.InRange(MathUtil.PlanarDistance(legless.Pose.TorsoWorldPosition, Vector3.Zero), 0f, 2f * legless.Chassis.Scale + 1f);
    }

    /// <summary>A light goes down fast, an assault slowly; none takes longer than a few seconds; the hull strikes the ground once.</summary>
    [Fact]
    public void HeavierMechsFallSlower_AndTheHullStrikesTheGround()
    {
        float last = 0f;
        foreach (var model in new[] { MechModel.Sicklefoot, MechModel.Bascinet, MechModel.Harrow, MechModel.Barbican })
        {
            var sim = Mech(model);
            Kill(sim, MechSection.Torso, new Vector3(0f, 0f, 1f), WeaponSpec.Cannon);
            float t = 0f, impact = 0f;
            for (; t < 8f && !sim.Locomotion.FallDown; t += H)
            {
                sim.Step(default, H);
                impact = MathF.Max(impact, sim.Locomotion.WreckImpact);
            }
            _o.WriteLine($"{model}: down after {t:0.00} s, struck the ground at {impact:0.0} m/s, lies at tilt {sim.Locomotion.FallTilt:0.00}");
            Assert.InRange(t, 0.6f, 4f);
            Assert.True(impact > 1f);
            Assert.True(t > last - 0.25f, $"{model} fell in {t:0.00} s, the lighter one before it in {last:0.00} s");
            last = t;
        }
    }

    /// <summary>The lying wreck is still a body: its hit volumes are where it lies, its limbs are finite and near it.</summary>
    [Fact]
    public void TheWrecksVolumesAndLimbs_AreWhereItLies()
    {
        foreach (var model in Enum.GetValues<MechModel>())
        {
            var sim = Mech(model, throttle: 0.6f, seconds: 3f);
            Kill(sim, MechSection.Torso, Vector3.Normalize(new Vector3(1f, 0f, -0.4f)), WeaponSpec.HeavyCannon);
            Settle(sim);
            Vector3 hull = sim.Pose.TorsoWorldPosition;
            float reach = 2.2f * sim.Chassis.HipHeight;
            foreach (var v in sim.Pose.HitVolumes)
            {
                Assert.False(float.IsNaN(v.Center.X + v.Center.Y + v.Center.Z));
                Assert.InRange(Vector3.Distance(v.Center, hull), 0f, reach);
            }
            foreach (var leg in sim.Pose.Legs)
            {
                Assert.False(float.IsNaN(leg.KneeWorld.Y + leg.AnkleWorld.Y));
                Assert.InRange(Vector3.Distance(leg.AnkleWorld, hull), 0f, reach);
                Assert.True(leg.AnkleWorld.Y > -1.5f * sim.Chassis.Scale, $"{model}: a foot {leg.AnkleWorld.Y:0.0} m under the ground");
            }
            // Nothing above the legs is in the ground (measured 2026-12-13: a medium killed by a cockpit hit fell on
            // its face and sank, because only the torso was tested and the torso sagged on after landing).
            Assert.True(WreckShape.Clearance(sim.Pose, null) > -0.15f, $"{model}: {-WreckShape.Clearance(sim.Pose, null):0.00} m in the ground");
            // Arms hang down, not up in the air.
            for (int i = 0; i < 2; i++) Assert.True(sim.Pose.ElbowWorldPositions[i].Y < hull.Y + 1.2f * sim.Chassis.Scale + 0.5f * sim.Chassis.HipHeight, $"{model}: elbow at {sim.Pose.ElbowWorldPositions[i].Y:0.0}, hull at {hull.Y:0.0}");
        }
    }
}

public class WreckBlockingTests
{
    private const float H = 1f / 120f;

    /// <summary>Walks <paramref name="walker"/> straight at a wreck of <paramref name="wreck"/> lying across its path; returns how far it got sideways and forward.</summary>
    private static (float Forward, float Sideways, IronFeud.Logic.Battle.BattleUnit Wreck) WalkAt(MechModel walker, MechModel wreck)
    {
        var b = new IronFeud.Logic.Battle.BattleSim(IronFeud.Logic.Battle.ArenaMap.Open(1, hills: false)) { TrackOutcome = false };
        var w = b.AddUnit("W", 0, MechChassis.Design(walker), Vector3.Zero, 0f);
        var dead = b.AddUnit("D", 1, MechChassis.Design(wreck), new Vector3(1.5f, 0f, -70f), MathF.PI);
        while (!dead.IsOut) dead.Sim.ApplyHit(MechSection.Torso, 40f, new Vector3(1f, 0f, 0f), WeaponSpec.HeavyCannon);
        for (int i = 0; i < 4 * 120; i++) b.Step(H);
        Assert.True(dead.Sim.Locomotion.FallDown);
        Vector3 lay = dead.Footprint;
        for (int i = 0; i < 12 * 120; i++)
        {
            w.Input = new MechInput { Throttle = 1f };
            b.Step(H);
        }
        Assert.InRange(Vector3.Distance(dead.Footprint, lay), 0f, 0.01f); // wrecks are not shoved about
        return (-w.Position.Z, MathF.Abs(w.Position.X), dead);
    }

    [Fact]
    public void AWreckLiesWhereItFell_NotWhereItStood()
    {
        var (_, _, wreck) = WalkAt(MechModel.Bascinet, MechModel.Bascinet);
        Assert.True(wreck.Footprint.X - wreck.Position.X > 0.4f * wreck.Chassis.HipHeight, "thrown toward +x, it is in the way there");
    }

    [Fact]
    public void AnAssaultWalksOverALightsWreck_AMediumIsTurnedAsideByIt()
    {
        var over = WalkAt(MechModel.Barbican, MechModel.Sicklefoot);
        Assert.InRange(over.Sideways, 0f, 0.5f);
        Assert.True(over.Forward > 90f, $"the assault got {over.Forward:0} m");

        var round = WalkAt(MechModel.Bascinet, MechModel.Sicklefoot);
        Assert.True(round.Sideways > 1.5f || round.Forward < 80f, $"the medium went {round.Forward:0} m forward, {round.Sideways:0.0} m aside");
    }
}
