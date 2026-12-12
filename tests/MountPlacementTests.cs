using System.Collections.Generic;
using System.Numerics;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Logic.Mech.Weapons;
using Xunit;

namespace IronFeud.Tests;

/// <summary>
/// Weapon placement is part of a chassis' design (Philipp, 2026-12-12: "We need more weapon mounting slot variety ...
/// lower mounted weapons ... higher mounted shoulder ones, the big weapon(s) low/high mounted in side torso"): a
/// design may carry any weapon of its loadout on any hardpoint, at a spot of its own.
/// </summary>
public class MountPlacementTests
{
    private const float H = 1f / 120f;

    /// <summary>A heavy with its main gun moved from the right arm to low in the right side torso.</summary>
    private static MechChassis HullGun(out Vector3 at)
    {
        var c = MechChassis.Design(MechModel.Harrow);
        at = new Vector3(1.6f, 0.7f, -1.5f);
        c.Place(0, Hardpoint.ChestRight, at);
        return c;
    }

    [Fact]
    public void APlacedWeapon_SitsAtItsOwnSpot_ScaledWithTheChassis_AndKeepsItsFireBit()
    {
        var c = HullGun(out var at);
        Assert.Equal(WeaponSpec.HeavyCannon, c.Loadout[0].Weapon);
        Assert.Equal(Hardpoint.ChestRight, c.Loadout[0].At);
        Assert.Equal(0f, Vector3.Distance(at * c.Scale, c.MountAnchor(0)), 4);
        // The other chest gun on that side keeps the chassis' standard chest spot.
        int chest = System.Array.FindIndex(c.Loadout, m => m.At == Hardpoint.ChestRight && m.Position == null);
        Assert.True(chest > 0);
        Assert.Equal(c.ChestMountRight.Y, c.MountAnchor(chest).Y, 3);
        var d = RigDataExporter.Build(c);
        Assert.Equal("Torso", d.Mounts[0].Joint);
        Assert.Equal("ChestRight", d.Mounts[0].Hardpoint);
    }

    [Fact]
    public void AHullGun_RidesTheTorso_AimsWithIt_AndGoesWithItsSideTorso_NotWithTheArm()
    {
        var sim = new MechSim(HullGun(out _));
        var mount = sim.Weapons.Mounts[0];
        Assert.True(mount.OnTorso);
        Assert.Equal(MechSection.TorsoRight, mount.Section);
        Assert.Equal(WeaponGimbal.HullCone, mount.GimbalCone);

        for (int i = 0; i < 240; i++) sim.Step(default, H);
        Vector3 muzzle = sim.Weapons.MuzzlePosition(0, sim.Pose);
        Vector3 anchor = sim.Pose.TorsoWorldPosition + Vector3.Transform(sim.Chassis.MountAnchor(0), sim.Pose.TorsoWorldRotation);
        Assert.Equal(mount.Barrel, Vector3.Distance(muzzle, anchor), 2);
        Assert.True(Vector3.Dot(Vector3.Normalize(muzzle - anchor), sim.Pose.AimDirection) > 0.999f, "a hull gun points along the torso's aim line");

        for (int i = 0; i < 400 && !sim.Damage.IsDestroyed(MechSection.ArmRight); i++) sim.ApplyHit(MechSection.ArmRight, 5f);
        sim.Step(default, H);
        Assert.False(sim.Weapons.Mounts[0].Lost, "losing the arm must not take a gun that is in the hull");
        for (int i = 0; i < 600 && !sim.Damage.IsDestroyed(MechSection.TorsoRight); i++) sim.ApplyHit(MechSection.TorsoRight, 5f);
        sim.Step(default, H);
        Assert.True(sim.Weapons.Mounts[0].Lost, "it goes with its side torso");
    }

    [Fact]
    public void CentreAndRackMounts_TakeTheirTorsoSection_FromWhereTheyStand()
    {
        var c = MechChassis.Design(MechModel.Harrow);
        int rack = System.Array.FindIndex(c.Loadout, m => m.At == Hardpoint.Rack);
        c.Place(rack, Hardpoint.Rack, new Vector3(1.5f, 3.9f, 0.2f));
        int chest = System.Array.FindIndex(c.Loadout, m => m.At == Hardpoint.ChestRight);
        c.Place(chest, Hardpoint.Centre, new Vector3(0f, 0.6f, -1.8f));
        var w = MechWeapons.ForChassis(c);
        Assert.Equal(MechSection.TorsoRight, w.Mounts[rack].Section);
        Assert.Equal(MechSection.Torso, w.Mounts[chest].Section);
        Assert.Equal("Torso", RigDataExporter.Build(c).Mounts[chest].Joint);
    }
}
