using System;
using System.Numerics;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using Xunit;

namespace IronFeud.Tests;

public class ViewStabilizerTests
{
    private const float H = 1f / 120f;

    [Fact]
    public void ARampFilter_FollowsASteadyClimbWithoutLag_AndFlattensARipple()
    {
        var climb = new RampFilter();
        float y = 0f;
        for (int i = 0; i < 6 * 120; i++) y = climb.Step(10f * i * H, 2f, H);
        Assert.Equal(10f * (6 * 120 - 1) * H, y, 1); // 10 m/s up for 6 s: within 5 cm of the ground

        var ripple = new RampFilter();
        float peak = 0f;
        for (int i = 0; i < 10 * 120; i++)
        {
            float v = ripple.Step(MathF.Sin(MathUtil.Tau * 2f * i * H), 2f, H); // ±1 m at 2 Hz (a stride)
            if (i > 5 * 120) peak = MathF.Max(peak, MathF.Abs(v));
        }
        Assert.InRange(peak, 0f, 0.35f); // a third gets through
    }

    [Fact]
    public void OnlyTheBobShare_OfTheMountsMotion_ReachesTheView()
    {
        var view = new ViewStabilizer { Bob = 0.25f };
        float peak = 0f;
        for (int i = 0; i < 10 * 120; i++)
        {
            var anchor = new Vector3(0f, 0f, -20f * i * H);
            var mount = anchor + new Vector3(0f, 8f + 0.4f * MathF.Sin(MathUtil.Tau * 2f * i * H), 0f);
            Vector3 at = view.Step(anchor, mount, 0f, H);
            Assert.Equal(anchor.Z, at.Z, 3); // no lag along the path
            if (i > 5 * 120) peak = MathF.Max(peak, MathF.Abs(at.Y - 8f));
        }
        Assert.InRange(peak, 0.08f, 0.14f); // a quarter of ±0.4 m, a little more from the slow average
    }

    /// <summary>
    /// Measured 2026-12-13 after "the camera is way too shaky": at top speed on flat ground a mech's head moves
    /// ±0.22-0.41 m up and down at up to 7.4 m/s, and its body's height is steady. So the chase view (which follows
    /// the body) holds still, and the cockpit view carries the stride at its share and no more.
    /// </summary>
    [Theory]
    [InlineData(MechModel.Sicklefoot)]
    [InlineData(MechModel.Bascinet)]
    [InlineData(MechModel.Harrow)]
    public void AtTopSpeed_TheChaseViewIsSteady_AndTheCockpitCarriesItsShareOfTheStride(MechModel model)
    {
        var b = new BattleSim(ArenaMap.Open(1, hills: false), 1) { TrackOutcome = false };
        var u = b.AddUnit("P", 0, MechChassis.Design(model), Vector3.Zero, 0f);
        var chase = new ViewStabilizer { HeightFollow = 2f };
        var cockpit = new ViewStabilizer { HeightFollow = 5f, Bob = 0.6f };
        float[] lo = { float.MaxValue, float.MaxValue, float.MaxValue }, hi = { float.MinValue, float.MinValue, float.MinValue };
        for (int i = 0; i < 14 * 120; i++)
        {
            u.Input = new MechInput { Throttle = 1f };
            b.Step(H);
            Vector3 head = u.Volume(MechSection.Cockpit).Center;
            float[] y =
            {
                head.Y, chase.Step(u.Position, u.Position, 0f, H).Y,
                cockpit.Step(u.Position, head, MathUtil.Heading(u.Sim.Pose.AimDirection), H).Y,
            };
            if (i <= 8 * 120) continue;
            for (int k = 0; k < 3; k++)
            {
                lo[k] = MathF.Min(lo[k], y[k]);
                hi[k] = MathF.Max(hi[k], y[k]);
            }
        }
        float raw = hi[0] - lo[0];
        Assert.InRange(hi[1] - lo[1], 0f, 0.05f);
        Assert.InRange(hi[2] - lo[2], 0.3f * raw, 0.8f * raw);
    }
}
