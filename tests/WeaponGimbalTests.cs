using System;
using System.Numerics;
using IronFeud.Logic.Core;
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
}
