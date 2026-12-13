using System;
using System.Numerics;
using IronFeud.Logic.Core;

namespace IronFeud.Logic.Mech;

/// <summary>How a chassis' hull meets the ground when it goes over, from its fitted body boxes.</summary>
public static class WreckShape
{
    /// <summary>
    /// Height of the torso's lowest point over the ground under it, for a body tipped by <paramref name="fall"/>
    /// about <paramref name="pivot"/> (the point between its feet): the corners of the torso's body boxes, turned
    /// with the torso and the fall. Negative = in the ground. What touches first decides how the wreck lies: a
    /// long-nosed mech falling on its face comes to rest on the nose, a wide one on a shoulder; nothing is assumed
    /// to lie flat. A chassis without boxes uses its torso sphere.
    /// </summary>
    /// <param name="torsoYaw">World heading of the torso (legs plus twist).</param>
    /// <param name="drop">How far the hips have sunk (the slump).</param>
    public static float Clearance(MechChassis c, Quaternion fall, Vector3 pivot, float torsoYaw, float drop, IGround? ground)
    {
        var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, torsoYaw);
        var origin = new Vector3(0f, c.HipHeight + c.TorsoBaseY + c.TorsoY - drop, 0f);
        float lowest = float.MaxValue;
        bool any = false;
        foreach (var b in c.BodyBoxes)
        {
            if (b.Joint != BodyJoint.Torso) continue;
            any = true;
            for (int k = 0; k < 8; k++)
            {
                var corner = b.Center + 0.5f * new Vector3((k & 1) == 0 ? -b.Size.X : b.Size.X, (k & 2) == 0 ? -b.Size.Y : b.Size.Y, (k & 4) == 0 ? -b.Size.Z : b.Size.Z);
                Vector3 p = pivot + Vector3.Transform(origin + Vector3.Transform(corner, yaw), fall);
                lowest = MathF.Min(lowest, p.Y - ground.HeightAt(p.X, p.Z));
            }
        }
        if (any) return lowest;
        Vector3 centre = pivot + Vector3.Transform(origin + Vector3.Transform(c.TorsoHitOffset, yaw), fall);
        return centre.Y - c.TorsoHitRadius - ground.HeightAt(centre.X, centre.Z);
    }
}
