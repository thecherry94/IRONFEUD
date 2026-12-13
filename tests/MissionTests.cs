using System;
using System.Linq;
using System.Numerics;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Weapons;
using Xunit;

namespace IronFeud.Tests;

public class MissionTests
{
    private const float H = 1f / 120f;

    private static BattleSim Flat() => new(ArenaMap.Open(1, hills: false), 3) { TrackOutcome = false };

    private static void Run(BattleSim b, float seconds)
    {
        for (int i = 0; i < seconds * 120; i++) b.Step(H);
    }

    [Fact]
    public void AStructure_TakesTheOtherSidesShots_AndStopsItsOwn()
    {
        var b = Flat();
        var s = b.AddStructure("Depot", 1, 0f, -80f, 16f, 16f, 14f, 100f);
        var foe = b.AddUnit("Foe", 0, MechChassis.Medium(), Vector3.Zero, 0f);
        var own = b.AddUnit("Own", 1, MechChassis.Medium(), new Vector3(0f, 0f, -160f), MathF.PI);

        Assert.True(b.Raycast(new Vector3(0f, 6f, 0f), -Vector3.UnitZ, 300f, foe, out var hit));
        Assert.Same(s, hit.Structure);
        Assert.Equal(72f, hit.Distance, 1);

        b.DamageStructure(s, 30f, hit.Point, own);
        Assert.Equal(100f, s.Hp);
        b.DamageStructure(s, 30f, hit.Point, foe);
        Assert.Equal(70f, s.Hp);
        b.DamageStructure(s, 500f, hit.Point, foe);
        Assert.True(s.Destroyed);
        Assert.False(b.Raycast(new Vector3(0f, 6f, 0f), -Vector3.UnitZ, 100f, foe, out _)); // rubble stops no shots
    }

    [Fact]
    public void APilotSentToRazeAStructure_WalksThereAndShootsItDown()
    {
        var b = Flat();
        var s = b.AddStructure("Depot", 1, 0f, -500f, 16f, 16f, 14f, 150f);
        var u = b.AddUnit("Raider", 0, MechChassis.Medium(), Vector3.Zero, 0f, Personality.Balanced);
        u.Ai!.Give(PilotOrder.Raze(s));
        for (int i = 0; i < 120 * 120 && !s.Destroyed; i++) b.Step(H);
        Assert.True(s.Destroyed, $"structure at {s.Hp:0} after {b.Time:0} s, raider {MathUtil.PlanarDistance(u.Position, s.Center):0} m off");
        Run(b, 1f);
        Assert.Equal(OrderKind.Free, u.Ai.Order.Kind); // the order is done
    }

    [Fact]
    public void AFollower_KeepsItsSlotBehindAMovingLeader()
    {
        var b = Flat();
        var lead = b.AddUnit("Lead", 0, MechChassis.Medium(), Vector3.Zero, 0f);
        var wing = b.AddUnit("Wing", 0, MechChassis.Medium(), new Vector3(30f, 0f, 30f), 0f, Personality.Balanced);
        var slot = new Vector2(28f, 24f);
        wing.Ai!.Give(PilotOrder.Follow(lead, slot));
        lead.Input = new MechInput { Throttle = 0.6f };
        Run(b, 25f);
        Assert.True(lead.Position.Z < -150f, "the leader walked on");
        Vector3 want = lead.Position + MathUtil.Right(0f) * slot.X - MathUtil.Forward(0f) * slot.Y;
        Assert.InRange(MathUtil.PlanarDistance(wing.Position, want), 0f, 30f);
        Assert.InRange(MathF.Abs(wing.Sim.Locomotion.Body.V - lead.Sim.Locomotion.Body.V), 0f, 4f);
    }

    [Theory]
    [InlineData(ChassisClass.Light)]
    [InlineData(ChassisClass.Assault)]
    public void APilotHoldingAPosition_StaysWithinItsDodgeRadius_UnderFire(ChassisClass cls)
    {
        var b = Flat();
        var hold = b.AddUnit("Hold", 0, MechChassis.Create(cls, cls == ChassisClass.Light ? MechModel.Sicklefoot : MechModel.Barbican), Vector3.Zero, 0f, Personality.Balanced);
        // An enemy in sight but too far off to hurt much: the test is about the legs, not about surviving.
        b.AddUnit("Foe", 1, MechChassis.Medium(), new Vector3(0f, 0f, -450f), MathF.PI, Personality.Balanced).Ai!.Give(PilotOrder.Hold(new Vector3(0f, 0f, -450f)));
        hold.Ai!.Give(PilotOrder.Hold(Vector3.Zero));
        float furthest = 0f, moved = 0f;
        Vector3 last = hold.Position;
        for (int i = 0; i < 30 * 120 && !hold.IsOut; i++)
        {
            b.Step(H);
            furthest = MathF.Max(furthest, MathUtil.PlanarDistance(hold.Position, Vector3.Zero));
            moved += MathUtil.PlanarDistance(hold.Position, last);
            last = hold.Position;
        }
        // Arrival overshoot on top of the radius: a light at speed needs room to turn.
        Assert.InRange(furthest, 0f, AiPilot.DodgeRadius(cls) + (cls == ChassisClass.Light ? 45f : 10f));
        if (cls == ChassisClass.Light) Assert.True(moved > 150f, $"a light holding a position keeps moving (moved {moved:0} m)");
    }

