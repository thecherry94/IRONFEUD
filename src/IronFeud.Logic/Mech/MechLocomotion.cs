using System;
using System.Collections.Generic;
using System.Numerics;
using IronFeud.Logic.Core;

namespace IronFeud.Logic.Mech;

/// <summary>
/// One mech's locomotion pipeline, stepped at the fixed physics rate:
/// input → body kinematics → gait → secondary motion → pose. On jump jets the gait and ground-following step
/// aside for a ballistic flight (<see cref="Gravity"/>, thrust while burning) until touchdown.
/// </summary>
public sealed class MechLocomotion
{
    /// <summary>
    /// m/s². Heavier than Earth's 9.81: arcs read as heavy machines, not floaty ones (a game-feel choice; shells use
    /// their own, lower drop).
    /// </summary>
    public const float Gravity = 12f;

    /// <summary>Minimum charge (fraction) to light the jets from the ground: no stuttering micro-hops on an empty tank.</summary>
    public const float JumpMinCharge = 0.25f;

    public readonly MechChassis Chassis;
    public readonly BodyState Body = new();
    public readonly GaitController Gait = new();
    public readonly SecondaryMotion Secondary;
    public readonly MechPose Pose = new();

    /// <summary>Footfalls that happened during the last <see cref="Step"/>; cleared at the start of each step.</summary>
    public readonly List<Footfall> Footfalls = new();

    public float Time { get; private set; }

    /// <summary>Seconds of jet burn left (refills on the ground).</summary>
    public float JumpFuel { get; private set; }
    public float JumpCharge => Chassis.HasJumpJets ? JumpFuel / Chassis.JumpFuel : 0f;

    /// <summary>The jets fired this tick (heat, flames, sound).</summary>
    public bool JetsBurning { get; private set; }

    /// <summary>Vertical speed of a touchdown during the last <see cref="Step"/>, else 0.</summary>
    public float LandingSpeed { get; private set; }

    /// <summary>Terrain; null = flat ground at y = 0. Set before <see cref="Reset"/>.</summary>
    public IGround? Ground
    {
        get => Gait.Ground;
        set => Gait.Ground = value;
    }

    /// <summary>Forward top-speed multiplier; MechSim lowers it when the legs are destroyed.</summary>
    public float SpeedFactor = 1f;

    /// <summary>Top-speed multiplier from running hot (MechSim sets it from heat every tick; ground movement only).</summary>
    public float HeatSpeedFactor = 1f;

    /// <summary>Share of the aim stabilisation still working (MechSim lowers it when running hot): 1 = the chassis'.</summary>
    public float AimSteadiness = 1f;

    /// <summary>Top-speed multiplier from the ground this tick (climbs, steep descents, rough ground ahead).</summary>
    public float TerrainSpeedFactor { get; private set; } = 1f;

    /// <summary>The mech is out (wreck or dead pilot): it ignores input and slumps over <see cref="MechChassis.CollapseTime"/>.</summary>
    public bool Collapsed { get; private set; }
    public float CollapseTime { get; private set; }

    /// <summary>Sideways lean of the slump, radians (+ = lean right).</summary>
    public float CollapseRoll { get; private set; }

    /// <summary>0..1 eased progress of the slump.</summary>
    public float CollapseAmount => Collapsed ? Core.MathUtil.Smoothstep(0f, Chassis.CollapseTime, CollapseTime) : 0f;

    /// <summary>
    /// A wreck going over: the body topples as one mass about its feet toward <see cref="FallHeading"/>.
    /// <see cref="FallTilt"/> is its angle from upright, radians; it ends when the hull lies on the ground
    /// (<see cref="FallDown"/>). A mech that only slumps (both legs shot away) never tilts.
    /// </summary>
    public bool Falling { get; private set; }
    public float FallHeading { get; private set; }
    public float FallTilt { get; private set; }
    public float FallRate { get; private set; }
    public bool FallDown { get; private set; }

    /// <summary>The hull struck the ground this tick: how fast, m/s (0 otherwise). For dust, sound and the shake.</summary>
    public float WreckImpact { get; private set; }

    /// <summary>Where the wreck is for whoever has to walk round it: its feet while it stands, the middle of the hull once it lies.</summary>
    public Vector3 WreckCenter => Falling ? Body.Position + Core.MathUtil.Forward(FallHeading) * (0.6f * Chassis.HipHeight * System.MathF.Sin(FallTilt)) : Body.Position;

    /// <summary>Slowest a wreck starts to go over, rad/s, and the fastest a hit or its own speed can throw it.</summary>
    public const float MinFallRate = 0.35f, MaxFallRate = 2.6f;

    private Vector3 _slide;
    private bool _bounced;

