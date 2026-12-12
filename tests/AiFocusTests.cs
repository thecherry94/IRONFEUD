using System;
using System.Linq;
using System.Numerics;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech;
using Xunit;
using Xunit.Abstractions;

namespace IronFeud.Tests;

/// <summary>
/// Pilots stay on a target, and lights stay fast. Both were measured in lance battles before they were fixed
/// (tests/BalanceDiag.cs): every class changed target 12-14 times a minute, 70 % of the time because the target was
/// out of sight for one think; lights fought below half speed 49 % of the time and came about 19 times a minute.
/// </summary>
public class AiFocusTests
{
    private readonly ITestOutputHelper _o;
    public AiFocusTests(ITestOutputHelper o) => _o = o;

    [Fact]
    public void InLanceBattles_PilotsHoldTheirTarget_AndLightsKeepTheirSpeed()
    {
        var personas = new[] { Personality.Balanced, Personality.Balanced, Personality.Balanced, Personality.Sniper };
        float alive = 0f, fighting = 0f, slow = 0f, about = 0f;
        int switches = 0, turns = 0;
        for (uint seed = 1; seed <= 6; seed++)
        {
            var b = new BattleSim(seed % 2 == 0 ? ArenaMap.NoMansLand(seed) : ArenaMap.Arena(seed), seed * 13);
            for (int team = 0; team < 2; team++)
            {
                float sign = team == 0 ? 1f : -1f;
                for (int i = 0; i < 4; i++)
                    b.AddUnit($"{team}-{i}", team, MechChassis.Create((ChassisClass)i), new Vector3((-45f + 30f * i) * sign, 0, sign * ArenaMap.ArenaSpawnZ), team == 0 ? 0f : MathF.PI, personas[i]);
            }
            var wasAbout = b.Units.ToDictionary(u => u, _ => false);
            for (int i = 0; i < 120 * 120 && !b.Over; i++)
            {
                b.Step(1f / 120f);
                foreach (var u in b.Units)
                {
                    if (u.IsOut || u.Ai is not { } ai) continue;
                    alive += 1f / 120f;
                    if (u.Chassis.Class != ChassisClass.Light || ai.Target == null || ai.Action is not (AiAction.Engage or AiAction.Flank)) continue;
                    var body = u.Sim.Locomotion.Body;
                    fighting += 1f / 120f;
                    if (MathF.Abs(body.V) < 0.5f * u.Chassis.VMax) slow += 1f / 120f;
                    bool ab = MathF.Abs(IronFeud.Logic.Core.MathUtil.WrapAngle(ai.DesiredHeading - body.Psi)) > 1.2f;
                    if (ab && !wasAbout[u]) turns++;
                    if (ab) about += 1f / 120f;
                    wasAbout[u] = ab;
                }
            }
            // The first pick is not a change of target.
            switches += b.Units.Sum(u => Math.Max(0, u.Ai!.TargetSwitches - 1));
        }
        float perMinute = 60f * switches / alive, slowShare = slow / fighting, turnsPerMinute = 60f * turns / fighting;
        _o.WriteLine($"target changes {perMinute:0.0}/min a pilot; lights below half speed {100 * slowShare:0}% of a fight, coming about {turnsPerMinute:0.0}/min ({100 * about / fighting:0}% of the time)");
        Assert.True(perMinute < 9f, $"pilots change target {perMinute:0.0} times a minute (was 12-14 before the focus rule, ~6 with it)");
        Assert.True(slowShare < 0.42f, $"lights fight below half speed {100 * slowShare:0}% of the time (was 49 %, ~33 % now)");
    }
}
