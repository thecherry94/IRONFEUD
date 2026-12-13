using System;
using IronFeud.Logic.Core;

namespace IronFeud.Logic.Mech;

/// <summary>
/// Spring-driven secondary motion and trauma ("jank") shake.
/// Angle semantics: pitch + = nose/forearm down, roll + = lean right, yaw + = left.
/// <see cref="MechPoseSolver"/> converts these to Godot Euler angles.
/// </summary>
public sealed class SecondaryMotion
{
    public readonly Spring BounceY, TorsoYaw, TorsoRoll, TorsoPitch;

    /// <summary>Shoulder pitch springs, index 0 = left, 1 = right (same order as legs).</summary>
    public readonly Spring[] Arms, Elbows;

    /// <summary>0..1, decays 1.6/s. Drives the high-frequency shake.</summary>
    public float Trauma;

    private readonly DeterministicRng _rng;

    /// <param name="size">The machine's size relative to the medium reference (<see cref="MechChassis.Scale"/>). The
    /// frequencies are the medium's, times 1/sqrt(size): a pendulum's, so an assault sways slower and a light quicker.
    /// The running cadence scales the same way (Froude), so no class runs its torso spring at resonance.</param>
    public SecondaryMotion(uint seed, float size = 1f)
    {
        _rng = new DeterministicRng(seed);
        float k = 1f / MathF.Sqrt(size);
        BounceY = new Spring(3.0f * k, 0.22f);
        // Damped well past the others: the stride drives this one near its own frequency (a walking assault swung
        // its torso 17 degrees at 0.35), and a lightly damped arm keeps swinging like a pendulum between steps.
        TorsoYaw = new Spring(1.4f * k, 0.55f);
        TorsoRoll = new Spring(1.5f * k, 0.30f);
        TorsoPitch = new Spring(1.7f * k, 0.28f);
        Arms = new[] { new Spring(1.1f * k, 0.4f), new Spring(1.1f * k, 0.4f) };
        Elbows = new[] { new Spring(2.3f * k, 0.18f), new Spring(2.3f * k, 0.18f) };
    }

    public void Step(BodyState body, GaitController gait, MechChassis t, float h)
    {
        float p = gait.Phase, g = gait.G;
        float c0 = MathF.Cos(MathUtil.Tau * p);
        float cs = MathF.Cos(MathUtil.Tau * (p - 0.31f));
        float spF = MathF.Abs(body.V) / t.VMax;

        // The walking torso swings with the stride; the swing fades into the run like the hip sway, because at a
        // running cadence (1.5-2 Hz) it drove this 1.4 Hz spring at resonance: ±7° of torso yaw on a running medium.
        TorsoYaw.Step(0.13f * t.Sway * t.TorsoSwing * g * c0 * (1f - 0.75f * gait.Run), h);
        TorsoRoll.Step(-0.05f * t.Sway * t.TorsoSwing * g * cs + 0.18f * body.Omega * spF, h);
        // Lean against acceleration, capped: at genre speeds (10 m/s² braking) the prototype's 0.06·acc pitched the
        // torso by over 30° and the spring rocked it like a pendulum on every hill.
        float accLean = MathUtil.Clamp(0.06f * body.Acc, -0.1f, 0.1f);
        TorsoPitch.Step(0.05f + 0.02f * t.Bob * g * MathF.Cos(MathUtil.Tau * (2f * p - 0.1f)) - accLean, h);
        // Arms swing against the stride. 0.14 (the prototype's) read as a strolling man's arms on a war machine.
        Arms[0].Step(0.1f * t.ArmSwing * t.Sway * g * c0, h);
        Arms[1].Step(-0.1f * t.ArmSwing * t.Sway * g * c0, h);
        Elbows[0].Step(0f, h);
        Elbows[1].Step(0f, h);
        BounceY.Step(0f, h);
        Trauma = MathF.Max(0f, Trauma - h * 1.6f);
    }

