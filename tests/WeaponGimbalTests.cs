using System;
using System.Numerics;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Weapons;
using Xunit;

namespace IronFeud.Tests;

/// <summary>
/// Weapon models pivot on their mounts toward the aim line, inside a small cone: while the torso sways and the arms
/// shudder, the barrels visibly hold the aim (the stabilisation the simulation already applies to the shots).
/// </summary>
public class WeaponGimbalTests
{
    private static readonly Vector3 Forward = -Vector3.UnitZ;
    private const float Cone = 0.1f;

    private static Vector3 Barrel(Quaternion mount, Quaternion local) => Vector3.Transform(Forward, mount * local);

    private static Vector3 Dir(float yaw, float pitch) => Vector3.Transform(Forward, Rot.Yxz(pitch, yaw, 0f));

    [Fact]
    public void AimStraightAhead_LeavesTheWeaponAtRest()
    {
        var q = WeaponGimbal.Solve(Quaternion.Identity, Forward, Cone);
        Assert.True(MathF.Abs(q.W) > 0.99999f, q.ToString());
    }

    [Theory]
    [InlineData(0.05f, 0f)]
    [InlineData(-0.04f, 0.06f)]
    [InlineData(0f, -0.08f)]
    public void InsideTheCone_TheBarrelIsOnTheAimLine(float yaw, float pitch)
    {
        Vector3 aim = Dir(yaw, pitch);
        var q = WeaponGimbal.Solve(Quaternion.Identity, aim, Cone);
        Assert.True(Vector3.Distance(aim, Barrel(Quaternion.Identity, q)) < 1e-4f);
    }

    [Fact]
    public void OutsideTheCone_TheBarrelStopsAtItsEdge_TowardTheAim()
    {
        Vector3 aim = Dir(0.5f, 0.2f);
        var q = WeaponGimbal.Solve(Quaternion.Identity, aim, Cone);
        Vector3 barrel = Barrel(Quaternion.Identity, q);
        Assert.Equal(Cone, MathF.Acos(Vector3.Dot(barrel, Forward)), 3);
        // It moved in the plane of rest and aim, toward the aim.
        Vector3 normal = Vector3.Normalize(Vector3.Cross(Forward, aim));
        Assert.True(MathF.Abs(Vector3.Dot(barrel, normal)) < 1e-4f);
        Assert.True(Vector3.Dot(barrel, aim) > Vector3.Dot(Forward, aim));
    }

    [Fact]
    public void ASwayingMount_IsCountered()
    {
        // The torso has swung 0.06 rad left and rolled a little; the pilot's aim is still dead ahead.
        Quaternion mount = Rot.Yxz(0.02f, 0.06f, 0.03f);
        var q = WeaponGimbal.Solve(mount, Forward, Cone);
        Assert.True(Vector3.Distance(Forward, Barrel(mount, q)) < 1e-4f);
    }

    [Fact]
    public void TheWeaponNeverRollsOnItsMount()
    {
        foreach (var aim in new[] { Dir(0.08f, 0.05f), Dir(-0.4f, 0.3f), Dir(0.02f, -0.09f) })
        {
            var q = WeaponGimbal.Solve(Quaternion.Identity, aim, Cone);
            Assert.True(MathF.Abs(Vector3.Transform(Vector3.UnitX, q).Y) < 1e-4f, "the weapon's side axis left the mount's horizontal");
        }
    }

    [Fact]
    public void AZeroCone_IsAFixedMount()
    {
        var q = WeaponGimbal.Solve(Quaternion.Identity, Dir(0.3f, 0.1f), 0f);
        Assert.True(MathF.Abs(q.W) > 0.99999f);
    }

    [Fact]
    public void AimBehindTheMount_DoesNotFlipTheWeapon()
    {
        var q = WeaponGimbal.Solve(Quaternion.Identity, Vector3.UnitZ, Cone);
        Assert.True(MathF.Acos(Vector3.Dot(Barrel(Quaternion.Identity, q), Forward)) <= Cone + 1e-4f);
        Assert.False(float.IsNaN(q.X + q.Y + q.Z + q.W));
    }

    private const float H = 1f / 120f;

    /// <summary>The worst angle (radians) between each gimballed barrel and its aim line over 6 s of this input.</summary>
    private static float WorstError(MechChassis c, MechInput input, bool gimballed)
    {
        var m = new MechLocomotion(c);
        for (int i = 0; i < 120 * 6; i++) m.Step(input, H);
        float worst = 0f;
        for (int i = 0; i < 120 * 6; i++)
        {
            m.Step(input, H);
            var p = m.Pose;
            foreach (var mount in c.Loadout)
            {
                float cone = WeaponGimbal.Cone(mount.At, mount.Weapon.Kind);
                if (cone <= 0f) continue;
                bool arm = mount.At is Hardpoint.LeftArm or Hardpoint.RightArm;
                Quaternion joint = arm ? p.ElbowWorldRotations[mount.At == Hardpoint.LeftArm ? 0 : 1] : p.TorsoWorldRotation;
                Quaternion local = gimballed ? WeaponGimbal.OnMount(p, mount.At, cone) : Quaternion.Identity;
                Vector3 aim = arm ? p.ArmAimDirection : p.AimDirection;
                worst = MathF.Max(worst, MathF.Acos(Math.Clamp(Vector3.Dot(Barrel(joint, local), aim), -1f, 1f)));
            }
        }
        return worst;
    }

