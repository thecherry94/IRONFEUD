using System;
using System.Collections.Generic;
using System.Linq;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using Xunit;
using Xunit.Abstractions;

namespace IronFeud.Tests;

/// <summary>Headless runs of the raid mission with an AI in the leader's seat (IRONFEUD_DIAG=1).</summary>
public class MissionDiag
{
    private readonly ITestOutputHelper _o;
    public MissionDiag(ITestOutputHelper o) => _o = o;

    private const MechModel L = MechModel.Sicklefoot, M = MechModel.Bascinet, H = MechModel.Harrow, A = MechModel.Barbican;

    public static (RaidMission Mission, float[] Fell) Run(uint seed, MechModel[] lance, RaidPlan plan, float limit = 600f, Action<RaidMission>? every = null)
    {
        var m = new RaidMission(seed, lance, Personality.Balanced, plan);
        var fell = new[] { -1f, -1f };
        for (int i = 0; m.State == MissionState.Running && m.Battle.Time < limit; i++)
        {
            m.Step(1f / 120f);
            for (int t = 0; t < 2; t++) if (fell[t] < 0f && m.Targets[t].Destroyed) fell[t] = m.Battle.Time;
            if (i % 600 == 0) every?.Invoke(m);
        }
        return (m, fell);
    }

    /// <summary>One run, second by second: where everyone is and what they are doing. IRONFEUD_LANCE=LMH, IRONFEUD_PLAN=split|together.</summary>
    [Fact]
    public void Trace()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        uint seed = uint.Parse(Environment.GetEnvironmentVariable("IRONFEUD_SEED") ?? "1");
        var lance = Lance(Environment.GetEnvironmentVariable("IRONFEUD_LANCE") ?? "LMH");
        var plan = Environment.GetEnvironmentVariable("IRONFEUD_PLAN") == "together" ? RaidPlan.Together : RaidPlan.Split;
        var (m, fell) = Run(seed, lance, plan, every: x =>
        {
            var parts = x.Battle.Units.Select(u => $"{u.Name}{(u.IsOut ? " OUT" : $" ({u.Position.X:0},{u.Position.Z:0}) {AiPilot.HealthFactor(u) * 100:0}% {u.Ai?.Order.Kind}/{u.Ai?.Action} →{u.Ai?.Target?.Name ?? "-"}")}");
            _o.WriteLine($"{x.Battle.Time,5:0}s A {x.Targets[0].Hp:0} B {x.Targets[1].Hp:0} | {string.Join(" | ", parts)}");
        });
        _o.WriteLine($"{m.State} ({m.Outcome}) at {m.Battle.Time:0} s; A fell {fell[0]:0}, B fell {fell[1]:0}");
    }

    private static MechModel[] Lance(string s) => s.Select(c => c switch { 'L' => L, 'M' => M, 'H' => H, _ => A }).ToArray();

    /// <summary>Win rates of lance compositions under both plans. IRONFEUD_SEEDS (default 20).</summary>
    [Fact]
    public void Matrix()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        int seeds = int.Parse(Environment.GetEnvironmentVariable("IRONFEUD_SEEDS") ?? "20");
        var lances = (Environment.GetEnvironmentVariable("IRONFEUD_LANCES") ?? "LLL,AAA,LMH,MMM,HHH").Split(',');
        var jobs = (from l in lances from p in new[] { RaidPlan.Split, RaidPlan.Together } from s in Enumerable.Range(1, seeds) select (l, p, s)).ToList();
        var results = new System.Collections.Concurrent.ConcurrentBag<(string L, RaidPlan P, RaidMission M, float[] Fell)>();
        System.Threading.Tasks.Parallel.ForEach(jobs, j =>
        {
            var (m, fell) = Run((uint)j.s, Lance(j.l), j.p);
            results.Add((j.l, j.p, m, fell));
        });
        _o.WriteLine($"lance plan      won  lost  open | A down  B down | before the clock: A  B  both | median A  B (s) | leader out");
        foreach (var g in results.GroupBy(r => (r.L, r.P)).OrderBy(g => Array.IndexOf(lances, g.Key.L)).ThenBy(g => g.Key.P))
        {
            var rs = g.ToList();
            float limit = rs[0].M.TimeLimit;
            string Med(int t)
            {
                var v = rs.Where(r => r.Fell[t] >= 0f).Select(r => r.Fell[t]).OrderBy(x => x).ToList();
                return v.Count == 0 ? "  -" : $"{v[v.Count / 2],3:0}";
            }
            _o.WriteLine($"{g.Key.L,-5} {g.Key.P,-9} {rs.Count(r => r.M.State == MissionState.Won),4} {rs.Count(r => r.M.State == MissionState.Lost),5} {rs.Count(r => r.M.State == MissionState.Running),5} |" +
                         $" {rs.Count(r => r.Fell[0] >= 0f),6} {rs.Count(r => r.Fell[1] >= 0f),7} |" +
                         $" {rs.Count(r => r.Fell[0] >= 0f && r.Fell[0] < limit),20} {rs.Count(r => r.Fell[1] >= 0f && r.Fell[1] < limit),2} {rs.Count(r => r.Fell.All(f => f >= 0f && f < limit)),5} |" +
                         $" {Med(0),8} {Med(1),3}     | {rs.Count(r => r.M.Leader.IsOut),5}");
        }
    }
}
