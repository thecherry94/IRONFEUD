using System.Collections.Generic;
using Godot;
using IronFeud.Core;
using IronFeud.Logic.Core;
using IronFeud.Mech;

namespace IronFeud.Game;

public enum CameraMode { Chase, Cockpit, Orbit, Overview }

/// <summary>
/// Chase (over the right shoulder, follows torso yaw), cockpit (head mount), orbit (around the target; drag / wheel)
/// and overview (frames every mech still fighting, drifts slowly around them; drag / wheel).
/// Runs after the battle tick and relies on physics interpolation for smooth rendering.
/// </summary>
public partial class CameraRig : Camera3D
{
    public CameraMode Mode { get; private set; } = CameraMode.Chase;

    /// <summary>The player's pilot: chase and cockpit views of its mech look exactly along its aim.</summary>
    public PlayerMechController? Pilot;

    /// <summary>Mechs the overview frames.</summary>
    public IReadOnlyList<MechNode>? Mechs;

    /// <summary>How fast the chase camera's height follows the ground under the mech, 1/s (lower glides over bumps).</summary>
    [Export(PropertyHint.Range, "0.5,10,0.1")] public float ChaseHeightFollow { get; set; } = 2f;

    /// <summary>The same for the cockpit view; it has to stay with the mech, so it is quicker.</summary>
    [Export(PropertyHint.Range, "0.5,10,0.1")] public float CockpitHeightFollow { get; set; } = 5f;

    /// <summary>Share of the stride's bob and sway that reaches the cockpit view (1 = bolted to the head).</summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public float CockpitBob { get; set; } = 0.6f;

    /// <summary>
    /// Share of the footfall and hit jolt that reaches the chase camera. None by default: the outside view is the
    /// steady one, the stomp is felt in the cockpit (Philipp, 2026-12-13, after the genre's habit).
    /// </summary>
    [Export(PropertyHint.Range, "0,1,0.05")] public float Shake { get; set; }

    /// <summary>Ground height at (x, z): keeps the chase camera out of the terrain.</summary>
    public System.Func<float, float, float>? Ground;

    private readonly IronFeud.Logic.Mech.ViewStabilizer _chaseView = new(), _cockpitView = new();
    private MechNode? _target;
    private Vector3 _chasePos, _chaseLook, _overviewCenter;
    private bool _chaseInit, _overviewInit;
    private float _theta = Mathf.Pi + 1.2f, _phi = 1.3f, _radius = 27f;
    private float _ovTheta = 0.7f, _ovPhi = 0.95f, _ovZoom = 1f, _lastDrag = -99f, _clock;
    private bool _dragging;

    public MechNode? Target
    {
        get => _target;
        set
        {
            if (_target == value) return;
            if (IsInstanceValid(_target) && _target!.IsNodeReady())
            {
                _target.Rig.SetHeadHidden(false);
                _target.Tag.Visible = true;
            }
            _target = value;
            SetMode(Mode);
        }
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        ProcessPhysicsPriority = 100;
        Near = 0.1f;
        Far = 1500f;
        SetMode(Mode);
    }

    /// <summary>Places the orbit camera (spherical angles around the target, radius in the target's size units).</summary>
    public void SetOrbit(float theta, float phi, float radius)
    {
        _theta = theta;
        _phi = phi;
        _radius = radius;
    }