    /// <summary>Wreck: everything relaxes to rest except the torso, which slumps forward.</summary>
    /// <param name="slump">Forward pitch the torso sags to, radians.</param>
    public void StepCollapsed(float h, float slump = 0.45f)
    {
        BounceY.Step(0f, h);
        TorsoYaw.Step(0f, h);
        TorsoRoll.Step(0f, h);
        TorsoPitch.Step(0f, h);
        for (int i = 0; i < 2; i++)
        {
            Arms[i].Step(0f, h);
            Elbows[i].Step(0f, h);
        }
        TorsoPitch.X = MathUtil.Lerp(TorsoPitch.X, slump, h * 1.5f);
        Trauma = MathF.Max(0f, Trauma - h * 1.6f);
    }

    /// <summary>A hit shakes the torso proportionally to damage.</summary>
    public void ApplyHit(float damage)
    {
        AddTrauma(damage * 0.03f);
        TorsoPitch.V += (_rng.NextFloat() - 0.5f) * damage * 0.05f;
        TorsoRoll.V += (_rng.NextFloat() - 0.5f) * damage * 0.05f;
    }

    /// <summary>
    /// A section blows off: the machine lurches away from the blast (rolled off the lost side, rocked back from a
    /// frontal hit) and the cockpit is shaken hard. A jolt on the springs, not a stagger: the pilot keeps control.
    /// </summary>
    public void ApplySectionLoss(Damage.MechSection lost, bool fromFront)
    {
        float side = lost switch
        {
            Damage.MechSection.ArmLeft or Damage.MechSection.TorsoLeft or Damage.MechSection.LegLeft => 1f, // roll + = lean right
            Damage.MechSection.ArmRight or Damage.MechSection.TorsoRight or Damage.MechSection.LegRight => -1f,
            _ => 0f,
        };
        TorsoRoll.V += SectionLossRoll * side;
        TorsoPitch.V += fromFront ? -SectionLossPitch : SectionLossPitch;
        TorsoYaw.V += 0.5f * SectionLossRoll * side;
        AddTrauma(0.8f);
    }

    public const float SectionLossRoll = 1.1f, SectionLossPitch = 0.9f;

    /// <summary>Signed random number in [-0.5, 0.5) from this mech's stream.</summary>
    public float RandomSigned() => _rng.NextFloat() - 0.5f;

    /// <summary>The "weight": kick every spring when a foot lands. <paramref name="scale"/> = chassis scale (the bounce is in metres).</summary>
    /// <param name="torsoSwing">The chassis' <see cref="MechChassis.TorsoSwing"/>: scales the roll kick.</param>
    /// <param name="armKick">The chassis' <see cref="MechChassis.ArmKick"/>: scales the kick into the arm springs.</param>
    public void ApplyFootfall(in Footfall f, int side, float v, float scale = 1f, float torsoSwing = 1f, float armKick = 1f)
    {
        float k = f.Strength;
        BounceY.V -= 2.4f * scale * k;
        TorsoPitch.V += 0.55f * k * (v < 0f ? -1f : 1f);
        TorsoRoll.V += -side * 0.35f * k * torsoSwing;
        Arms[0].V += 0.8f * k * armKick;
        Arms[1].V += 0.8f * k * armKick;
        Elbows[0].V += 1.6f * k * armKick * _rng.Range(0.7f, 1.3f);
        Elbows[1].V += 1.6f * k * armKick * _rng.Range(0.7f, 1.3f);
        AddTrauma(0.55f * k);
    }

    public void AddTrauma(float amount) => Trauma = MathF.Min(1f, Trauma + amount);

    /// <summary>Signed shake value: trauma² · two incommensurate sines.</summary>
    public float Jank(float time, MechChassis t) =>
        Trauma * Trauma * t.Jank * (0.6f * MathF.Sin(time * 53.1f) + 0.4f * MathF.Sin(time * 97.3f + 1.7f));
}
