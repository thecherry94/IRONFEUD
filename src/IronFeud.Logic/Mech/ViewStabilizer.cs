using System;
using System.Numerics;

namespace IronFeud.Logic.Mech;

/// <summary>
/// Follows a value smoothly with no lag on a steady ramp (an alpha-beta tracker, critically damped): a camera's
/// height over ground that climbs and falls under a running mech. A plain low-pass would sink it into every slope.
/// </summary>
public struct RampFilter
{
    private float _y, _v;
    private bool _set;

    public float Step(float raw, float omega, float dt)
    {
        if (!_set)
        {
            _y = raw;
            _v = 0f;
            _set = true;
            return raw;
        }
        float theta = MathF.Exp(-omega * dt), predicted = _y + _v * dt, residual = raw - predicted;
        _y = predicted + (1f - theta * theta) * residual;
        _v += (1f - theta) * (1f - theta) * residual / dt;
        return _y;
    }

    public void Reset() => _set = false;
}

/// <summary>
/// Where a pilot's camera sits, given where its mount really is: the mech's motion with most of the stride taken
/// out. The body's path over the ground is followed as it is (horizontally) and through a <see cref="RampFilter"/>
/// (height); of the mount's own motion on top of that (bob, sway, lean, footfall jolts) only the share
/// <see cref="Bob"/> gets through, the rest is its slow average. Cosmetic: nothing in the simulation reads it.
/// </summary>
public sealed class ViewStabilizer
{
    /// <summary>How fast the height follows the ground, 1/s.</summary>
    public float HeightFollow = 4f;

    /// <summary>How fast the mount's average place over the body is followed, 1/s.</summary>
    public float OffsetFollow = 2f;

    /// <summary>Share of the stride's motion that reaches the camera (0 = glides, 1 = bolted to the mount).</summary>
    public float Bob = 0.25f;

    private RampFilter _height;
    private Vector3 _mean;
    private bool _set;

    public void Reset()
    {
        _height.Reset();
        _set = false;
    }

    /// <param name="anchor">The body's position on the ground (its path).</param>
    /// <param name="mount">The raw camera mount (the head, or the anchor itself for a camera that only follows the path).</param>
    /// <param name="yaw">Heading of the frame the mount rides in (the torso's), so a twist does not read as motion.</param>
    public Vector3 Step(Vector3 anchor, Vector3 mount, float yaw, float dt)
    {
        float y = _height.Step(anchor.Y, HeightFollow, dt);
        Vector3 local = Vector3.Transform(mount - anchor, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -yaw));
        if (!_set)
        {
            _mean = local;
            _set = true;
        }
        _mean = Vector3.Lerp(_mean, local, 1f - MathF.Exp(-OffsetFollow * dt));
        Vector3 offset = Vector3.Transform(_mean + (local - _mean) * Bob, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
        return new Vector3(anchor.X, y, anchor.Z) + offset;
    }
}