    public void SetMode(CameraMode mode)
    {
        Mode = mode;
        Fov = mode == CameraMode.Cockpit ? 68f : mode == CameraMode.Overview ? 50f : 55f;
        bool cockpit = mode == CameraMode.Cockpit;
        CullMask = cockpit ? 0xFFFFFu & ~MechRig.HeadLayer : 0xFFFFFu;
        if (IsInstanceValid(_target) && _target!.IsNodeReady())
        {
            _target.Rig.SetHeadHidden(cockpit);
            _target.Tag.Visible = mode is CameraMode.Orbit or CameraMode.Overview; // no own tag in your face
        }
        _chaseInit = false;
        _chaseView.Reset();
        _cockpitView.Reset();
        ResetPhysicsInterpolation();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Mode is not (CameraMode.Orbit or CameraMode.Overview)) return;
        bool ov = Mode == CameraMode.Overview;
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } b:
                _dragging = b.Pressed;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true }:
                if (ov) _ovZoom = Mathf.Clamp(_ovZoom * 0.9f, 0.3f, 2.5f);
                else _radius = Mathf.Clamp(_radius * 0.9f, 8f, 90f);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true }:
                if (ov) _ovZoom = Mathf.Clamp(_ovZoom / 0.9f, 0.3f, 2.5f);
                else _radius = Mathf.Clamp(_radius / 0.9f, 8f, 90f);
                break;
            case InputEventMouseMotion m when _dragging && ov:
                _ovTheta -= m.Relative.X * 0.005f;
                _ovPhi = Mathf.Clamp(_ovPhi - m.Relative.Y * 0.004f, 0.2f, 1.45f);
                _lastDrag = _clock;
                break;
            case InputEventMouseMotion m when _dragging:
                _theta -= m.Relative.X * 0.006f;
                _phi = Mathf.Clamp(_phi - m.Relative.Y * 0.005f, 0.25f, 1.53f);
                break;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _clock += dt;
        if (Mode == CameraMode.Overview)
        {
            Overview(dt);
            return;
        }
        if (!IsInstanceValid(_target) || _target!.Locomotion is not { } loco) return;
        var pose = loco.Pose;
        var body = loco.Body;
        Vector3 pelvis = pose.PelvisPosition.ToGodot();
        float k = loco.Chassis.Scale; // framing follows mech size
        // The chase views follow the body's path, its height smoothed, not the pelvis: the stride's sway and the
        // ground's every bump stay with the mech on screen instead of moving the whole picture.
        _chaseView.HeightFollow = ChaseHeightFollow;
        Vector3 anchor = Mode == CameraMode.Chase ? _chaseView.Step(body.Position, body.Position, 0f, dt).ToGodot() : Vector3.Zero;

        switch (Mode)
        {
            case CameraMode.Orbit:
            {
                var c = new Vector3(pelvis.X, body.Position.Y + 5.2f * k, pelvis.Z);
                var offset = new Vector3(Mathf.Sin(_phi) * Mathf.Sin(_theta), Mathf.Cos(_phi), Mathf.Sin(_phi) * Mathf.Cos(_theta));
                LookAtFromPosition(c + offset * (_radius * k), c, Vector3.Up);
                break;
            }
            case CameraMode.Chase when Pilot?.Mech == _target:
            {
                // Over the shoulder, looking exactly along the pilot's aim: the aim point is the centre of the screen.
                // Only the position is smoothed; the view direction is the aim itself.
                Vector3 look = Pilot.AimDirection, flat = new Vector3(look.X, 0f, look.Z).Normalized();
                Vector3 side = flat.Cross(Vector3.Up);
                Vector3 wantPos = anchor + (-flat * 21f + side * 3.5f + Vector3.Up * (13f - look.Y * 6f)) * k;
                if (!_chaseInit)
                {
                    _chasePos = wantPos;
                    _chaseInit = true;
                }
                _chasePos = _chasePos.Lerp(wantPos, 1f - Mathf.Exp(-dt * 6f));
                if (Ground != null) _chasePos.Y = Mathf.Max(_chasePos.Y, Ground(_chasePos.X, _chasePos.Z) + 2f);
                Vector3 at = _chasePos + Vector3.Up * (0.35f * Shake * pose.Jank);
                LookAtFromPosition(at, at + look, Vector3.Up);
                RotateObjectLocal(Vector3.Back, 0.006f * Shake * pose.Jank);
                break;
            }
            case CameraMode.Cockpit when Pilot?.Mech == _target:
            {
                // The pilot's eyes ride the head with most of the stride taken out; the view direction is the aim itself.
                _cockpitView.HeightFollow = CockpitHeightFollow;
                _cockpitView.Bob = CockpitBob;
                Vector3 at = _cockpitView.Step(body.Position, _target.Rig.CamMount.GlobalPosition.ToLogic(), MathUtil.Heading(pose.AimDirection), dt).ToGodot();
                LookAtFromPosition(at, at + Pilot.AimDirection, Vector3.Up);
                break;
            }
            case CameraMode.Chase:
            {
                float dir = body.Psi + body.Twist + loco.Secondary.TorsoYaw.X * 0.5f;
                Vector3 fwd = MathUtil.Forward(dir).ToGodot(), right = MathUtil.Right(dir).ToGodot();
                Vector3 wantPos = anchor - (fwd * 21f - right * 3.5f - Vector3.Up * (13f - body.Aim * 6f)) * k;
                Vector3 wantLook = anchor + (fwd * 18f + right * 1.75f + Vector3.Up * (6f + body.Aim * 16f)) * k;
                if (!_chaseInit)
                {
                    _chasePos = wantPos;
                    _chaseLook = wantLook;
                    _chaseInit = true;
                }
                _chasePos = _chasePos.Lerp(wantPos, 1f - Mathf.Exp(-dt * 4f));
                _chaseLook = _chaseLook.Lerp(wantLook, 1f - Mathf.Exp(-dt * 6f));
                LookAtFromPosition(_chasePos + Vector3.Up * (0.35f * Shake * pose.Jank), _chaseLook, Vector3.Up);
                RotateObjectLocal(Vector3.Back, 0.006f * Shake * pose.Jank);
                break;
            }
            case CameraMode.Cockpit:
                GlobalTransform = _target.Rig.CamMount.GlobalTransform.Orthonormalized();
                break;
        }
    }

    /// <summary>The prototype's overview: centroid of the mechs still fighting, distance grows with their spread.</summary>
    private void Overview(float dt)
    {
        if (Mechs == null || Mechs.Count == 0) return;
        Vector3 sum = Vector3.Zero;
        int n = 0;
        bool anyAlive = false;
        foreach (var m in Mechs) anyAlive |= !m.Sim.IsOut;
        foreach (var m in Mechs)
        {
            if (anyAlive && m.Sim.IsOut) continue;
            sum += m.GlobalPosition;
            n++;
        }
        Vector3 c = sum / n;
        float sep = 0f;
        foreach (var a in Mechs)
        foreach (var b in Mechs)
            if (!anyAlive || !a.Sim.IsOut && !b.Sim.IsOut) sep = Mathf.Max(sep, a.GlobalPosition.DistanceTo(b.GlobalPosition));

        if (!_overviewInit)
        {
            _overviewCenter = c;
            _overviewInit = true;
        }
        _overviewCenter = _overviewCenter.Lerp(c, 1f - Mathf.Exp(-dt * 1.5f));
        float r = Mathf.Clamp(sep * 0.85f + 45f, 55f, 420f) * _ovZoom;
        if (_clock - _lastDrag > 5f) _ovTheta += dt * 0.04f;
        var look = _overviewCenter + Vector3.Up * 4f;
        var offset = new Vector3(Mathf.Sin(_ovPhi) * Mathf.Sin(_ovTheta), Mathf.Cos(_ovPhi), Mathf.Sin(_ovPhi) * Mathf.Cos(_ovTheta));
        LookAtFromPosition(look + offset * r, look, Vector3.Up);
    }
}
