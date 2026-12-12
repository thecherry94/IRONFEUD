using System;
using System.Numerics;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using Xunit;

namespace IronFeud.Tests;

/// <summary>
/// How much the upper body moves with the gait. Pins Philipp's note on the redesigned Harrow ("the torso and arm
/// shake is maybe a little bit too intense. Kinda looks like a drunk man walking home", 2026-12-11): its taller torso
/// and long gun arm turned the same spring angles into 0.76 m of shoulder sway and a 23° arm swing.
/// </summary>
public class MotionTests
{
    private const float H = 1f / 120f;

    /// <summary>Peak-to-peak upper-body motion over 8 s at a steady throttle on flat ground.</summary>
    private static (float TorsoYawDeg, float ArmDeg, float ElbowDeg, float ShoulderSway, float Bob) Measure(MechChassis c, float throttle)
    {
        var m = new MechLocomotion(c);
        var input = new MechInput { Throttle = throttle };
        for (int i = 0; i < 120 * 10; i++) m.Step(input, H);
        float[] lo = { 9f, 9f, 9f, 99f, 99f }, hi = { -9f, -9f, -9f, -99f, -99f };
        for (int i = 0; i < 120 * 8; i++)
        {
            m.Step(input, H);
            var p = m.Pose;
            Quaternion unturn = Rot.Y(-m.Body.Psi);
            Vector3 shoulder = Vector3.Transform(p.TorsoWorldPosition + Vector3.Transform(c.ShoulderOffset, p.TorsoWorldRotation) - m.Body.Position, unturn);
            float[] v = { m.Secondary.TorsoYaw.X, m.Secondary.Arms[1].X, m.Secondary.Elbows[1].X, shoulder.X, p.PelvisPosition.Y };
            for (int k = 0; k < v.Length; k++) { lo[k] = MathF.Min(lo[k], v[k]); hi[k] = MathF.Max(hi[k], v[k]); }
        }
        const float deg = 180f / MathF.PI;
        return ((hi[0] - lo[0]) * deg, (hi[1] - lo[1]) * deg, (hi[2] - lo[2]) * deg, hi[3] - lo[3], hi[4] - lo[4]);
    }

    [Theory]
    [InlineData(0.3f)]
    [InlineData(0.6f)]
    [InlineData(1f)]
    public void Harrow_CarriesItsGunSteadily(float throttle)
    {
        var m = Measure(MechChassis.Design(MechModel.Harrow), throttle);
        string what = $"Harrow at throttle {throttle}";
        // A gun platform: the shoulders sway less than half a metre, the gun arm does not swing like a walker's arm.
        Assert.True(m.ShoulderSway < 0.5f, $"{what}: shoulders sway {m.ShoulderSway:0.00} m");
        Assert.True(m.ArmDeg < 8f, $"{what}: the gun arm swings {m.ArmDeg:0.0} deg");
        Assert.True(m.TorsoYawDeg < 7f, $"{what}: the torso yaws {m.TorsoYawDeg:0.0} deg");
        // ...but it is still a walking machine: every step shudders through the arms and the hips still rise and fall.
        Assert.True(m.ArmDeg > 1.5f, $"{what}: the arm is frozen ({m.ArmDeg:0.0} deg)");
        Assert.True(m.ElbowDeg > 2f, $"{what}: the forearm is frozen ({m.ElbowDeg:0.0} deg)");
        Assert.True(m.Bob > 0.25f, $"{what}: no bob ({m.Bob:0.00} m)");
    }

    private static (float TorsoYawDeg, float ArmDeg, float ElbowDeg, float ShoulderSway, float Bob) Walk(MechModel model, out MechChassis c)
    {
        // A walk for each: just under the speed where its gait starts to blend into a run (a light at 30 % throttle
        // is already running, and the torso swing fades with the run).
        c = MechChassis.Design(model);
        return Measure(c, 0.8f * c.RunStartSpeed / c.VMax);
    }

    [Fact]
    public void HeavierClasses_CarryThemselvesSteadier_AndNoneIsFrozen()
    {
        var medium = Walk(MechModel.Bascinet, out _);
        var heavy = Walk(MechModel.Harrow, out _);
        Assert.True(heavy.TorsoYawDeg < medium.TorsoYawDeg - 0.5f, $"heavy {heavy.TorsoYawDeg:0.0} deg vs medium {medium.TorsoYawDeg:0.0}");
        foreach (var model in new[] { MechModel.Sicklefoot, MechModel.Bodkin, MechModel.Bascinet, MechModel.Brigandine, MechModel.Harrow, MechModel.Barbican, MechModel.Pavise })
        {
            var walk = Walk(model, out var c);
            Assert.True(walk.TorsoYawDeg > 3f, $"{model}: the torso barely moves ({walk.TorsoYawDeg:0.0} deg)");
            Assert.True(walk.TorsoYawDeg < 9f, $"{model}: the torso swings {walk.TorsoYawDeg:0.0} deg");
            Assert.True(walk.ArmDeg < 14f, $"{model}: the arms swing {walk.ArmDeg:0.0} deg");
            Assert.True(walk.Bob > 0.025f * c.HipHeight, $"{model}: no bob ({walk.Bob:0.00} m at a hip height of {c.HipHeight:0.0} m)");
        }
        // The medium reference at 30 % throttle was 11.2 and 19.1 degrees: about half now, not stiff.
        var reference = Measure(MechChassis.Design(MechModel.Bascinet), 0.3f);
        Assert.InRange(reference.TorsoYawDeg, 5f, 8f);
        Assert.InRange(reference.ArmDeg, 6f, 12f);
        // The walking assault once swung its torso 17.6 degrees at 60 % throttle (the stride drove the spring near
        // its own frequency).
        Assert.True(Measure(MechChassis.Design(MechModel.Barbican), 0.6f).TorsoYawDeg < 9f);
    }
}
