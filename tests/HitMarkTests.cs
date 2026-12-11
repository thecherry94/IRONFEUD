using System;
using System.Collections.Generic;
using System.Numerics;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Weapons;
using Xunit;

namespace IronFeud.Tests;

/// <summary>
/// Hits scar the armour (Philipp, 2026-12-11: lasers leave a molten track that cools slowly, ballistics and rockets
/// leave impact holes).
/// </summary>
public class HitMarkTests
{
    [Fact]
    public void Lasers_Melt_AndABiggerLaserLeavesAWiderHotterTrack()
    {
        var small = HitMark.Of(WeaponSpec.SmallLaser);
        var heavy = HitMark.Of(WeaponSpec.HeavyLaser);
        Assert.Equal(MarkKind.Melt, small.Kind);
        Assert.Equal(MarkKind.Melt, HitMark.Of(WeaponSpec.PulseLaser).Kind);
        Assert.True(heavy.Size > small.Size + 0.2f && heavy.Heat > small.Heat);
        Assert.True(small.Heat >= 0.5f, "even a small laser leaves the metal glowing");
    }

    [Fact]
    public void Rounds_PunchColdHoles_SizedByCalibre()
    {
        var mg = HitMark.Of(WeaponSpec.MachineGun);
        var heavy = HitMark.Of(WeaponSpec.HeavyCannon);
        var siege = HitMark.Of(WeaponSpec.SiegeCannon);
        Assert.Equal((MarkKind.Hole, 0f), (heavy.Kind, heavy.Heat));
        Assert.True(mg.Size < 0.5f, $"machine gun pocks are small ({mg.Size})");
        Assert.True(mg.Size < heavy.Size && heavy.Size <= siege.Size);
    }

    [Fact]
    public void Warheads_Blast_Flames_Soot_AndAParticleBoltMelts()
    {
        Assert.Equal(MarkKind.Blast, HitMark.Of(WeaponSpec.ArcMissiles).Kind);
        Assert.Equal(MarkKind.Blast, HitMark.Of(WeaponSpec.RocketPod).Kind);
        Assert.True(HitMark.Of(WeaponSpec.ArcMissiles).Size > HitMark.Of(WeaponSpec.RocketPod).Size);
        Assert.Equal((MarkKind.Soot, 0f), (HitMark.Of(WeaponSpec.Flamethrower).Kind, HitMark.Of(WeaponSpec.Flamethrower).Heat));
        Assert.Equal((MarkKind.Melt, 1f), (HitMark.Of(WeaponSpec.ParticleCannon).Kind, HitMark.Of(WeaponSpec.ParticleCannon).Heat));
        Assert.True(HitMark.Of(WeaponSpec.IncendiaryCannon).Heat > 0f, "incendiary rounds leave a little glow");
    }

    [Fact]
    public void AMark_CoolsSlowly()
    {
        Assert.Equal(1f, HitMark.HeatAfter(1f, 0f), 3);
        Assert.True(HitMark.HeatAfter(1f, 3f) > 0.4f, "still clearly glowing after 3 s");
        Assert.Equal(0.1f, HitMark.HeatAfter(1f, HitMark.CoolTime), 3);
        Assert.True(HitMark.HeatAfter(1f, 30f) < 0.001f);
        Assert.Equal(0f, HitMark.HeatAfter(0f, 1f));
    }

    [Fact]
    public void ABattle_ReportsAMarkForEveryHit_WithTheShotsDirection()
    {
        var b = new BattleSim(ArenaMap.Arena(3), 3);
        b.AddUnit("A", 0, MechChassis.Design(MechModel.Harrow), new Vector3(0, 0, ArenaMap.ArenaSpawnZ), 0f, Personality.All[0]);
        b.AddUnit("B", 1, MechChassis.Design(MechModel.Bascinet), new Vector3(0, 0, -ArenaMap.ArenaSpawnZ), MathF.PI, Personality.All[0]);
        var marks = new List<HitMark>();
        int hits = 0;
        b.Scarred += (_, m) => marks.Add(m);
        b.Damaged += (_, _, _, _) => hits++;
        for (int i = 0; i < 120 * 120 && marks.Count < 30; i++) b.Step(1f / 120f);
        Assert.True(marks.Count >= 30, $"only {marks.Count} marks in a minute's duel");
        Assert.Equal(hits, marks.Count);
        foreach (var m in marks) Assert.InRange(m.Travel.Length(), 0.99f, 1.01f);
        Assert.Contains(marks, m => m.Kind == MarkKind.Melt);
    }
}
