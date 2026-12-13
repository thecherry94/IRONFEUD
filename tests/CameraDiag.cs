using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech;
using Xunit;
using Xunit.Abstractions;

namespace IronFeud.Tests;

/// <summary>What the player's cameras are fed while a mech runs across the raid map (IRONFEUD_DIAG=1).</summary>
public class CameraDiag
{
    private readonly ITestOutputHelper _o;
    public CameraDiag(ITestOutputHelper o) => _o = o;

    [Fact]
    public void Shake()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        foreach (var model in new[] { MechModel.Sicklefoot, MechModel.Bascinet, MechModel.Harrow })
        foreach (bool flat in new[] { true, false })
        {
            var map = flat ? ArenaMap.Open(1, false) : ArenaMap.Raid(7);
            var b = new BattleSim(map, 1) { TrackOutcome = false };
            Vector3 start = flat ? Vector3.Zero : ArenaMap.RaidStart, goal = flat ? new Vector3(0, 0, -5000f) : ArenaMap.RaidSiteA;
            var u = b.AddUnit("P", 0, MechChassis.Design(model), start, MathUtil.Heading(goal - start));
            float k = u.Chassis.Scale, h = 1f / 120f;
            Vector3 look = Vector3.Normalize(goal - start), flatLook = look, side = Vector3.Cross(flatLook, Vector3.UnitY);
            Vector3 chase = Vector3.Zero;
            bool init = false;
            var cam = new List<Vector3>(); var want = new List<Vector3>(); var head = new List<Vector3>(); var bodyY = new List<float>(); var jank = new List<float>();
            var aimErr = new List<float>(); var speed = new List<float>();
            var newCam = new List<Vector3>(); var newHead = new List<Vector3>();
            var chaseView = new ViewStabilizer { HeightFollow = 2f }; var cockpitView = new ViewStabilizer { HeightFollow = 5f };
            Vector3 chase2 = Vector3.Zero;
            for (int i = 0; i < 14 * 120; i++)
            {
                var body = u.Sim.Locomotion.Body;
                float turn = MathUtil.Clamp(MathUtil.WrapAngle(MathUtil.Heading(goal - u.Position) - body.Psi) * 2f, -1f, 1f);
                u.Input = new MechInput { Throttle = 1f, Turn = turn, TwistTarget = MathUtil.WrapAngle(MathUtil.Heading(look) - body.Psi), AimTarget = 0f, Convergence = 300f };
                b.Step(h);
                var pose = u.Sim.Pose;
                Vector3 pelvis = pose.PelvisPosition;
                Vector3 w = new Vector3(pelvis.X, body.Position.Y, pelvis.Z) + (-flatLook * 21f + side * 3.5f + Vector3.UnitY * 13f) * k;
                if (!init) { chase = w; init = true; }
                chase = Vector3.Lerp(chase, w, 1f - MathF.Exp(-h * 6f));
                Vector3 headNow = u.Volume(IronFeud.Logic.Mech.Damage.MechSection.Cockpit).Center;
                Vector3 w2 = chaseView.Step(body.Position, body.Position, 0f, h) + (-flatLook * 21f + side * 3.5f + Vector3.UnitY * 13f) * k;
                if (i == 0) chase2 = w2;
                chase2 = Vector3.Lerp(chase2, w2, 1f - MathF.Exp(-h * 6f));
                Vector3 head2 = cockpitView.Step(body.Position, headNow, MathUtil.Heading(pose.AimDirection), h);
                if (i < 6 * 120) continue; // up to speed first
                newCam.Add(chase2 + Vector3.UnitY * (0.35f * 0.25f * pose.Jank)); newHead.Add(head2);
                cam.Add(chase + Vector3.UnitY * (0.35f * pose.Jank)); want.Add(w); head.Add(u.Volume(IronFeud.Logic.Mech.Damage.MechSection.Cockpit).Center);
                bodyY.Add(body.Position.Y); jank.Add(pose.Jank); speed.Add(body.V);
                aimErr.Add(MathF.Acos(MathUtil.Clamp(Vector3.Dot(pose.AimDirection, look), -1f, 1f)));
            }
            // Shake = what is left after taking out the 1 s moving average (the path); along up and sideways.
            (float Up, float Side, float UpRate, float SideRate) Wobble(List<Vector3> p)
            {
                int n = p.Count, win = 60;
                float up = 0, sd = 0, upR = 0, sdR = 0;
                var res = new List<Vector3>();
                for (int i = win; i < n - win; i++)
                {
                    Vector3 avg = Vector3.Zero;
                    for (int j = i - win; j <= i + win; j++) avg += p[j];
                    res.Add(p[i] - avg / (2 * win + 1));
                }
                for (int i = 0; i < res.Count; i++)
                {
                    up = MathF.Max(up, MathF.Abs(res[i].Y)); sd = MathF.Max(sd, MathF.Abs(Vector3.Dot(res[i], side)));
                    if (i > 0) { upR = MathF.Max(upR, MathF.Abs(res[i].Y - res[i - 1].Y) * 120f); sdR = MathF.Max(sdR, MathF.Abs(Vector3.Dot(res[i] - res[i - 1], side)) * 120f); }
                }
                return (up, sd, upR, sdR);
            }
            var c = Wobble(cam); var hd = Wobble(head); var wt = Wobble(want);
            var nc = Wobble(newCam); var nh = Wobble(newHead);
            _o.WriteLine($"{model,-10} {(flat ? "flat" : "raid")} NEW chase ±{nc.Up:0.00} up ±{nc.Side:0.00} side, {nc.UpRate:0.0}/{nc.SideRate:0.0} m/s | cockpit ±{nh.Up:0.00} up ±{nh.Side:0.00} side, {nh.UpRate:0.0}/{nh.SideRate:0.0} m/s");
            _o.WriteLine($"{model,-10} {(flat ? "flat" : "raid")} v {speed.Average():0.0} m/s | chase cam ±{c.Up:0.00} m up ±{c.Side:0.00} m side, {c.UpRate:0.0}/{c.SideRate:0.0} m/s | its target ±{wt.Up:0.00}/±{wt.Side:0.00} | cockpit ±{hd.Up:0.00} up ±{hd.Side:0.00} side, {hd.UpRate:0.0}/{hd.SideRate:0.0} m/s | jank max {jank.Max(MathF.Abs):0.00} | torso aim off by max {aimErr.Max() * 57.3f:0.0}° mean {aimErr.Average() * 57.3f:0.0}°");
        }
    }
}