    public MechLocomotion(MechChassis chassis, uint seed = 1)
    {
        Chassis = chassis;
        Secondary = new SecondaryMotion(seed, chassis.Scale);
        Reset(Vector3.Zero, 0f);
    }

    public void Reset(Vector3 position, float psi)
    {
        Body.Position = Ground.OnGround(position);
        Body.Psi = psi;
        Body.V = Body.Acc = Body.Omega = Body.Twist = Body.Aim = Body.ArmYaw = Body.ArmPitch = Body.Slope = Body.Vy = _groundVel = 0f;
        Body.Airborne = false;
        JumpFuel = Chassis.JumpFuel;
        Gait.Reset(Body, Chassis);
        Solve();
    }

    /// <summary>
    /// Stops the mech for good and throws it over. <paramref name="push"/> is the turning rate the killing blow
    /// gives it (a planar vector, rad/s, pointing the way it is thrown); its own speed adds to that, and it slides
    /// on a little. Swinging feet are put down where they are.
    /// </summary>
    public void Topple(Vector3 push)
    {
        if (Collapsed) return;
        float length = System.MathF.Max(1f, Chassis.HipHeight);
        Vector3 velocity = Core.MathUtil.Forward(Body.Psi) * Body.V;
        Vector3 turn = push + velocity / length;
        turn.Y = 0f;
        // Barely pushed and standing still, it goes the way its torso was leaning: forward.
        if (turn.Length() < 0.05f) turn = Core.MathUtil.Forward(Body.Psi + Body.Twist) * MinFallRate;
        float rate = Core.MathUtil.Clamp(turn.Length(), MinFallRate, MaxFallRate);
        Falling = true;
        FallHeading = Core.MathUtil.Heading(turn);
        FallRate = rate;
        FallTilt = 0f;
        _slide = 0.5f * velocity;
        Collapse(0f);
    }

    /// <summary>Stops the mech for good in a slump on the spot, leaning <paramref name="roll"/> to a side. Swinging feet are put down where they are so nothing slides.</summary>
    public void Collapse(float roll)
    {
        if (Collapsed) return;
        Collapsed = true;
        CollapseTime = 0f;
        CollapseRoll = roll;
        if (Body.Airborne) return; // it falls; the feet plant at touchdown
        for (int i = 0; i < Gait.Legs.Length; i++)
        {
            var leg = Gait.Legs[i];
            if (!leg.Swing) continue;
            var ankle = Pose.Legs[i].Target.Ankle;
            leg.Plant = new FootPlant(Ground.OnGround(ankle), Pose.Legs[i].Target.Yaw);
            leg.Swing = false;
        }
    }

    public void Step(in MechInput input, float h)
    {
        Footfalls.Clear();
        Time += h;
        JetsBurning = false;
        LandingSpeed = 0f;
        WreckImpact = 0f;
        if (Collapsed)
        {
            if (Body.Airborne)
            {
                Fly(default, h); // a wreck in the air drops
                Secondary.Step(Body, Gait, Chassis, h);
                Solve();
                return;
            }
            CollapseTime += h;
            Body.V = Body.Acc = Body.Omega = 0f;
            Gait.G = System.MathF.Max(0f, Gait.G - h);
            if (Falling) StepFall(h);
            Secondary.StepCollapsed(h, Falling ? 0f : 0.45f); // a slump on the spot folds forward; a body going over stays stiff
            Solve();
            return;
        }

        if (!Body.Airborne && input.Jump && Chassis.HasJumpJets && JumpCharge >= JumpMinCharge)
        {
            Body.Airborne = true;
            Body.Vy = MathF.Max(0f, _groundVel);
            _airVel = MathUtil.Forward(Body.Psi) * Body.V;
            // The walking body lags its ground spring; carry that lag into the flight (fading) instead of snapping.
            _supportLag = Ground != null ? Body.Position.Y - Support(Body.Position) : 0f;
            Gait.TakeOff();
        }
        if (Body.Airborne)
        {
            Fly(input, h);
            foreach (var f in Footfalls)
                Secondary.ApplyFootfall(f, Gait.Legs[f.Leg].Side, Body.V, Chassis.Scale, Chassis.TorsoSwing, Chassis.ArmKick);
            Secondary.Step(Body, Gait, Chassis, h);
            Solve();
            return;
        }
        if (Chassis.HasJumpJets) JumpFuel = MathF.Min(Chassis.JumpFuel, JumpFuel + h * Chassis.JumpFuel / Chassis.JumpRecharge);

        Body.Slope = MathUtil.Lerp(Body.Slope, MathF.Atan(Grade()), MathF.Min(1f, h * 3f));
        TerrainSpeedFactor = UphillFactor() * RoughGroundFactor();
        BodyKinematics.Step(Body, input, Chassis, h, SpeedFactor * HeatSpeedFactor * TerrainSpeedFactor);
        // Shorter strides (and so quicker steps) on slopes keep footholds up and down the hill within reach.
        Gait.ReachScale = 1f / (1f + 1.5f * MathF.Abs(MathF.Tan(Body.Slope)));
        Gait.Step(Body, Chassis, h, Footfalls);
        FollowGround(h);
        foreach (var f in Footfalls)
            Secondary.ApplyFootfall(f, Gait.Legs[f.Leg].Side, Body.V, Chassis.Scale, Chassis.TorsoSwing, Chassis.ArmKick);
        Secondary.Step(Body, Gait, Chassis, h);
        Solve();
    }

