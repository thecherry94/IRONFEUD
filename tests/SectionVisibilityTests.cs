using System;
using System.Collections.Generic;
using System.Linq;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using Xunit;

namespace IronFeud.Tests;

/// <summary>Lost sections show on the model: arms come off, torsos and legs are stripped to the frame, wreck parts appear.</summary>
public class SectionVisibilityTests
{
    // A cut of the Harrow model's part list.
    private static readonly string[] Names =
    {
        "Pelvis__None__pelvis_core", "Pelvis__None__plate_pelvis", "TorsoBase__None__twist_ring",
        "Torso__Torso__centre_core", "Torso__Torso__plate_centre", "Torso__Torso__vent_l", "Torso__Torso__lamp_0_lens",
        "Torso__TorsoLeft__side_core", "Torso__TorsoLeft__plate_side", "Torso__TorsoLeft__rail", "Torso__TorsoLeft__pauldron_core",
        "Torso__TorsoRight__side_core", "Torso__TorsoRight__plate_side",
        "ShoulderL__ArmLeft__shoulder_ball", "ShoulderL__ArmLeft__plate_upper_arm", "ElbowL__ArmLeft__forearm_core", "ElbowL__ArmLeft__fist",
        "ShoulderR__ArmRight__shoulder_ball", "ElbowR__ArmRight__cradle",
        "Torso__ArmLeft__stump_l__wreck", "Torso__ArmRight__stump_r__wreck",
        "HipL__LegLeft__hip_drum", "HipL__LegLeft__thigh_core", "HipL__LegLeft__plate_thigh", "KneeL__LegLeft__knee_cap",
        "KneeL__LegLeft__ankle_neck", "AnkleL__LegLeft__ankle_ball", "AnkleL__LegLeft__plate_foot",
        "HipR__LegRight__thigh_core", "HipR__LegRight__plate_thigh",
        "Head__Cockpit__canopy", "Head__Cockpit__canopy__wreck", "Head__Cockpit__brow", "Head__Cockpit__sill",
    };

    private static PartName Part(string name) => PartName.TryParse(name, out var p) ? p : throw new ArgumentException(name);
    private static readonly PartName[] Parts = Names.Select(n => PartName.TryParse(n, out var p) ? p : throw new ArgumentException(n)).ToArray();

    private static HashSet<string> Shown(Func<MechSection, bool> destroyed)
    {
        var shown = new HashSet<string>();
        for (int i = 0; i < Parts.Length; i++)
        {
            var p = Parts[i];
            bool twin = !p.Wreck && Parts.Any(o => o.Wreck && o.Joint == p.Joint && o.Section == p.Section && o.Name == p.Name);
            if (SectionVisibility.Visible(p, twin, destroyed)) shown.Add(Names[i]);
        }
        return shown;
    }

    private static HashSet<string> Shown(MechDamage d) => Shown(d.IsDestroyed);

    private static MechDamage Fresh() => MechDamage.Create(MechChassis.Design(MechModel.Harrow));

    private static void Destroy(MechDamage d, MechSection s)
    {
        for (int i = 0; i < 400 && !d.IsDestroyed(s); i++) d.Apply(s, 5f);
        Assert.True(d.IsDestroyed(s), $"{s} would not die");
    }

    [Fact]
    public void Pristine_ShowsEveryPart_AndNoWreck()
    {
        var shown = Shown(Fresh());
        Assert.Equal(Names.Where(n => !n.EndsWith("__wreck")).OrderBy(n => n), shown.OrderBy(n => n));
    }

    [Fact]
    public void ALostArm_ComesOffWhole_AndLeavesItsStump()
    {
        var d = Fresh();
        Destroy(d, MechSection.ArmLeft);
        var shown = Shown(d);
        Assert.DoesNotContain(shown, n => n.Contains("__ArmLeft__") && !n.EndsWith("__wreck"));
        Assert.Contains("Torso__ArmLeft__stump_l__wreck", shown);
        Assert.Contains("ShoulderR__ArmRight__shoulder_ball", shown);
        Assert.DoesNotContain("Torso__ArmRight__stump_r__wreck", shown);
        Assert.Contains("Torso__TorsoLeft__plate_side", shown);
    }