    public static TheoryData<MechModel> Designs => new()
    {
        MechModel.Sicklefoot, MechModel.Bodkin, MechModel.Bascinet, MechModel.Brigandine, MechModel.Harrow, MechModel.Barbican, MechModel.Pavise,
    };

    [Theory]
    [MemberData(nameof(Designs))]
    public void OnEveryChassis_TheBarrelsHoldTheAimLine_WalkingRunningAndAtFullElevation(MechModel model)
    {
        // Measured without gimbals (2026-12-11): arms up to 18 degrees off their aim line at a walk, hull guns 29
        // degrees off at full aim up, because the torso never pitches with the aim.
        var c = MechChassis.Design(model);
        var inputs = new[]
        {
            new MechInput { Throttle = 0.6f },
            new MechInput { Throttle = 1f },
            new MechInput { AimTarget = c.AimMax + c.ArmPitchMax },
            new MechInput { AimTarget = c.AimMin - c.ArmPitchMax },
            new MechInput { Throttle = 0.6f, TwistTarget = c.TwistMax + c.ArmYawMax },
        };
        float bare = 0f;
        foreach (var input in inputs)
        {
            bare = MathF.Max(bare, WorstError(c, input, gimballed: false));
            float held = WorstError(c, input, gimballed: true);
            Assert.True(held < 0.01f, $"{model}: a barrel is {held * 180f / MathF.PI:0.0} deg off its aim line (throttle {input.Throttle}, aim {input.AimTarget:0.00})");
        }
        Assert.True(bare > 0.1f, $"{model}: without gimbals the barrels were only {bare:0.000} rad off; the test measures nothing");
    }

    [Fact]
    public void MissileLaunchers_AreFixed_AndAWreckLetsGo()
    {
        Assert.Equal(0f, WeaponGimbal.Cone(Hardpoint.Rack, WeaponKind.Missile));
        Assert.True(WeaponGimbal.Cone(Hardpoint.ChestLeft, WeaponKind.Beam) > WeaponGimbal.Cone(Hardpoint.RightArm, WeaponKind.Projectile));
        var pose = new MechPose { AimDirection = Dir(0f, 0.3f), ArmAimDirection = Dir(0f, 0.3f) };
        Assert.True(MathF.Abs(WeaponGimbal.OnMount(pose, Hardpoint.ChestLeft, 0.55f, strength: 0f).W) > 0.99999f);
        Vector3 half = Barrel(Quaternion.Identity, WeaponGimbal.OnMount(pose, Hardpoint.ChestLeft, 0.55f, strength: 0.5f));
        Assert.Equal(0.15f, MathF.Asin(half.Y), 3);
    }

    [Fact]
    public void TheMuzzle_SwingsWithTheBarrel_SoShotsLeaveWhereItPoints()
    {
        // Full aim up on Harrow: the torso stays level, so a fixed muzzle would sit metres below the raised barrel.
        var c = MechChassis.Design(MechModel.Harrow);
        var m = new MechLocomotion(c);
        var weapons = MechWeapons.ForChassis(c);
        var input = new MechInput { AimTarget = c.AimMax };
        for (int i = 0; i < 120 * 4; i++) m.Step(input, H);
        var p = m.Pose;
        int checkedMounts = 0;
        for (int i = 0; i < c.Loadout.Length; i++)
        {
            var mount = weapons.Mounts[i];
            if (mount.GimbalCone <= 0f) continue;
            Quaternion joint = mount.OnTorso ? p.TorsoWorldRotation : p.ElbowWorldRotations[mount.Arm];
            Vector3 jointPos = mount.OnTorso ? p.TorsoWorldPosition : p.ElbowWorldPositions[mount.Arm];
            Vector3 anchor = jointPos + Vector3.Transform(c.MountAnchor(i), joint);
            Vector3 barrel = weapons.MuzzlePosition(i, p) - anchor;
            Assert.Equal(mount.Barrel, barrel.Length(), 3);
            Vector3 aim = mount.OnTorso ? p.AimDirection : p.ArmAimDirection;
            Assert.True(Vector3.Dot(Vector3.Normalize(barrel), aim) > 0.9999f, $"mount {i} ({c.Loadout[i].At}): the muzzle is off the aim line");
            checkedMounts++;
        }
        Assert.True(checkedMounts >= 3);
    }
}