    /// <summary>
    /// A ballistic tick: thrust beats gravity while the jets burn (and push forward a little), the legs have only a
    /// fifth of their authority (momentum carries), and the body lands when it comes down to the ground under it.
    /// </summary>
    private void Fly(in MechInput input, float h)
    {
        // The flight keeps its own horizontal momentum. The body yaws freely on its jets (turn to face a target
        // mid-air: a vaulting light lands facing the back it jumped over); throttle and the jets' push only nudge
        // the momentum along the way the body faces.
        Vector3 start = Body.Position;
        float vBefore = Body.V;
        BodyKinematics.Step(Body, input, Chassis, h, SpeedFactor, control: 0.2f, turnControl: 1f);
        Vector3 fwd = MathUtil.Forward(Body.Psi);
        _airVel += fwd * (Body.V - vBefore);
        JetsBurning = input.Jump && JumpFuel > 0f && !Collapsed;
        if (JetsBurning)
        {
            JumpFuel = MathF.Max(0f, JumpFuel - h);
            Body.Vy += (Chassis.JumpThrust - Gravity) * h;
            _airVel += fwd * (Chassis.JumpPush * h);
            float cap = Chassis.VMax * SpeedFactor * 1.1f;
            if (_airVel.Length() > cap) _airVel *= cap / _airVel.Length();
        }
        else Body.Vy -= Gravity * h;
        Body.Position = new Vector3(start.X + _airVel.X * h, start.Y + Body.Vy * h, start.Z + _airVel.Z * h);
        Body.V = Vector3.Dot(_airVel, fwd); // what the legs will meet the ground with

        // The ground the body rides on when walking (footprint average), so take-off and touchdown are seamless.
        // Rising into a slope rides up it; coming down onto it is a landing.
        _supportLag *= MathF.Exp(-h / 0.3f);
        float ground = (Ground != null ? Support(Body.Position) : 0f) + MathF.Min(0f, _supportLag);
        if (Body.Position.Y <= ground && Body.Vy > 0f) Body.Position.Y = ground;
        else if (Body.Position.Y <= ground)
        {
            LandingSpeed = -Body.Vy;
            Body.Position.Y = ground;
            Body.Vy = _groundVel = 0f;
            Body.Airborne = false;
            Gait.Land(Body, Chassis, LandingSpeed, Footfalls); // plants both feet, wrecks included
            return;
        }
        float timeToGround = Body.Vy < 0f ? (Body.Position.Y - ground) / -Body.Vy : float.PositiveInfinity;
        Gait.Air(timeToGround, h);
    }

    /// <summary>Ground rise per metre along the heading over the leg's reach (+ = uphill ahead): crater lips don't count.</summary>
    private float Grade()
    {
        if (Ground == null) return 0f;
        float d = 0.5f * Chassis.LegLength;
        Vector3 f = MathUtil.Forward(Body.Psi) * d, p = Body.Position;
        return (Ground.Height(p.X + f.X, p.Z + f.Z) - Ground.Height(p.X - f.X, p.Z - f.Z)) / (2f * d);
    }

    /// <summary>
    /// Climbing costs top speed: −14 % per 10 % grade, down to a crawl (20 %) up the steepest walls. Gentle descents are
    /// free; steep ones (past 30 %) are taken carefully too, or the feet can't keep up with the ground falling away.
    /// Uses the smoothed slope so speed (and with it the torso's acceleration lean) doesn't jump at every rim.
    /// </summary>
    private float UphillFactor()
    {
        float climb = MathF.Tan(Body.Slope) * MathF.Sign(Body.V);
        return MathUtil.Clamp(1f - 1.4f * MathF.Max(0f, climb) - 0.9f * MathF.Max(0f, -climb - 0.3f), 0.2f, 1f);
    }

