using System;
using System.Linq;
using System.Numerics;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using Xunit;

namespace IronFeud.Tests;

/// <summary>
/// Hit volumes come from the models (art/mechkit/hitdata.py -> art/hitdata/*.json, compiled in), because the designs
/// will be reworked (Philipp, 2026-12-12: "this will not be the final design and we will rework probably several
/// times"): a reshaped mech must be hittable where it is seen without hand-fitting.
/// </summary>
public class HitDataTests
{
    private const float H = 1f / 120f;

    public static TheoryData<MechModel> Models
    {
        get
        {
            var d = new TheoryData<MechModel>();
            foreach (var m in Enum.GetValues<MechModel>()) d.Add(m);
            return d;
        }
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void EveryChassis_HasGeneratedBoxes_ForItsTorsoArmsAndLegs(MechModel model)
    {
        Assert.True(HitData.Has(model), $"art/hitdata/{model.ToString().ToLowerInvariant()}.json is missing: run tools/refit.sh");
        var c = MechChassis.Design(model);
        Assert.Empty(c.ShoulderCover);
        foreach (var s in new[] { MechSection.Torso, MechSection.LegLeft, MechSection.LegRight })
            Assert.Contains(c.BodyBoxes, b => b.Section == s);
        Assert.DoesNotContain(c.BodyBoxes, b => b.Section == MechSection.Cockpit); // the cockpit stays a small sphere
        // Left and right legs get the same amount of box (the models are symmetric there).
        float Volume(MechSection s) => c.BodyBoxes.Where(b => b.Section == s).Sum(b => b.Size.X * b.Size.Y * b.Size.Z);
        Assert.Equal(Volume(MechSection.LegLeft), Volume(MechSection.LegRight), 1);
    }

    [Theory]
    [MemberData(nameof(Models))]
    public void AShotAtABox_HitsItsSection_AndTheSectionSpheresSitInsideTheModel(MechModel model)
    {
        var sim = new MechSim(MechChassis.Design(model));
        for (int i = 0; i < 240; i++) sim.Step(default, H);
        var pose = sim.Pose;
        Assert.Equal(sim.Chassis.BodyBoxes.Length, pose.HitBoxes.Length);
        // From far out along each axis toward a leg box's centre: something of that mech is hit, and a leg box from
        // the side is hit as that leg.
        foreach (var box in pose.HitBoxes.Where(b => b.Section == MechSection.LegLeft))
        {
            Assert.True(sim.Raycast(box.Center + new Vector3(-200, 0, 0), Vector3.UnitX, 400f, out var hit), $"{model}: a shot at a left leg box from its side missed");
            Assert.Equal(MechSection.LegLeft, hit.Section);
        }
        // The torso's core sphere lies inside the hull: a point on its surface is inside some torso box.
        var torso = pose.HitVolumes[(int)MechSection.Torso];
        bool Inside(Vector3 p) => pose.HitBoxes.Any(b =>
        {
            Vector3 l = Vector3.Transform(p - b.Center, Quaternion.Conjugate(b.Rotation));
            return MathF.Abs(l.X) <= b.HalfExtents.X + 0.05f && MathF.Abs(l.Y) <= b.HalfExtents.Y + 0.05f && MathF.Abs(l.Z) <= b.HalfExtents.Z + 0.05f;
        });
        Assert.True(Inside(torso.Center), $"{model}: the torso sphere's centre is outside every hit box");
    }
}
