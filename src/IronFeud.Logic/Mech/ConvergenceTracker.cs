using System;

namespace IronFeud.Logic.Mech;

/// <summary>
/// The distance a pilot's guns converge at, from what the aim ray reaches each tick. The raw distance jumps: over
/// rough ground the ray clips a crest at 50 m one moment and the horizon the next, and beside a target it slides
/// off the mech onto ground far behind it. Guns that chase every jump twitch, and (the camera not sitting in the
/// gun line) shoot past the target the dot is next to. So: it closes in fast and lets go slowly, in proportion to
/// the distance, and an enemy close to the ray holds it at that enemy's range.
/// </summary>
public sealed class ConvergenceTracker
{
    /// <summary>How fast it follows a nearer / a farther distance, 1/s (on the logarithm of the distance).</summary>
    public float InRate = 8f, OutRate = 1.2f;

    /// <summary>An enemy this close to the aim ray holds the convergence: at least this angle, or this many of its torso radii.</summary>
    public const float HoldAngle = 0.035f, HoldRadii = 2f;

    public float Distance { get; private set; } = 200f;

    /// <param name="raw">What the aim ray reaches (geometry or a mech), metres.</param>
    /// <param name="held">Range of the nearest enemy close to the ray (see <see cref="Holds"/>), or 0 for none.</param>
    public float Step(float raw, float held, float dt)
    {
        // The ray passing just beside a target, or over it onto the ground behind: the guns stay on the target's range.
        float want = held > 0f && held < raw ? held : raw;
        bool onTarget = held > 0f && held <= raw;
        float rate = want < Distance || onTarget ? InRate : OutRate;
        Distance *= MathF.Exp((1f - MathF.Exp(-rate * dt)) * MathF.Log(MathF.Max(1f, want) / Distance));
        return Distance;
    }

    /// <summary>Is something of radius <paramref name="radius"/> at <paramref name="distance"/>, <paramref name="angle"/> off the ray, close enough to hold the convergence?</summary>
    public static bool Holds(float angle, float distance, float radius) =>
        angle < MathF.Max(HoldAngle, MathF.Atan2(HoldRadii * radius, MathF.Max(1f, distance)));
}
