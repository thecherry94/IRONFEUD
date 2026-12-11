using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using Xunit;

namespace IronFeud.Tests;

/// <summary>The naming contract between the Blender build scripts (art/mechkit/rig.py) and the game.</summary>
public class PartNameTests
{
    [Fact]
    public void Part_WithJointSectionAndName()
    {
        Assert.True(PartName.TryParse("Torso__TorsoLeft__plate_upper", out var p));
        Assert.Equal(PartKind.Part, p.Kind);
        Assert.Equal("Torso", p.Joint);
        Assert.Equal(MechSection.TorsoLeft, p.Section);
        Assert.Equal("plate_upper", p.Name);
        Assert.False(p.Wreck);
    }

    [Fact]
    public void WreckPart_IsFlagged()
    {
        Assert.True(PartName.TryParse("KneeL__LegLeft__cap__wreck", out var p));
        Assert.Equal(PartKind.Part, p.Kind);
        Assert.Equal("KneeL", p.Joint);
        Assert.Equal(MechSection.LegLeft, p.Section);
        Assert.Equal("cap", p.Name);
        Assert.True(p.Wreck);
    }

    [Fact]
    public void SectionNone_IsNull()
    {
        Assert.True(PartName.TryParse("Pelvis__None__drum", out var p));
        Assert.Null(p.Section);
    }

    [Fact]
    public void Markers_ParseToTheirKinds()
    {
        Assert.True(PartName.TryParse("Joint__ElbowR", out var j));
        Assert.Equal((PartKind.Joint, "ElbowR"), (j.Kind, j.Joint));

        Assert.True(PartName.TryParse("Mount__3", out var m));
        Assert.Equal((PartKind.Mount, 3), (m.Kind, m.Index));

        Assert.True(PartName.TryParse("Piston__knee_l__A", out var a));
        Assert.Equal((PartKind.Piston, "knee_l", 'A'), (a.Kind, a.Name, a.PistonEnd));
        Assert.True(PartName.TryParse("Piston__knee_l__B", out var b));
        Assert.Equal('B', b.PistonEnd);

        Assert.True(PartName.TryParse("Decal__shoulder_l", out var d));
        Assert.Equal((PartKind.Decal, "shoulder_l"), (d.Kind, d.Name));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Bogus")]
    [InlineData("Torso__Wing__x")]        // no such section
    [InlineData("Wing__Torso__x")]        // no such joint
    [InlineData("Torso__Torso__")]        // empty name
    [InlineData("Torso__Torso__Plate")]   // names are lower snake case
    [InlineData("Mount__x")]
    [InlineData("Mount__-1")]
    [InlineData("Joint__Wing")]
    [InlineData("Piston__knee_l__C")]
    [InlineData("Torso__Torso__plate__broken")]
    public void AnythingElse_IsRefused(string name) => Assert.False(PartName.TryParse(name, out _));

    [Fact]
    public void JointNames_AreTheRigDataJoints()
    {
        foreach (var joint in RigDataExporter.Build(MechChassis.Design(MechModel.Sicklefoot)).Joints)
            Assert.True(PartName.TryParse("Joint__" + joint.Name, out _), joint.Name);
    }
}
