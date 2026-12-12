using System;
using IronFeud.Logic.Mech.Damage;

namespace IronFeud.Logic.Mech;

/// <summary>
/// Which parts of a mech model show, given the sections it has lost (the model's parts carry their section in their
/// name: <see cref="PartName"/>). Damage must read at a glance:
/// <list type="bullet">
/// <item>an arm comes off whole; its stump (a wreck part) appears;</item>
/// <item>a torso section or a leg is stripped to its frame: only structural parts stay (<see cref="Structural"/>),
/// the armour and everything bolted to it goes;</item>
/// <item>the cockpit is glass over the torso's frame: only a part with a wreck twin is swapped for it;</item>
/// <item>anywhere, a part with a wreck twin gives way to that twin.</item>
/// </list>
/// </summary>
public static class SectionVisibility
{
    private static readonly string[] Frame = { "_core", "_drum", "_ball", "_neck", "_ring", "_frame" };

    /// <summary>The frame and joints of the machine, by the part's name: what is left when the armour is shot away.</summary>
    public static bool Structural(string name)
    {
        foreach (string end in Frame) if (name.EndsWith(end, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <param name="hasWreckTwin">The model has a wreck part of the same joint, section and name.</param>
    public static bool Visible(in PartName part, bool hasWreckTwin, Func<MechSection, bool> destroyed)
    {
        if (part.Section is not { } section) return !part.Wreck;
        bool gone = destroyed(section);
        if (part.Wreck) return gone;
        if (!gone) return true;
        if (hasWreckTwin) return false;
        return section switch
        {
            MechSection.ArmLeft or MechSection.ArmRight => false,
            MechSection.Cockpit => true,
            _ => Structural(part.Name),
        };
    }
}