    [Fact]
    public void ALostSideTorso_StaysOnBurnt_AndTakesItsArm()
    {
        var d = Fresh();
        Destroy(d, MechSection.TorsoLeft);
        Assert.True(d.IsDestroyed(MechSection.ArmLeft), "the damage rules should take the arm with its side torso");
        var shown = Shown(d);
        Assert.Contains("Torso__TorsoLeft__side_core", shown);
        Assert.Contains("Torso__TorsoLeft__pauldron_core", shown);
        Assert.Contains("Torso__TorsoLeft__plate_side", shown); // the armour stays on, burnt: no blocks dropping off
        Assert.True(SectionVisibility.Charred(Part("Torso__TorsoLeft__plate_side"), d.IsDestroyed));
        Assert.False(SectionVisibility.Charred(Part("Torso__TorsoLeft__side_core"), d.IsDestroyed)); // the frame keeps its colour
        Assert.False(SectionVisibility.Charred(Part("Torso__TorsoRight__plate_side"), d.IsDestroyed));
        Assert.Contains("Torso__ArmLeft__stump_l__wreck", shown);
        Assert.DoesNotContain("ElbowL__ArmLeft__fist", shown);
        Assert.Contains("Torso__TorsoRight__plate_side", shown);
        Assert.Contains("Torso__Torso__plate_centre", shown);
    }

    [Fact]
    public void ALostLeg_KeepsAllItsParts_TheArmourBurnt()
    {
        var d = Fresh();
        Destroy(d, MechSection.LegLeft);
        var shown = Shown(d);
        foreach (string kept in new[] { "HipL__LegLeft__hip_drum", "HipL__LegLeft__thigh_core", "KneeL__LegLeft__ankle_neck", "AnkleL__LegLeft__ankle_ball" })
            Assert.Contains(kept, shown);
        foreach (string burnt in new[] { "HipL__LegLeft__plate_thigh", "KneeL__LegLeft__knee_cap", "AnkleL__LegLeft__plate_foot" })
        {
            Assert.Contains(burnt, shown);
            Assert.True(SectionVisibility.Charred(Part(burnt), d.IsDestroyed));
        }
        Assert.Contains("HipR__LegRight__plate_thigh", shown);
    }

    [Fact]
    public void ALostCockpit_SwapsOnlyItsGlass()
    {
        var shown = Shown(s => s == MechSection.Cockpit);
        Assert.DoesNotContain("Head__Cockpit__canopy", shown);
        Assert.Contains("Head__Cockpit__canopy__wreck", shown);
        Assert.Contains("Head__Cockpit__brow", shown);
        Assert.Contains("Head__Cockpit__sill", shown);
    }

    [Fact]
    public void EverythingLost_ThenAFreshMech_IsPristineAgain()
    {
        var all = Shown(_ => true);
        Assert.DoesNotContain(all, n => n.Contains("Arm") && !n.Contains("__wreck") && !n.StartsWith("Torso__")); // the arms are off
        Assert.Contains(all, n => n.Contains("plate_") && n.Contains("__Torso")); // torso and leg armour stays on, burnt
        Assert.Contains("Pelvis__None__plate_pelvis", all); // parts without a section never hide
        Assert.Contains("Torso__Torso__centre_core", all);
        Assert.Equal(Shown(_ => false).OrderBy(n => n), Shown(Fresh()).OrderBy(n => n));
    }

    [Theory]
    [InlineData("thigh_core", true)]
    [InlineData("knee_drum", true)]
    [InlineData("twist_ring", true)]
    [InlineData("ankle_neck", true)]
    [InlineData("plate_thigh", false)]
    [InlineData("vent", false)]
    [InlineData("core_cover", false)]
    public void Structural_GoesByTheNameEnding(string name, bool structural) => Assert.Equal(structural, SectionVisibility.Structural(name));

    [Fact]
    public void LosingASection_JoltsTheMachineAwayFromIt()
    {
        // Philipp: destroyed parts "should explode and fall off and stagger the mech and pilot a little".
        var sim = new MechSim(MechChassis.Design(MechModel.Harrow));
        for (int i = 0; i < 240; i++) sim.Step(default, 1f / 120f);
        var sec = sim.Locomotion.Secondary;
        float roll = sec.TorsoRoll.V, trauma = sec.Trauma;
        for (int i = 0; i < 400 && !sim.Damage.IsDestroyed(MechSection.ArmLeft); i++) sim.ApplyHit(MechSection.ArmLeft, 5f, new System.Numerics.Vector3(0, 0, 1));
        Assert.True(sim.Damage.IsDestroyed(MechSection.ArmLeft));
        Assert.True(sec.TorsoRoll.V > roll + 0.5f * SecondaryMotion.SectionLossRoll, "the torso should be thrown to the right, off the lost left arm");
        Assert.True(sec.Trauma > trauma + 0.3f, "the cockpit should shake");
        Assert.False(sim.Staggered && sim.Staggers > 1, "a jolt, not a chain of staggers");
    }
}
