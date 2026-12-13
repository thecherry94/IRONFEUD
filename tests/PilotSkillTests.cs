using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using Xunit;

namespace IronFeud.Tests;

public class PilotSkillTests
{
    private const float H = 1f / 120f;

    /// <summary>A medium holding its ground fires for a minute at a medium standing 200 m off, over several seeds.</summary>
    private static (float HitRate, float FirstShot) Shoot(PilotSkill skill)
    {
        int shots = 0, hits = 0;
        float first = 0f;
        for (uint seed = 1; seed <= 5; seed++)
        {
            var b = new BattleSim(ArenaMap.Open(1, hills: false), seed) { TrackOutcome = false };
            var shooter = b.AddUnit("S", 0, MechChassis.Medium(), Vector3.Zero, 0f, Personality.Balanced, skill: skill);
            shooter.Ai!.Give(PilotOrder.Hold(Vector3.Zero));
            b.AddUnit("T", 1, MechChassis.Medium(), new Vector3(0f, 0f, -200f), MathF.PI / 2f).IncomingDamage = 0.001f;
            float t0 = -1f;
            for (int i = 0; i < 60 * 120; i++)
            {
                b.Step(H);
                if (t0 < 0f && shooter.Stats.Shots > 0) t0 = b.Time;
            }
            shots += shooter.Stats.Shots;
            hits += shooter.Stats.Hits;
            first += t0 / 5f;
        }
        return ((float)hits / shots, first);
    }

    /// <summary>
    /// Measured 2026-12-13 on a standing medium at 200 m: novice 41 %, cadet 44 %, soldier 68 %, specialist 81 %,
    /// veteran 87 % (before the cadet was moved toward the soldier). The margins leave room for a reshuffled RNG.
    /// </summary>
    [Fact]
    public void BetterPilots_HitMore_AndShootSooner()
    {
        var novice = Shoot(PilotSkill.Novice);
        var soldier = Shoot(PilotSkill.Soldier);
        var veteran = Shoot(PilotSkill.Veteran);
        Assert.True(novice.HitRate < soldier.HitRate - 0.1f, $"novice {novice.HitRate:0.00}, soldier {soldier.HitRate:0.00}");
        Assert.True(soldier.HitRate < veteran.HitRate - 0.08f, $"soldier {soldier.HitRate:0.00}, veteran {veteran.HitRate:0.00}");
        Assert.InRange(novice.HitRate, 0.2f, 0.6f); // green, not blind
        Assert.True(novice.FirstShot > veteran.FirstShot + 0.4f, $"first shot: novice {novice.FirstShot:0.0} s, veteran {veteran.FirstShot:0.0} s");
    }

    [Fact]
    public void ASpecialist_IsThePilotAsItWasBeforeSkillExisted()
    {
        var s = PilotSkill.Specialist;
        Assert.Equal((1f, 1f, 1f, 1f, 0f, 0f, 1f, 0.45f), (s.AimError, s.Lead, s.Reaction, s.Trigger, s.HeatOver, s.Notice, s.Awareness, s.RetreatAt));
        var b = new BattleSim(ArenaMap.Open(1, hills: false));
        Assert.Same(s, b.AddUnit("A", 0, MechChassis.Medium(), Vector3.Zero, 0f, Personality.Balanced).Ai!.Skill);
    }

    [Fact]
    public void TheDifficultyFactor_ScalesWhatAMechTakes_AndNothingElse()
    {
        var b = new BattleSim(ArenaMap.Open(1, hills: false)) { TrackOutcome = false };
        var a = b.AddUnit("A", 0, MechChassis.Medium(), Vector3.Zero, 0f);
        var c = b.AddUnit("C", 0, MechChassis.Medium(), new Vector3(40f, 0f, 0f), 0f);
        var foe = b.AddUnit("F", 1, MechChassis.Medium(), new Vector3(0f, 0f, -100f), MathF.PI);
        c.IncomingDamage = 0.5f;
        float full = b.ApplyHit(a, MechSection.Torso, 20f, a.Position, foe).Amount;
        float half = b.ApplyHit(c, MechSection.Torso, 20f, c.Position, foe).Amount;
        Assert.Equal(20f, full, 3);
        Assert.Equal(10f, half, 3);
    }

    [Fact]
    public void AWatchBattle_TakesSkillsBySideAndByPilot_AndABookmarkKeepsThem()
    {
        var skills = new Dictionary<string, PilotSkill> { ["Bravo"] = PilotSkill.Cadet, ["Bravo-4"] = PilotSkill.Veteran };
        var b = WatchBattle.Create(WatchKind.Lance, "nml", 7, 1, skills: skills);
        Assert.All(b.Units.Where(u => u.Team == 0), u => Assert.Same(PilotSkill.Specialist, u.Ai!.Skill));
        Assert.Same(PilotSkill.Cadet, b.Units.First(u => u.Name == "Bravo-1").Ai!.Skill);
        Assert.Same(PilotSkill.Veteran, b.Units.First(u => u.Name == "Bravo-4").Ai!.Skill);

        var mark = new Bookmark(WatchKind.Lance, "nml", 7, 1, 30f, "Bravo-1", 0f, 0f, new Dictionary<string, Personality>()) { Skills = skills };
        var back = Bookmark.Parse("3 2026-12-13_12:00 " + mark.Format());
        Assert.Same(PilotSkill.Cadet, back.Skills["Bravo"]);
        Assert.Same(PilotSkill.Veteran, back.Skills["Bravo-4"]);
        Assert.Empty(Bookmark.Parse("1 x kind=Lance map=nml seed=7 round=1 t=45.00 unit=Alpha-1 x=1.0 z=2.0 personalities=").Skills); // old lines still read
    }

    [Fact]
    public void TheRaidsGarrisonIsGreen_TheReliefLanceRegulars_TheWingGood()
    {
        var m = new RaidMission(1) { TimeLimit = 1f };
        Assert.All(m.Battle.Units.Where(u => u.Team == 1), u => Assert.Same(PilotSkill.Cadet, u.Ai!.Skill));
        Assert.All(m.Lancemates, u => Assert.Same(PilotSkill.Specialist, u.Ai!.Skill));
        for (int i = 0; i < 2 * 120; i++) m.Step(H);
        Assert.NotEmpty(m.Reinforcements);
        Assert.All(m.Reinforcements, u => Assert.Same(PilotSkill.Soldier, u.Ai!.Skill));
        Assert.Equal(0.7f, new RaidMission(1, difficulty: 0.7f).Leader.IncomingDamage);
    }
}
