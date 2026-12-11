using System.Collections.Generic;
using System.Numerics;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Weapons;
using Xunit;

namespace IronFeud.Tests;

/// <summary>
/// Missiles leave the launcher's tubes (Philipp, 2026-12-11: "The rockets aren't spawning where the rocket hole
/// meshes are": they appeared a launcher's length ahead of the box, where a gun's muzzle would be).
/// </summary>
public class MissileTubeTests
{
    [Fact]
    public void ASalvo_LeavesFromTheTubeMouthsAtTheMount_OneTubePerRound()
    {
        var c = MechChassis.Design(MechModel.Harrow);
        int rack = System.Array.FindIndex(c.Loadout, m => m.Weapon.Kind == WeaponKind.Missile);
        Assert.True(rack >= 0);
        var spec = c.Loadout[rack].Weapon;
        var loco = new MechLocomotion(c);
        for (int i = 0; i < 240; i++) loco.Step(default, 1f / 120f);
        var weapons = MechWeapons.ForChassis(c);
        var shots = new List<ShotFired>();
        var input = new MechInput { FireMask = 1u << rack, Convergence = 300f };
        for (int i = 0; i < 120 * 3; i++) weapons.Step(input with { FireMask = i == 0 ? input.FireMask : 0u }, loco, 1f / 120f, shots);
        Assert.Equal(spec.Pulses, shots.Count);

        var pose = loco.Pose;
        Vector3 anchor = pose.TorsoWorldPosition + Vector3.Transform(c.MountAnchor(rack), pose.TorsoWorldRotation);
        float face = 0.5f * c.Scale * (spec.Barrels * (0.32f * spec.Caliber + 0.12f) + spec.Length * 0.2f);
        var seen = new HashSet<(int, int, int)>();
        foreach (var s in shots)
        {
            Assert.True(Vector3.Distance(s.Origin, anchor) < face, $"a round left {Vector3.Distance(s.Origin, anchor):0.00} m from the launcher's mouth");
            seen.Add(((int)(s.Origin.X * 100), (int)(s.Origin.Y * 100), (int)(s.Origin.Z * 100)));
        }
        Assert.True(seen.Count >= System.Math.Min(spec.Pulses, spec.Barrels) - 1, $"only {seen.Count} distinct tubes for {spec.Pulses} rounds");
    }

    [Fact]
    public void TubeMouths_FormTwoRows_AndAGuidedRackLiftsThem()
    {
        var pod = WeaponSpec.RocketPod;
        var mouths = new List<Vector3>();
        for (int i = 0; i < pod.Barrels; i++) mouths.Add(pod.TubeMouth(i));
        Assert.All(mouths, m => Assert.Equal(0f, m.Z));
        Assert.Contains(mouths, m => m.Y > 0f);
        Assert.Contains(mouths, m => m.Y < 0f);
        Assert.Equal(pod.TubeMouth(0), pod.TubeMouth(pod.Barrels)); // wraps
        var arc = WeaponSpec.ArcMissiles;
        Assert.True(arc.TubeMouth(0).Y > -0.5f * (0.32f * arc.Caliber + 0.12f) + 0.1f, "the tilt lifts the mouths");
        Assert.Equal(Vector3.Zero, WeaponSpec.HeavyCannon.TubeMouth(1));
    }
}
