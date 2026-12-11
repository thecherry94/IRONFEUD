using System;
using System.IO;
using System.Linq;
using System.Numerics;
using IronFeud.Logic.Mech;
using Xunit;

namespace IronFeud.Tests;

/// <summary>Runs only with IRONFEUD_RIGEXPORT=1: rewrites art/rigdata/*.json from the chassis data.</summary>
public sealed class RigExportFactAttribute : FactAttribute
{
    public RigExportFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_RIGEXPORT") != "1") Skip = "set IRONFEUD_RIGEXPORT=1 to rewrite art/rigdata";
    }
}

/// <summary>
/// The rig data the Blender build scripts model against (art/rigdata/*.json): joints, mounts and poses from the real
/// solver, in true metres and Godot axes. Regenerate with
/// IRONFEUD_RIGEXPORT=1 dotnet test tests/ --filter RigData
/// </summary>
public class RigDataTests
{
    private static readonly string[] Plantigrade =
    {
        "Pelvis", "LegRootL", "HipL", "KneeL", "AnkleL", "LegRootR", "HipR", "KneeR", "AnkleR",
        "TorsoBase", "Torso", "Head", "ShoulderL", "ElbowL", "ShoulderR", "ElbowR",
    };

    private static readonly MechModel[] Models =
    {
        MechModel.Bascinet, MechModel.Sicklefoot, MechModel.Bodkin, MechModel.Brigandine, MechModel.Harrow, MechModel.Barbican,
    };

    public static TheoryData<MechModel> Designs
    {
        get
        {
            var data = new TheoryData<MechModel>();
            foreach (var m in Models) data.Add(m);
            return data;
        }
    }

    private static RigData Harrow() => RigDataExporter.Build(MechChassis.Design(MechModel.Harrow));

    private static Vector3 Pos(RigData d, string pose, string joint) => d.Poses[pose].Joints[joint].Pos;

    [Fact]
    public void Build_Harrow_HasEveryRigJoint_AndNoHock()
    {
        var d = Harrow();
        Assert.Equal(Plantigrade.OrderBy(n => n), d.Joints.Select(j => j.Name).OrderBy(n => n));
        Assert.Equal("plantigrade", d.Legs);
        Assert.Equal("Harrow", d.Model);
        Assert.Equal("Heavy", d.Class);

        var s = RigDataExporter.Build(MechChassis.Design(MechModel.Sicklefoot));
        Assert.Equal("digitigrade", s.Legs);
        Assert.Contains(s.Joints, j => j.Name == "HockL" && j.Parent == "KneeL");
        Assert.Contains(s.Joints, j => j.Name == "AnkleR" && j.Parent == "HockR");
    }

    [Fact]
    public void Build_EveryPose_HasEveryJoint_AndTheEightSections()
    {
        var d = Harrow();
        string[] poses = { "stand", "walk_l", "walk_r", "run_l", "run_r", "twist_l", "twist_r", "aim_up", "aim_down", "crouch" };
        Assert.Equal(poses.OrderBy(n => n), d.Poses.Keys.OrderBy(n => n));
        foreach (var p in d.Poses.Values)
        {
            Assert.Equal(d.Joints.Count, p.Joints.Count);
            Assert.Equal(8, p.Spheres.Count);
        }
    }

    [Fact]
    public void Build_StandPose_MatchesTheRigHierarchy()
    {
        var c = MechChassis.Design(MechModel.Harrow);
        var d = RigDataExporter.Build(c);
        Assert.Equal(c.L1, Vector3.Distance(Pos(d, "stand", "HipL"), Pos(d, "stand", "KneeL")), 3);
        Assert.Equal(c.L2, Vector3.Distance(Pos(d, "stand", "KneeL"), Pos(d, "stand", "AnkleL")), 3);
        Assert.InRange(Pos(d, "stand", "Pelvis").Y, c.HipHeight - 0.3f * c.Scale, c.HipHeight + 0.05f);
        Assert.Equal(c.AnkleHeight, Pos(d, "stand", "AnkleL").Y, 1);
        var q = d.Poses["stand"].Joints["Pelvis"].Rot;
        Assert.True(MathF.Abs(q.W) > 0.99f, $"pelvis rotation {q}");
        // The body stands on the origin.
        Assert.InRange(Pos(d, "stand", "Pelvis").X, -0.3f, 0.3f);
        Assert.InRange(Pos(d, "stand", "Pelvis").Z, -0.3f, 0.3f);
    }

    [Fact]
    public void Build_Mounts_MatchMountAnchor()
    {
        var c = MechChassis.Design(MechModel.Harrow);
        var d = RigDataExporter.Build(c);
        Assert.Equal(c.Loadout.Length, d.Mounts.Count);
        for (int i = 0; i < c.Loadout.Length; i++)
        {
            var m = d.Mounts[i];
            Assert.Equal(i, m.Index);
            Assert.Equal(c.Loadout[i].At.ToString(), m.Hardpoint);
            Assert.Equal(0f, Vector3.Distance(c.MountAnchor(i), m.Pos), 3);
            string joint = c.Loadout[i].At switch { Hardpoint.RightArm => "ElbowR", Hardpoint.LeftArm => "ElbowL", _ => "Torso" };
            Assert.Equal(joint, m.Joint);
            Assert.Matches("^[a-z]+(_[a-z]+)*$", m.Weapon);
        }
    }

