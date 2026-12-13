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

    /// <summary>What each skill level does to the shooting and to who wins (the package's numbers).</summary>
    [Fact]
    public void Levels()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        const float h = 1f / 120f;
        foreach (var skill in PilotSkill.All)
        {
            int shots = 0, hits = 0;
            var firsts = new List<float>();
            for (uint seed = 1; seed <= 6; seed++)
            {
                // A medium holding its ground shoots at a medium running a 200 m circle round it (always crossing).
                var b = new BattleSim(ArenaMap.Open(1, false), seed) { TrackOutcome = false };
                var shooter = b.AddUnit("S", 0, MechChassis.Medium(), System.Numerics.Vector3.Zero, 0f, Personality.Balanced, skill: skill);
                shooter.Ai!.Give(PilotOrder.Hold(System.Numerics.Vector3.Zero));
                var target = b.AddUnit("T", 1, MechChassis.Medium(), new System.Numerics.Vector3(0f, 0f, -200f), MathF.PI / 2f);
                target.IncomingDamage = 0.001f;
                float first = -1f;
                for (int i = 0; i < 60 * 120; i++)
                {
                    var rel = target.Position;
                    float tangent = IronFeud.Logic.Core.MathUtil.Heading(rel) + MathF.PI / 2f + 0.01f * (IronFeud.Logic.Core.MathUtil.PlanarDistance(rel, System.Numerics.Vector3.Zero) - 200f);
                    target.Input = new MechInput { Throttle = 0.7f, Turn = IronFeud.Logic.Core.MathUtil.Clamp(IronFeud.Logic.Core.MathUtil.WrapAngle(tangent - target.Sim.Locomotion.Body.Psi) * 2f, -1f, 1f) };
                    b.Step(h);
                    if (first < 0f && shooter.Stats.Shots > 0) first = b.Time;
                }
                shots += shooter.Stats.Shots; hits += shooter.Stats.Hits; if (first > 0f) firsts.Add(first);
            }
            _o.WriteLine($"{skill.Name,-10} hits {100f * hits / Math.Max(1, shots),3:0}% of {shots / 6} shots a minute on a medium crossing at 200 m; first shot after {firsts.DefaultIfEmpty(-1f).Average():0.0} s");
        }

        // Superior numbers: four of a low skill against two veterans, mediums, both spawn sides.
        foreach (var low in new[] { PilotSkill.Novice, PilotSkill.Cadet, PilotSkill.Soldier })
        {
            var wins = new System.Collections.Concurrent.ConcurrentBag<int>();
            System.Threading.Tasks.Parallel.For(0, 40, g =>
            {
                uint seed = (uint)(g / 2 + 1);
                int many = g % 2;
                var b = new BattleSim(g % 4 < 2 ? ArenaMap.Arena(seed) : ArenaMap.NoMansLand(seed), seed * 7 + 1);
                for (int team = 0; team < 2; team++)
                {
                    float sign = team == 0 ? 1f : -1f;
                    int n = team == many ? 4 : 2;
                    for (int i = 0; i < n; i++)
                        b.AddUnit($"{team}-{i}", team, MechChassis.Medium(i % 2 == 0 ? MechModel.Bascinet : MechModel.Brigandine), new System.Numerics.Vector3((i - (n - 1) / 2f) * 30f * sign, 0f, sign * ArenaMap.ArenaSpawnZ),
                            team == 0 ? 0f : MathF.PI, Personality.Balanced, skill: team == many ? low : PilotSkill.Veteran);
                }
                while (!b.Over && b.Time < 500f) b.Step(h);
                wins.Add(!b.Over || b.Winner < 0 ? 0 : b.Winner == many ? 1 : -1);
            });
            _o.WriteLine($"four {low.Name.ToLowerInvariant()}s against two veterans (mediums, 40 battles): the four win {wins.Count(w => w == 1)}, the two win {wins.Count(w => w == -1)}, open {wins.Count(w => w == 0)}");
        }

        // A lance battle at each level: how long it lasts.
        foreach (var skill in PilotSkill.All)
        {
            var times = new System.Collections.Concurrent.ConcurrentBag<(float First, float End)>();
            var both = new Dictionary<string, PilotSkill> { ["Alpha"] = skill, ["Bravo"] = skill };
            System.Threading.Tasks.Parallel.For(1, 17, seed =>
            {
                var b = WatchBattle.Create(WatchKind.Lance, seed % 2 == 0 ? "nml" : "hills", (uint)seed, 1, skills: both);
                float fk = -1f;
                while (!b.Over && b.Time < 600f) { b.Step(h); if (fk < 0f && b.Units.Any(u => u.IsOut)) fk = b.Time; }
                times.Add((fk, b.Time));
            });
            _o.WriteLine($"4 v 4 of {skill.Name.ToLowerInvariant()}s: first mech out after {times.Where(t => t.First > 0).Average(t => t.First):0} s, over after {times.Average(t => t.End):0} s");
        }
    }

    /// <summary>Hit rate per level on a medium at 200 m that stands, weaves slowly, or crosses.</summary>
    [Fact]
    public void HitRates()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        const float h = 1f / 120f;
        foreach (var (what, throttle) in new[] { ("standing", 0f), ("crossing at 5 m/s", 0.23f), ("crossing at 15 m/s", 0.7f) })
        foreach (var skill in PilotSkill.All)
        {
            int shots = 0, hits = 0; float dmg = 0f;
            for (uint seed = 1; seed <= 6; seed++)
            {
                var b = new BattleSim(ArenaMap.Open(1, false), seed) { TrackOutcome = false };
                var shooter = b.AddUnit("S", 0, MechChassis.Medium(), System.Numerics.Vector3.Zero, 0f, Personality.Balanced, skill: skill);
                shooter.Ai!.Give(PilotOrder.Hold(System.Numerics.Vector3.Zero));
                var target = b.AddUnit("T", 1, MechChassis.Medium(), new System.Numerics.Vector3(0f, 0f, -200f), MathF.PI / 2f);
                target.IncomingDamage = 0.001f;
                for (int i = 0; i < 60 * 120; i++)
                {
                    var rel = target.Position;
                    float tangent = IronFeud.Logic.Core.MathUtil.Heading(rel) + MathF.PI / 2f + 0.01f * (IronFeud.Logic.Core.MathUtil.PlanarDistance(rel, System.Numerics.Vector3.Zero) - 200f);
                    target.Input = new MechInput { Throttle = throttle, Turn = throttle > 0f ? IronFeud.Logic.Core.MathUtil.Clamp(IronFeud.Logic.Core.MathUtil.WrapAngle(tangent - target.Sim.Locomotion.Body.Psi) * 2f, -1f, 1f) : 0f };
                    b.Step(h);
                }
                shots += shooter.Stats.Shots; hits += shooter.Stats.Hits; dmg += shooter.Stats.DamageDealt * 1000f;
            }
            _o.WriteLine($"{what,-19} {skill.Name,-10} hits {100f * hits / Math.Max(1, shots),3:0}% of {shots / 6,3} shots a minute, {dmg / 360f,5:0.0} damage/s");
        }
    }
}
