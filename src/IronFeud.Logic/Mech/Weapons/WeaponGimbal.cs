using System;
using System.Numerics;
using IronFeud.Logic.Core;

namespace IronFeud.Logic.Mech.Weapons;

/// <summary>
/// The small pivot a weapon has on its mount: it turns the barrel toward the aim line within a cone, without rolling.
/// Purely for the view (shots already fly along the stabilised aim): it makes that stabilisation visible, the barrels
/// holding their line while the torso sways and the arms shudder under them.
/// </summary>
public static class WeaponGimbal
{
    /// <summary>
    /// Cone half-angles (radians), from the measured gap between mount and aim line. An arm already follows the aim, so
    /// its weapon only takes out the arm's swing and shudder (up to 12-18 degrees at a walk). The torso never pitches
    /// with the aim, so a hull weapon carries the whole elevation itself (29 degrees at full aim up).
    /// </summary>
    public const float ArmCone = 0.32f, HullCone = 0.55f;

    /// <summary>The cone of a weapon on a hardpoint. Missile launchers are fixed boxes: their missiles steer.</summary>
    public static float Cone(Hardpoint at, WeaponKind kind) =>
        kind == WeaponKind.Missile ? 0f : OnArm(at) ? ArmCone : HullCone;

    private static bool OnArm(Hardpoint at) => at is Hardpoint.RightArm or Hardpoint.LeftArm;

    /// <summary>
    /// The weapon's rotation on its mount for this pose: arm weapons hold the arm aim line on their forearm, hull
    /// weapons the torso aim line on the torso. <paramref name="strength"/> 0..1 fades it out (a collapsing wreck).
    /// </summary>
    public static Quaternion OnMount(MechPose pose, Hardpoint at, float cone, float strength = 1f)
    {
        if (strength <= 0f || cone <= 0f) return Quaternion.Identity;
        Quaternion q = OnArm(at)
            ? Solve(pose.ElbowWorldRotations[at == Hardpoint.LeftArm ? 0 : 1], pose.ArmAimDirection, cone)
            : Solve(pose.TorsoWorldRotation, pose.AimDirection, cone);
        return strength >= 1f ? q : Quaternion.Slerp(Quaternion.Identity, q, strength);
    }

    /// <summary>
    /// The weapon's rotation on its mount (barrel along -Z at rest) that points it along <paramref name="aimDirection"/>
    /// (world, unit), or as far toward it as <paramref name="maxAngle"/> (radians) allows.
    /// </summary>
    public static Quaternion Solve(Quaternion mountWorldRotation, Vector3 aimDirection, float maxAngle)
    {
        if (maxAngle <= 0f) return Quaternion.Identity;
        Vector3 d = Vector3.Transform(aimDirection, Quaternion.Conjugate(mountWorldRotation));
        float len = d.Length();
        if (len < 1e-6f) return Quaternion.Identity;
        d /= len;
        Vector3 rest = -Vector3.UnitZ;
        float angle = MathF.Acos(MathUtil.Clamp(Vector3.Dot(rest, d), -1f, 1f));
        if (angle < 1e-6f) return Quaternion.Identity;
        if (angle > maxAngle)
        {
            // Turn from rest toward the aim by the cone angle, in their common plane. Dead astern has no such plane:
            // pick the vertical one.
            Vector3 side = d - Vector3.Dot(d, rest) * rest;
            side = side.LengthSquared() < 1e-10f ? Vector3.UnitY : Vector3.Normalize(side);
            d = rest * MathF.Cos(maxAngle) + side * MathF.Sin(maxAngle);
        }
        // Yaw then pitch, no roll: the weapon's side axis stays in the mount's horizontal.
        float yaw = MathF.Atan2(-d.X, -d.Z), pitch = MathF.Asin(MathUtil.Clamp(d.Y, -1f, 1f));
        return Rot.Yxz(pitch, yaw, 0f);
    }
}