    [Fact]
    public void Build_Forward_IsMinusZ_AndLeftIsMinusX()
    {
        var d = Harrow();
        Assert.True(Pos(d, "stand", "ElbowL").X < -1f, "left elbow should be on -X");
        Assert.True(Pos(d, "stand", "ElbowR").X > 1f, "right elbow should be on +X");
        // The cockpit sits ahead of the torso joint, and a swinging foot is carried ahead of the planted one.
        Assert.True(Pos(d, "stand", "Head").Z < Pos(d, "stand", "Torso").Z, "head should be forward (-Z) of the torso");
        Assert.True(Pos(d, "walk_l", "AnkleL").Y > Pos(d, "walk_l", "AnkleR").Y, "walk_l: the left foot is the lifted one");
        Assert.True(Pos(d, "walk_r", "AnkleR").Y > Pos(d, "walk_r", "AnkleL").Y, "walk_r: the right foot is the lifted one");
    }

    [Fact]
    public void Build_TwistPoses_ReachTwistMax()
    {
        var c = MechChassis.Design(MechModel.Harrow);
        var d = RigDataExporter.Build(c);
        float Yaw(string pose)
        {
            Vector3 fwd = Vector3.Transform(-Vector3.UnitZ, d.Poses[pose].Joints["Torso"].Rot);
            return MathF.Atan2(-fwd.X, -fwd.Z);
        }
        Assert.InRange(Yaw("twist_l"), c.TwistMax - 0.05f, c.TwistMax + 0.05f);  // + = left
        Assert.InRange(Yaw("twist_r"), -c.TwistMax - 0.05f, -c.TwistMax + 0.05f);
        Assert.InRange(Yaw("stand"), -0.05f, 0.05f);
    }

    [Fact]
    public void ToJson_IsDeterministic_AndRoundsNumbers()
    {
        string a = RigDataExporter.ToJson(Harrow()), b = RigDataExporter.ToJson(Harrow());
        Assert.Equal(a, b);
        Assert.Contains("\"model\": \"Harrow\"", a);
        Assert.DoesNotMatch(@"\d\.\d{5,}", a);
    }

    private static string RigDataDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "IRONFEUD.sln"))) dir = dir.Parent;
        Assert.True(dir != null, "IRONFEUD.sln not found above the test assembly");
        return Path.Combine(dir!.FullName, "art", "rigdata");
    }

    private static string FileName(MechModel model) => model.ToString().ToLowerInvariant() + ".json";

    [Theory]
    [MemberData(nameof(Designs))]
    public void CommittedRigData_IsCurrent(MechModel model)
    {
        string path = Path.Combine(RigDataDir(), FileName(model));
        const string hint = "run IRONFEUD_RIGEXPORT=1 dotnet test tests/ --filter RigData";
        Assert.True(File.Exists(path), $"{path} is missing: {hint}");
        string expected = RigDataExporter.ToJson(RigDataExporter.Build(MechChassis.Design(model)));
        Assert.True(expected == File.ReadAllText(path), $"art/rigdata/{FileName(model)} is stale against MechChassis ({model}): {hint}");
    }

    [Fact]
    public void WeaponsJson_ListsEveryWeaponWithItsSize()
    {
        string json = RigDataExporter.WeaponsToJson();
        Assert.Contains("\"heavy_cannon\": { \"kind\": \"Projectile\", \"length\": 3.9, \"caliber\": 0.38, \"barrels\": 1, \"guided\": false }", json);
        Assert.Contains("\"arc_missiles\": { \"kind\": \"Missile\", \"length\": 1.6, \"caliber\": 0.7, \"barrels\": 10, \"guided\": true }", json);
        // Every weapon a chassis mounts is in the file.
        foreach (var model in Models)
            foreach (var mount in RigDataExporter.Build(MechChassis.Design(model)).Mounts)
                Assert.Contains($"\"{mount.Weapon}\": {{", json);
        Assert.Equal(json, RigDataExporter.WeaponsToJson());
    }

    [Fact]
    public void CommittedWeaponsJson_IsCurrent()
    {
        string path = Path.Combine(RigDataDir(), "weapons.json");
        Assert.True(File.Exists(path) && File.ReadAllText(path) == RigDataExporter.WeaponsToJson(),
            "art/rigdata/weapons.json is stale against WeaponSpec: run IRONFEUD_RIGEXPORT=1 dotnet test tests/ --filter RigData");
    }

    [RigExportFact]
    public void WriteRigData()
    {
        string dir = RigDataDir();
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "weapons.json"), RigDataExporter.WeaponsToJson());
        foreach (var model in Models)
            File.WriteAllText(Path.Combine(dir, FileName(model)), RigDataExporter.ToJson(RigDataExporter.Build(MechChassis.Design(model))));
    }
}
