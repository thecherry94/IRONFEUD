using System;
using System.Numerics;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech.Damage;

namespace IronFeud.Logic.Mech;

/// <summary>How a mech's body meets the ground when it goes over.</summary>
public static class WreckShape
{
    /// <summary>
    /// Height of the lowest point of the body above the legs over the ground under it, in the pose as solved: the
    /// corners of its fitted boxes (torso, head, arms, shoulder plates), wherever the fall, the slump and the limp
    /// arms have put them. Negative = in the ground. What touches first decides how the wreck lies: a long-nosed
    /// mech falling on its face rests on the nose, a wide one on a shoulder, one falling forward on its arms; nothing
    /// is assumed to lie flat. The legs are left out: the feet are on the ground and the legs fold. A chassis
    /// without boxes uses its torso sphere.
    /// </summary>
    public static float Clearance(MechPose pose, IGround? ground)
    {
        float lowest = float.MaxValue;
        foreach (var b in pose.HitBoxes)
        {
            if (b.Section is MechSection.LegLeft or MechSection.LegRight) continue;
            for (int k = 0; k < 8; k++)
            {
                var corner = new Vector3((k & 1) == 0 ? -b.HalfExtents.X : b.HalfExtents.X, (k & 2) == 0 ? -b.HalfExtents.Y : b.HalfExtents.Y, (k & 4) == 0 ? -b.HalfExtents.Z : b.HalfExtents.Z);
                Vector3 p = b.Center + Vector3.Transform(corner, b.Rotation);
                lowest = MathF.Min(lowest, p.Y - ground.HeightAt(p.X, p.Z));
            }
        }
        if (lowest < float.MaxValue) return lowest;
        var torso = pose.HitVolumes[(int)MechSection.Torso];
        return torso.Center.Y - torso.Radius - ground.HeightAt(torso.Center.X, torso.Center.Z);
    }
}
