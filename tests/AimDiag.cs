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

/// <summary>What the player's reticles do while the pilot's aim is held still (IRONFEUD_DIAG=1): the player controller's aim maths, replayed headless.</summary>
public class AimDiag
{
    private readonly ITestOutputHelper _o;
    public AimDiag(ITestOutputHelper o) => _o = o;

    [Fact]
    public void Reticles()
    {
        if (Environment.GetEnvironmentVariable("IRONFEUD_DIAG") != "1") return;
        foreach (var model in new[] { MechModel.Sicklefoot, MechModel.Harrow })
        foreach (var (name, flat, throttle, turn, pitch) in new[]
                 {
                     ("flat, standing, level aim", true, 0f, 0f, 0f), ("flat, running, level aim", true, 1f, 0f, 0f), ("flat, running, aim at ground 150 m", true, 1f, 0f, -0.09f),
                     ("flat, running + turning", true, 1f, 0.5f, 0f),
                     ("raid, running, level aim", false, 1f, 0f, 0f), ("raid, running, aim at ground", false, 1f, 0f, -0.06f), ("raid, standing, aim at ground", false, 0f, 0f, -0.06f),
                 })
        {
            var map = flat ? ArenaMap.Open(1, false) : ArenaMap.Raid(7);
            var b = new BattleSim(map, 1) { TrackOutcome = false };
            Vector3 start = flat ? Vector3.Zero : ArenaMap.RaidStart + new Vector3(40f, 0f, -90f), goal = flat ? new Vector3(0, 0, -5000f) : ArenaMap.RaidSiteB;
            float yaw = MathUtil.Heading(goal - start), h = 1f / 120f;
            var u = b.AddUnit("P", 0, MechChassis.Design(model), start, yaw);
            float k = u.Chassis.Scale;
            Vector3 dir = MathUtil.Forward(yaw) * MathF.Cos(pitch) + Vector3.UnitY * MathF.Sin(pitch), flatDir = MathUtil.Forward(yaw), side = Vector3.Cross(flatDir, Vector3.UnitY);
            var view = new ViewStabilizer { HeightFollow = 2f };
            Vector3 chase = Vector3.Zero;
            float aimDistance = 200f, twistT = 0f, aimT = 0f, lastRaw = 0f;
            var tracker = new ConvergenceTracker();
            bool old = Environment.GetEnvironmentVariable("IRONFEUD_OLD") == "1";
            var torsoOff = new List<float>(); var armOff = new List<float>(); var torsoRate = new List<float>(); var rawJump = new List<float>(); var dist = new List<float>(); var twistRate = new List<float>();
            float lastTorso = 0f, lastTwistT = 0f;
            for (int i = 0; i < 12 * 120; i++)
            {
                var body = u.Sim.Locomotion.Body;
                u.Input = new MechInput { Throttle = throttle, Turn = turn, TwistTarget = twistT, AimTarget = aimT, Convergence = MathUtil.Clamp(aimDistance, 15f, 800f) };
                b.Step(h);
                var pose = u.Sim.Pose;
                Vector3 want = view.Step(body.Position, body.Position, 0f, h) + (-flatDir * 21f + side * 3.5f + Vector3.UnitY * (13f - dir.Y * 6f)) * k;
                if (i == 0) chase = want;
                chase = Vector3.Lerp(chase, want, 1f - MathF.Exp(-h * 6f));
                Vector3 eye = chase;
                float raw = b.Raycast(eye, dir, 800f, u, out var hit) ? hit.Distance : 800f;
                aimDistance = old ? MathUtil.Lerp(aimDistance, raw, 1f - MathF.Exp(-8f * h)) : tracker.Step(raw, 0f, h);
                Vector3 aimPoint = eye + dir * aimDistance, toAim = aimPoint - pose.AimOrigin;
                float conv = MathUtil.Clamp(toAim.Length(), 15f, 800f);
                Vector3 w = Vector3.Normalize(toAim);
                twistT = MathUtil.WrapAngle(MathF.Atan2(-w.X, -w.Z) - body.Psi);
                aimT = MathF.Asin(MathUtil.Clamp(w.Y, -1f, 1f));
                Vector3 torsoPoint = pose.AimOrigin + pose.AimDirection * conv, armPoint = pose.AimOrigin + pose.ArmAimDirection * conv;
                float Off(Vector3 p) => MathF.Acos(MathUtil.Clamp(Vector3.Dot(Vector3.Normalize(p - eye), dir), -1f, 1f)) * 57.3f;
                float to = Off(torsoPoint), ao = Off(armPoint);
                if (i > 5 * 120 && (turn == 0f || i < 8 * 120))
                {
                    torsoOff.Add(to); armOff.Add(ao); torsoRate.Add(MathF.Abs(to - lastTorso) * 120f); rawJump.Add(MathF.Abs(raw - lastRaw)); dist.Add(raw);
                    twistRate.Add(MathF.Abs(MathUtil.WrapAngle(twistT - lastTwistT)) * 120f * 57.3f);
                }
                lastTorso = to; lastRaw = raw; lastTwistT = twistT;
            }
            _o.WriteLine($"{model,-10} {name,-36} reticle off the aim dot: torso mean {torsoOff.Average():0.00}° max {torsoOff.Max():0.00}° (moves up to {torsoRate.Max():0}°/s), arms mean {armOff.Average():0.00}° max {armOff.Max():0.00}° | aim distance {dist.Min():0}-{dist.Max():0} m, jumps > 30 m: {rawJump.Count(j => j > 30f)}, biggest {rawJump.Max():0} m | twist target moves up to {twistRate.Max():0}°/s");
        }
    }
}
