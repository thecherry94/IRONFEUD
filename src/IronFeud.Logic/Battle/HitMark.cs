using System;
using System.Numerics;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Logic.Mech.Weapons;

namespace IronFeud.Logic.Battle;

/// <summary>What a hit leaves on the armour.</summary>
public enum MarkKind
{
    /// <summary>A beam's burn: molten metal that glows and cools to a scorch.</summary>
    Melt,

    /// <summary>A flame's soot: no glow, no crater.</summary>
    Soot,

    /// <summary>A round's impact hole with bare metal around it.</summary>
    Hole,

    /// <summary>A warhead's blast: a crater in a wide burn.</summary>
    Blast,
}

/// <summary>
/// A hit as the view needs it to mark the armour (<see cref="BattleSim.Scarred"/>): where, from which direction, and
/// what kind of scar the weapon leaves. Purely cosmetic: nothing in the simulation reads it.
/// </summary>
public readonly record struct HitMark(Vector3 Point, Vector3 Travel, MechSection Section, MarkKind Kind, float Size, float Heat)
{
    /// <summary>The longest a mark stays hot (seconds to cool to a tenth) for the hottest weapon.</summary>
    public const float CoolTime = 9f;

    /// <summary>
    /// The scar of a weapon: its kind, its diameter in metres and how hot it is left (0 cold .. 1 white hot).
    /// Beams melt (a heavy laser a wider, hotter track than a small one), flames soot, rounds punch a hole a few
    /// calibres wide (a particle bolt's is molten), warheads blast a crater by their damage.
    /// </summary>
    public static (MarkKind Kind, float Size, float Heat) Of(WeaponSpec? spec)
    {
        if (spec == null) return (MarkKind.Hole, 0.4f, 0f);
        switch (spec.Kind)
        {
            case WeaponKind.Beam when spec.Flame:
                return (MarkKind.Soot, 1.4f, 0f);
            case WeaponKind.Beam:
                // Damage 7 (small laser) .. 32 (heavy laser).
                float power = Math.Clamp((spec.Damage - 7f) / 25f, 0f, 1f);
                return (MarkKind.Melt, 0.45f + 0.45f * power, 0.6f + 0.4f * power);
            case WeaponKind.Missile:
                return (MarkKind.Blast, Math.Clamp(0.9f + 0.02f * spec.Damage, 0.9f, 1.8f), 0.25f);
            default:
                float size = Math.Clamp(0.25f + 2.2f * spec.Caliber, 0.3f, 1.6f);
                // A charged bolt (no ammunition, sensors scrambled) melts its way in.
                bool energy = !spec.UsesAmmo;
                return (energy ? MarkKind.Melt : MarkKind.Hole, size, energy ? 1f : spec.HeatToTarget > 0f ? 0.35f : 0f);
        }
    }

    /// <summary>How hot a mark still is after <paramref name="age"/> seconds: an exponential, a tenth left after <see cref="CoolTime"/>.</summary>
    public static float HeatAfter(float heat, float age) => heat <= 0f ? 0f : heat * MathF.Pow(0.1f, MathF.Max(0f, age) / CoolTime);
}