    /// <summary>
    /// Rough ground ahead caps speed, like a pilot easing off before a trench: the steepest 3 m step within braking
    /// distance (plus half a second) along the path; grade 0.2 is free, a trench wall (~1.2) allows 35 %.
    /// </summary>
    private float RoughGroundFactor()
    {
        float v = MathF.Abs(Body.V);
        if (Ground == null || v < 3f) return 1f;
        float step = 3f * Chassis.Scale, reach = MathF.Min(60f, v * v / (2f * Chassis.Decel) + 0.5f * v);
        Vector3 dir = MathUtil.Forward(Body.Psi) * MathF.Sign(Body.V), p = Body.Position;
        float prev = Ground.Height(p.X, p.Z), steepest = 0f;
        for (float d = step; d <= reach; d += step)
        {
            Vector3 q = p + dir * d;
            float hq = Ground.Height(q.X, q.Z);
            steepest = MathF.Max(steepest, MathF.Abs(hq - prev) / step);
            prev = hq;
        }
        return MathUtil.Clamp(1.15f - 0.8f * Chassis.RoughGroundCaution * steepest, 0.35f, 1f);
    }

    /// <summary>
    /// The body rides on the ground averaged over its footprint (centre and a ring at half a leg length, here and a
    /// quarter second ahead), through a critically damped spring: trench edges and crater rims don't yank the pelvis.
    /// It never sinks lower than 0.3 hip heights below the ground right under it. The legs absorb the rest (the pose
    /// solver crouches and clamps foot targets).
    /// </summary>
    private void FollowGround(float h)
    {
        if (Ground == null) return;
        Vector3 p = Body.Position, ahead = p + MathUtil.Forward(Body.Psi) * (Body.V * 0.25f);
        float target = 0.5f * (Support(p) + Support(ahead));
        float under = Ground.Height(p.X, p.Z);
        target = MathF.Max(target, under - 0.3f * Chassis.HipHeight);

        const float omega = 9f;
        _groundVel += (omega * omega * (target - Body.Position.Y) - 2f * omega * _groundVel) * h;
        Body.Position.Y += _groundVel * h;
    }

    private float Support(Vector3 p)
    {
        float r = 0.5f * Chassis.LegLength, sum = 2f * Ground!.Height(p.X, p.Z);
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.PI / 4f;
            sum += Ground.Height(p.X + MathF.Cos(a) * r, p.Z + MathF.Sin(a) * r);
        }
        return sum / 10f;
    }

    private float _groundVel, _supportLag;
    private Vector3 _airVel;

    private void Solve() => MechPoseSolver.Solve(Pose, Body, Gait, Secondary, Chassis, Time, CollapseAmount, CollapseRoll, AimSteadiness, FallTilt, FallHeading);

    /// <summary>
    /// The topple: an inverted pendulum about the feet (gravity over the hip height), sliding on with what speed it
    /// had. The hull lands when it is down to its own thickness above the ground where it comes to lie, bounces once
    /// if it came down hard, and stays.
    /// </summary>
    private void StepFall(float h)
    {
        float speed = _slide.Length();
        if (speed > 0f)
        {
            Vector3 step = _slide * h;
            Body.Position = Ground.OnGround(Body.Position + step);
            foreach (var leg in Gait.Legs) leg.Plant = new FootPlant(Ground.OnGround(leg.Plant.Position + step), leg.Plant.Yaw);
            _slide *= System.MathF.Max(0f, 1f - 2f * Chassis.Decel * h / speed);
        }
        if (FallDown)
        {
            // Lying, it still settles (the slump finishes, the arms come to hang): anything that sinks is lifted out.
            if (WreckShape.Clearance(Pose, Ground) < -0.03f) FallTilt = System.MathF.Max(0f, FallTilt - 0.4f * h);
            return;
        }
        float length = System.MathF.Max(1f, Chassis.HipHeight);
        float before = FallTilt;
        FallRate += 9.81f / length * System.MathF.Sin(System.MathF.Max(FallTilt, 0f)) * h;
        FallTilt = System.MathF.Min(FallTilt + FallRate * h, 1.5f);
        // It lands on whatever part of its body meets the ground first (WreckShape, on the pose as solved), or flat
        // on its side at the latest.
        Solve();
        if (FallTilt < 1.5f && WreckShape.Clearance(Pose, Ground) > 0f) return;
        // Back to where it just touches, so it rests on the ground and not in it.
        float lo = before, hi = FallTilt;
        for (int i = 0; i < 6; i++)
        {
            FallTilt = 0.5f * (lo + hi);
            Solve();
            if (WreckShape.Clearance(Pose, Ground) < 0f) hi = FallTilt;
            else lo = FallTilt;
        }
        FallTilt = lo;
        WreckImpact = length * System.MathF.Abs(FallRate);
        if (!_bounced && FallRate > 1.2f)
        {
            _bounced = true;
            FallRate *= -0.22f;
            return;
        }
        FallRate = 0f;
        FallDown = true;
        _slide *= 0.4f;
    }
}
