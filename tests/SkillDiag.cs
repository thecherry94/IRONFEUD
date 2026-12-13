using System;
using System.Collections.Generic;
using System.Linq;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech;
using Xunit;
using Xunit.Abstractions;
namespace IronFeud.Tests;
/// <summary>How well AI pilots shoot now, and how long fights last (IRONFEUD_DIAG=1): the baseline for pilot skill levels.</summary>
public class SkillDiag
{
    private readonly ITestOutputHelper _o;
    public SkillDiag(ITestOutputHelper o) => _o = o;
    [Fact]
    public void Baseline()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        var shots = new Dictionary<ChassisClass, (int S, int H, float D, float T)>();
        var first = new List<float>(); var length = new List<float>();
        var bag = new System.Collections.Concurrent.ConcurrentBag<BattleSim>();
        var firstKill = new System.Collections.Concurrent.ConcurrentBag<float>();
        System.Threading.Tasks.Parallel.For(1, 17, seed =>
        {
            var b = WatchBattle.Create(WatchKind.Lance, seed % 2 == 0 ? "nml" : "hills", (uint)seed, 1);
            float fk = -1f;
            while (!b.Over && b.Time < 400f) { b.Step(1f / 120f); if (fk < 0f && b.Units.Any(u => u.IsOut)) fk = b.Time; }
            bag.Add(b); firstKill.Add(fk);
        });
        foreach (var b in bag)
        {
            length.Add(b.Time);
            foreach (var u in b.Units)
            {
                var v = shots.GetValueOrDefault(u.Chassis.Class);
                shots[u.Chassis.Class] = (v.S + u.Stats.Shots, v.H + u.Stats.Hits, v.D + u.Stats.DamageDealt, v.T + b.Time);
            }
        }
        foreach (var (c, v) in shots.OrderBy(x => x.Key))
            _o.WriteLine($"{c,-8} hits {100f * v.H / Math.Max(1, v.S):0}% of {v.S} shots, {v.D / v.T:0.0} damage/s per mech over the whole battle");
        _o.WriteLine($"4 v 4: first mech out after {firstKill.Where(f => f > 0).Average():0} s (earliest {firstKill.Where(f => f > 0).Min():0}), battle over after {length.Average():0} s");
        // The raid: how long the guards need for the AI leader, and how the lance's shots go.
        var raids = new System.Collections.Concurrent.ConcurrentBag<(RaidMission M, float Hurt)>();
        System.Threading.Tasks.Parallel.For(1, 17, seed =>
        {
            var m = new RaidMission((uint)seed, null, Personality.Balanced, RaidPlan.Together);
            float hurt = -1f;
            while (m.State == MissionState.Running && m.Battle.Time < 500f) { m.Step(1f / 120f); if (hurt < 0f && AiPilot.HealthFactor(m.Leader) < 0.999f) hurt = m.Battle.Time; }
            raids.Add((m, hurt));
        });
        var lost = raids.Where(r => r.M.Leader.IsOut).ToList();
        _o.WriteLine($"raid, AI light as leader going in with the wing: out in {lost.Count} of {raids.Count}; from its first hit taken to out: {(lost.Count > 0 ? lost.Average(r => r.M.Battle.Time - r.Hurt) : 0):0} s on average");
        int gs = 0, gh = 0, ls = 0, lh = 0;
        foreach (var (m, _) in raids) foreach (var u in m.Battle.Units) { if (u.Team == 1) { gs += u.Stats.Shots; gh += u.Stats.Hits; } else { ls += u.Stats.Shots; lh += u.Stats.Hits; } }
        _o.WriteLine($"raid: defenders hit with {100f * gh / Math.Max(1, gs):0}% of their shots, the raiders with {100f * lh / Math.Max(1, ls):0}%");
    }
}