    [Fact]
    public void AnAttackOrder_PutsThePilotOnThatTarget_AndEndsWhenItIsDown()
    {
        var b = Flat();
        var lead = b.AddUnit("Lead", 0, MechChassis.Medium(), new Vector3(0f, 0f, 300f), 0f); // out of the fight
        var wing = b.AddUnit("Wing", 0, MechChassis.Heavy(MechModel.Harrow), new Vector3(30f, 0f, 20f), 0f, Personality.Balanced);
        var near = b.AddUnit("Near", 1, MechChassis.Medium(), new Vector3(-60f, 0f, -150f), MathF.PI, Personality.Balanced);
        var far = b.AddUnit("Far", 1, MechChassis.Medium(), new Vector3(80f, 0f, -260f), MathF.PI, Personality.Balanced);
        near.Ai!.Give(PilotOrder.Hold(near.Position));
        far.Ai!.Give(PilotOrder.Hold(far.Position));
        var before = PilotOrder.Follow(lead, new Vector2(28f, 24f));
        wing.Ai!.Give(PilotOrder.Attack(far, before));
        Run(b, 3f);
        Assert.Same(far, wing.Ai.Target);
        // Out by whatever means: the order ends and the pilot is back under the one before.
        while (!far.IsOut) far.Sim.ApplyHit(IronFeud.Logic.Mech.Damage.MechSection.Torso, 50f);
        Run(b, 1f);
        Assert.Same(before, wing.Ai.Order);
    }

    [Fact]
    public void TheRaid_IsWonWhenBothObjectivesFall_AndLostWhenTheLeaderIsOut()
    {
        var won = new RaidMission(1);
        won.Step(H);
        Assert.Equal(MissionState.Running, won.State);
        foreach (var t in won.Targets) won.Battle.DamageStructure(t, 1e4f, t.Center, won.Leader);
        won.Step(H);
        Assert.Equal(MissionState.Won, won.State);

        var lost = new RaidMission(1);
        while (!lost.Leader.IsOut) lost.Leader.Sim.ApplyHit(IronFeud.Logic.Mech.Damage.MechSection.Torso, 50f);
        lost.Step(H);
        Assert.Equal(MissionState.Lost, lost.State);
    }

    [Fact]
    public void TheReliefLance_ArrivesWhenTheClockRunsOut_AndIsAnnounced()
    {
        var m = new RaidMission(1) { TimeLimit = 2f };
        var said = new System.Collections.Generic.List<string>();
        m.Notice += (text, _) => said.Add(text);
        int before = m.Battle.Units.Count;
        for (int i = 0; i < 3 * 120; i++) m.Step(H);
        Assert.True(m.Reinforced);
        Assert.Equal(before + 4, m.Battle.Units.Count);
        Assert.Contains(said, s => s.Contains("arrived"));
        Assert.All(m.Reinforcements, r => Assert.Equal(OrderKind.Guard, r.Ai!.Order.Kind));
    }

    [Fact]
    public void TheLeadersOrders_ReachTheWing()
    {
        var m = new RaidMission(1);
        Assert.All(m.Lancemates, w => Assert.Equal(OrderKind.Follow, w.Ai!.Order.Kind));
        m.HoldHere();
        Assert.All(m.Lancemates, w => Assert.Equal(OrderKind.Hold, w.Ai!.Order.Kind));
        m.FormUp();
        var guard = m.Battle.Units.First(u => u.Team == 1);
        m.Attack(guard);
        Assert.All(m.Lancemates, w => Assert.Same(guard, w.Ai!.Order.Target));
        Assert.All(m.Lancemates, w => Assert.Equal(OrderKind.Follow, w.Ai!.Order.Then!.Kind));
        // Sent on to an objective from an attack: what they return to is still the formation, not the attack.
        m.Raze(m.OtherObjective()!);
        Assert.All(m.Lancemates, w => Assert.Equal(OrderKind.Follow, w.Ai!.Order.Then!.Kind));
        Assert.Same(m.Targets[1], m.OtherObjective()); // from the start, B is the far one
        m.Release();
        Assert.All(m.Lancemates, w => Assert.Equal(OrderKind.Free, w.Ai!.Order.Kind));
    }

    [Fact]
    public void TheSameRaid_PlaysTheSameWay()
    {
        string Play()
        {
            var m = new RaidMission(3, leaderAi: Personality.Balanced);
            for (int i = 0; i < 40 * 120; i++) m.Step(H);
            return string.Join(";", m.Battle.Units.Select(u => $"{u.Position.X:0.00},{u.Position.Z:0.00},{AiPilot.HealthFactor(u):0.000}"));
        }
        Assert.Equal(Play(), Play());
    }
}
