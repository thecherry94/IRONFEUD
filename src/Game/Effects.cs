using Godot;
using IronFeud.Core;
using IronFeud.Logic.Core;
using System.Collections.Generic;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Mech;

namespace IronFeud.Game;

/// <summary>
/// World-space cosmetic effects shared by all mechs: dust, fire and smoke puffs, footprints, beams, a flash light,
/// and damage reactions (section blow-outs, wreck smoke and fire).
/// Pooled, animated in <c>_Process</c>, and therefore excluded from physics interpolation.
/// </summary>
public partial class Effects : Node3D
{
    /// <summary>Optional: mechs to emit damage smoke and wreck fire for.</summary>
    public Battlefield? Battlefield;

    private sealed class PuffPool
    {
        private sealed class Puff
        {
            public MeshInstance3D Mesh = null!;
            public Vector3 Velocity;
            public float Life, Max, Size0, Grow, Opacity, Drag;
        }

        private readonly Puff[] _puffs;
        private int _next;

        public PuffPool(Node3D parent, int count, Material material)
        {
            var quad = new QuadMesh { Size = Vector2.One };
            _puffs = new Puff[count];
            for (int i = 0; i < count; i++)
            {
                var mi = new MeshInstance3D
                {
                    Mesh = quad,
                    MaterialOverride = material,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Visible = false,
                };
                parent.AddChild(mi);
                _puffs[i] = new Puff { Mesh = mi };
            }
        }

        public void Emit(Vector3 pos, Vector3 vel, float max, float size0, float grow, float opacity, float drag)
        {
            var p = _puffs[_next++ % _puffs.Length];
            p.Mesh.Position = pos;
            p.Mesh.Scale = Vector3.One * size0;
            p.Mesh.Transparency = 1f - opacity;
            p.Mesh.Visible = true;
            p.Velocity = vel;
            p.Life = 0f;
            p.Max = max;
            p.Size0 = size0;
            p.Grow = grow;
            p.Opacity = opacity;
            p.Drag = drag;
        }

        public void Update(float dt)
        {
            foreach (var p in _puffs)
            {
                if (!p.Mesh.Visible) continue;
                p.Life += dt;
                float t = p.Life / p.Max;
                if (t >= 1f) { p.Mesh.Visible = false; continue; }
                p.Mesh.Position += p.Velocity * dt;
                p.Velocity *= Mathf.Max(0f, 1f - p.Drag * dt);
                p.Mesh.Scale = Vector3.One * (p.Size0 * (1f + p.Grow * t));
                p.Mesh.Transparency = 1f - p.Opacity * (1f - t);
            }
        }
    }

    private sealed class Beam
    {
        public MeshInstance3D Core = null!, Glow = null!;
        public float T, Duration;

        /// <summary>A burning beam: fully lit while refreshed every tick, gone ~50 ms after the refreshes stop.</summary>
        public bool Held;
    }

    private const float HeldFade = 0.05f;

    private PuffPool _dust = null!, _fire = null!, _smoke = null!;
    private readonly List<(float At, Vector3 Pos, float Size)> _delayed = new();
    private float _time;
    private readonly Decal[] _prints = new Decal[40];
    private readonly Beam[] _beams = new Beam[16];
    private readonly Dictionary<int, Beam> _held = new();
    private OmniLight3D _flash = null!;
    private float _flashT, _flashMax = 0.1f, _flashEnergy;
    private int _nextPrint, _nextBeam;
    private readonly DeterministicRng _rng = new(99);
    private PuffPool _sparks = null!;

    /// <summary>A piece shot off a mech: it tumbles away, falls and stays where it lands.</summary>
    private sealed class Debris
    {
        public Node3D Pivot = null!;
        public Vector3 Velocity, SpinAxis;
        public float Spin, Radius;

        /// <summary>Bounces it still has in it; on the ground it rolls on until it has lost its speed (<see cref="Landed"/>).</summary>
        public int Bounces = 2;
        public bool Rolling, Landed;
        public System.Func<Vector3, float> Ground = null!;
    }

    private readonly List<Debris> _debris = new();

    /// <summary>Debris pieces kept on the field; the oldest go first.</summary>
    [Export] public int MaxDebris = 160;

    /// <summary>How much of its speed a piece keeps when it bounces (down, along the ground).</summary>
    [Export] public float DebrisBounce = 0.35f, DebrisSkid = 0.6f;
    [Export] public float DebrisGravity = 14f;

    /// <summary>
    /// Makes debris of parts that just came off a mech (copies at their last place; the originals are already hidden).
    /// An arm goes as its two segments; plates and weapons go piece by piece. Thrown outward from the torso.
    /// </summary>
    public void Shed(MechNode mech, List<Node3D> parts, System.Func<Vector3, float> ground)
    {
        var groups = new Dictionary<Node, List<Node3D>>();
        foreach (var part in parts)
        {
            bool arm = part.GetParent() == mech.Rig.Arms[0].Shoulder || part.GetParent() == mech.Rig.Arms[0].Elbow
                || part.GetParent() == mech.Rig.Arms[1].Shoulder || part.GetParent() == mech.Rig.Arms[1].Elbow;
            Node key = arm ? part.GetParent() : part;
            if (!groups.TryGetValue(key, out var g)) groups[key] = g = new List<Node3D>();
            g.Add(part);
        }
        Vector3 torso = mech.Rig.Torso.GlobalPosition;
        Vector3 carried = mech.Locomotion.Body.V * new Vector3(-Mathf.Sin(mech.Locomotion.Body.Psi), 0f, -Mathf.Cos(mech.Locomotion.Body.Psi));
        foreach (var group in groups.Values)
        {
            var box = new Aabb();
            bool first = true;
            foreach (var part in group)
            {
                Aabb b = part is MeshInstance3D mi ? part.GlobalTransform * mi.GetAabb() : new Aabb(part.GlobalPosition - Vector3.One * 0.5f, Vector3.One);
                box = first ? b : box.Merge(b);
                first = false;
            }
            var pivot = new Node3D { TopLevel = true };
            AddChild(pivot);
            pivot.GlobalPosition = box.GetCenter();
            foreach (var part in group)
            {
                var copy = (Node3D)part.Duplicate();
                copy.Visible = true;
                pivot.AddChild(copy);
                copy.GlobalTransform = part.GlobalTransform;
            }
            Vector3 away = box.GetCenter() - torso;
            away.Y = 0f;
            away = away.LengthSquared() > 0.01f ? away.Normalized() : new Vector3(_rng.NextFloat() - 0.5f, 0f, _rng.NextFloat() - 0.5f).Normalized();
            var axis = new Vector3(_rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.5f);
            _debris.Add(new Debris
            {
                Pivot = pivot,
                Velocity = carried + away * (2.5f + 4f * _rng.NextFloat()) + new Vector3(_rng.NextFloat() - 0.5f, 0f, _rng.NextFloat() - 0.5f) * 2f
                    + Vector3.Up * (2f + 4f * _rng.NextFloat()),
                SpinAxis = axis.LengthSquared() > 1e-4f ? axis.Normalized() : Vector3.Right,
                Spin = 1f + 3f * _rng.NextFloat(),
                Radius = 0.3f * box.GetShortestAxisSize() + 0.1f,
                Ground = ground,
            });
        }
        while (_debris.Count > MaxDebris)
        {
            _debris[0].Pivot.QueueFree();
            _debris.RemoveAt(0);
        }
    }

    private void UpdateDebris(float dt)
    {
        foreach (var d in _debris)
        {
            if (d.Landed) continue;
            Vector3 p = d.Pivot.GlobalPosition;
            if (d.Rolling)
            {
                // On the ground: it rolls on the way it was going, turning over at the rate its size allows, and stops.
                var along = new Vector3(d.Velocity.X, 0f, d.Velocity.Z);
                float speed = along.Length();
                if (speed < 0.4f)
                {
                    d.Landed = true;
                    continue;
                }
                p += along * dt;
                p.Y = d.Ground(p) + d.Radius;
                d.Pivot.GlobalBasis = d.Pivot.GlobalBasis.Rotated(Vector3.Up.Cross(along / speed).Normalized(), speed / Mathf.Max(0.3f, d.Radius) * dt).Orthonormalized();
                d.Velocity = along * Mathf.Max(0f, 1f - 9f * dt / speed);
                d.Pivot.GlobalPosition = p;
                continue;
            }
            d.Velocity.Y -= DebrisGravity * dt;
            p += d.Velocity * dt;
            float floor = d.Ground(p) + d.Radius;
            if (p.Y <= floor)
            {
                p.Y = floor;
                _dust.Emit(p, new Vector3(0f, 1.2f, 0f), max: 1.2f, size0: 1f + 2f * d.Radius, grow: 2.5f, opacity: 0.4f, drag: 2f);
                if (d.Bounces > 0 && d.Velocity.Y < -3f)
                {
                    d.Bounces--;
                    d.Velocity = new Vector3(d.Velocity.X * DebrisSkid, -d.Velocity.Y * DebrisBounce, d.Velocity.Z * DebrisSkid);
                    d.Spin *= 0.6f;
                }
                else d.Rolling = true;
            }
            else d.Pivot.GlobalBasis = d.Pivot.GlobalBasis.Rotated(d.SpinAxis, d.Spin * dt).Orthonormalized();
            d.Pivot.GlobalPosition = p;
        }
    }

    private BoxMesh? _fragmentMesh;
    private StandardMaterial3D? _fragmentMaterial;

    /// <summary>
    /// A section tearing apart: a burst of small burnt pieces thrown out from <paramref name="at"/>, away from
    /// <paramref name="from"/> (the middle of the mech), that bounce and roll to rest.
    /// </summary>
    public void Fragments(Vector3 at, Vector3 from, Vector3 carried, int count, float size, System.Func<Vector3, float> ground)
    {
        _fragmentMesh ??= new BoxMesh { Size = Vector3.One };
        _fragmentMaterial ??= new StandardMaterial3D { AlbedoColor = new Color("1c1a18"), Roughness = 0.9f, Metallic = 0.3f };
        Vector3 away = at - from;
        away.Y = 0f;
        away = away.LengthSquared() > 0.01f ? away.Normalized() : Vector3.Zero;
        for (int i = 0; i < count; i++)
        {
            float s = size * (0.25f + 0.75f * _rng.NextFloat() * _rng.NextFloat());
            // A flat shard on a pivot of its own (the debris turns the pivot, which would undo a scale set on it).
            var piece = new Node3D { TopLevel = true };
            piece.AddChild(new MeshInstance3D
            {
                Mesh = _fragmentMesh, MaterialOverride = _fragmentMaterial,
                Scale = new Vector3(s * (0.6f + _rng.NextFloat()), s * (0.12f + 0.3f * _rng.NextFloat()), s * (0.6f + _rng.NextFloat())),
            });
            AddChild(piece);
            piece.GlobalPosition = at + new Vector3(_rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.5f) * size * 3f;
            float a = _rng.NextFloat() * Mathf.Tau;
            var axis = new Vector3(_rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.5f);
            _debris.Add(new Debris
            {
                Pivot = piece,
                Velocity = carried + away * (3f + 6f * _rng.NextFloat()) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1f + 5f * _rng.NextFloat())
                    + Vector3.Up * (3f + 8f * _rng.NextFloat()),
                SpinAxis = axis.LengthSquared() > 1e-4f ? axis.Normalized() : Vector3.Right,
                Spin = 3f + 9f * _rng.NextFloat(),
                Radius = 0.3f * s + 0.05f,
                Ground = ground,
            });
        }
        while (_debris.Count > MaxDebris)
        {
            _debris[0].Pivot.QueueFree();
            _debris.RemoveAt(0);
        }
    }

    /// <summary>A wreck's hull striking the ground: a ring of dust thrown out along where it lies.</summary>
    public void WreckFall(MechNode m, float speed)
    {
        float s = m.Sim.Chassis.Scale, amt = Mathf.Clamp(speed / 8f, 0.4f, 1.6f);
        Vector3 hull = m.Sim.Pose.TorsoWorldPosition.ToGodot();
        float groundY = Battlefield?.Battle.Map.Height(hull.X, hull.Z) ?? 0f;
        for (int k = 0; k < 22; k++)
        {
            float a = _rng.NextFloat() * Mathf.Tau, r = (1.5f + 3f * _rng.NextFloat()) * s, sp = (3f + 5f * _rng.NextFloat()) * amt;
            _dust.Emit(new Vector3(hull.X + Mathf.Cos(a) * r, groundY + 0.4f, hull.Z + Mathf.Sin(a) * r), new Vector3(Mathf.Cos(a) * sp, 0.8f + 1.5f * _rng.NextFloat(), Mathf.Sin(a) * sp),
                max: 1.8f + _rng.NextFloat(), size0: (1.6f + _rng.NextFloat()) * s * amt, grow: 3.4f, opacity: 0.5f, drag: 2f);
        }
        Sparks(hull, 8, 1.5f);
    }

    /// <summary>A burst of electric sparks (severed cabling).</summary>
    public void Sparks(Vector3 at, int count, float reach = 1f)
    {
        for (int k = 0; k < count; k++)
        {
            var dir = new Vector3(_rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.2f, _rng.NextFloat() - 0.5f).Normalized();
            _sparks.Emit(at + dir * 0.2f, dir * (6f + 10f * _rng.NextFloat()) * reach, max: 0.12f + 0.2f * _rng.NextFloat(), size0: 0.22f, grow: -0.3f, opacity: 1f, drag: 3f);
        }
    }

    /// <summary>Where a lost section's wound is: the shoulder of an arm, the knee of a leg, the middle of a torso block.</summary>
    private static Vector3 Wound(MechNode m, MechSection s) => s switch
    {
        MechSection.ArmLeft => m.Rig.Arms[0].Shoulder.GlobalPosition,
        MechSection.ArmRight => m.Rig.Arms[1].Shoulder.GlobalPosition,
        MechSection.LegLeft => m.Rig.Legs[0].Knee.GlobalPosition,
        MechSection.LegRight => m.Rig.Legs[1].Knee.GlobalPosition,
        MechSection.Cockpit => m.Rig.Head.GlobalPosition,
        _ => m.Sim.Pose.HitVolumes[(int)s].Center.ToGodot(),
    };

    private static readonly MechSection[] Limbs =
    {
        MechSection.TorsoLeft, MechSection.TorsoRight, MechSection.ArmLeft, MechSection.ArmRight, MechSection.LegLeft, MechSection.LegRight, MechSection.Cockpit,
    };

    /// <summary>Every lost section keeps smoking, and its severed cables spit sparks now and then.</summary>
    private void WoundSmoke(MechNode m, float dt)
    {
        if (!IsInstanceValid(m)) return;
        foreach (var s in Limbs)
        {
            if (!m.Sim.Damage.IsDestroyed(s)) continue;
            // An arm that went with its side torso smokes from the torso's wound.
            if (s is MechSection.ArmLeft or MechSection.ArmRight && m.Sim.Damage.IsDestroyed(MechDamage.Parent(s))) continue;
            Vector3 at = Wound(m, s);
            if (_rng.NextFloat() < 3.5f * dt)
                _smoke.Emit(at + new Vector3(_rng.NextFloat() - 0.5f, 0.3f, _rng.NextFloat() - 0.5f) * 0.8f,
                    new Vector3(-0.5f, 2f + _rng.NextFloat(), -0.25f), max: 2.2f + _rng.NextFloat() * 1.3f, size0: 0.8f, grow: 2.6f, opacity: 0.45f, drag: 0.4f);
            if (s != MechSection.Cockpit && _rng.NextFloat() < 0.9f * dt) Sparks(at, 3 + (int)(_rng.NextFloat() * 4f), 0.6f);
        }
    }

    public override void _Ready()
    {
        TopLevel = true;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;

        _dust = new PuffPool(this, 120, Billboard(
            ProceduralTextures.RadialPuff(Color.Color8(150, 135, 115, 230), Color.Color8(150, 135, 115, 0)), additive: false));
        _sparks = new PuffPool(this, 80, Billboard(
            ProceduralTextures.RadialPuff(Color.Color8(215, 235, 255, 255), Color.Color8(120, 170, 255, 0)), additive: true));
        _smoke = new PuffPool(this, 260, Billboard(
            ProceduralTextures.RadialPuff(Color.Color8(40, 38, 36, 230), Color.Color8(40, 38, 36, 0)), additive: false));
        var fireGradient = new Gradient
        {
            Offsets = new[] { 0f, 0.35f, 1f },
            Colors = new[] { Color.Color8(255, 240, 200), Color.Color8(255, 150, 40, 217), Color.Color8(255, 60, 0, 0) },
        };
        _fire = new PuffPool(this, 160, Billboard(new GradientTexture2D
        {
            Gradient = fireGradient,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
        }, additive: true));

        var printTex = ProceduralTextures.Footprint();
        for (int i = 0; i < _prints.Length; i++)
        {
            _prints[i] = new Decal
            {
                Size = new Vector3(1.6f, 2.0f, 3.0f), // tall enough to reach a sloped ground
                TextureAlbedo = printTex,
                Modulate = new Color(0.165f, 0.149f, 0.125f, 0.35f),
                Visible = false,
            };
            AddChild(_prints[i]);
        }

        var coreMat = new StandardMaterial3D
        {
            AlbedoColor = new Color("ffd0c0"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        var glowMat = new StandardMaterial3D
        {
            AlbedoColor = new Color("ff2a1a"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        };
        var coreMesh = new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.07f, Height = 1f, RadialSegments = 8, Rings = 1 };
        var glowMesh = new CylinderMesh { TopRadius = 0.28f, BottomRadius = 0.28f, Height = 1f, RadialSegments = 10, Rings = 1 };
        for (int i = 0; i < _beams.Length; i++)
        {
            var b = new Beam
            {
                Core = new MeshInstance3D { Mesh = coreMesh, MaterialOverride = coreMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false },
                Glow = new MeshInstance3D { Mesh = glowMesh, MaterialOverride = (Material)glowMat.Duplicate(), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false },
            };
            AddChild(b.Core);
            AddChild(b.Glow);
            _beams[i] = b;
        }

        _flash = new OmniLight3D { LightColor = new Color("ffa040"), OmniRange = 40f, LightEnergy = 0f, ShadowEnabled = false };
        AddChild(_flash);
    }

    private static StandardMaterial3D Billboard(Texture2D tex, bool additive) => new()
    {
        AlbedoTexture = tex,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        DisableReceiveShadows = true,
    };

    /// <param name="scale">Chassis scale: smaller mechs kick up less dust and leave smaller prints.</param>
    public void Footfall(in Footfall f, float scale = 1f)
    {
        float amt = f.Strength * (0.5f + f.SpeedFraction) * scale;
        Vector3 pos = f.Position.ToGodot();
        if (amt > 0.01f)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = _rng.NextFloat() * Mathf.Tau, sp = (1.5f + _rng.NextFloat() * 2.5f) * amt;
                _dust.Emit(pos + new Vector3(Mathf.Cos(a) * 0.8f, 0.3f, Mathf.Sin(a) * 1.3f),
                    new Vector3(Mathf.Cos(a) * sp, 0.4f + _rng.NextFloat() * 0.9f, Mathf.Sin(a) * sp),
                    max: 1.2f + _rng.NextFloat() * 0.9f, size0: (1f + _rng.NextFloat()) * amt, grow: 3.2f,
                    opacity: 0.55f * Mathf.Min(1f, amt), drag: 2.2f);
            }
        }
        var print = _prints[_nextPrint++ % _prints.Length];
        print.Transform = new Transform3D(new Basis(Vector3.Up, f.Yaw).Scaled(new Vector3(scale, 1f, scale)), pos + new Vector3(0, 0.05f, 0));
        print.Visible = true;
    }

    /// <summary>
    /// One tick of a jump-jet burn: flame tongues from two nozzles low on the back of the pelvis, blasting down, and
    /// dust kicked off the ground below while it is close.
    /// </summary>
    public void JetFlame(MechNode m)
    {
        var sim = m.Sim;
        var c = sim.Chassis;
        var pose = sim.Pose;
        Vector3 pelvis = pose.PelvisPosition.ToGodot();
        var rot = new Basis(pose.PelvisRotation.ToGodot());
        float s = c.Scale;
        // Flames leave the nozzle with the mech's own velocity, or a fast mech trails them like streamers.
        var body = sim.Locomotion.Body;
        Vector3 carried = Logic.Core.MathUtil.Forward(body.Psi).ToGodot() * body.V + new Vector3(0f, body.Vy, 0f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 nozzle = pelvis + rot * new Vector3(side * 0.7f * c.HipWidth, -0.3f * s, 0.9f * s);
            var jitter = new Vector3(_rng.NextFloat() - 0.5f, 0f, _rng.NextFloat() - 0.5f) * 2f;
            _fire.Emit(nozzle, carried + new Vector3(0f, -14f, 0f) + rot * new Vector3(0f, 0f, 4f) + jitter,
                max: 0.12f + _rng.NextFloat() * 0.06f, size0: 0.8f * s, grow: 1.4f, opacity: 0.95f, drag: 1.5f);
        }
        float rate = Engine.PhysicsTicksPerSecond;
        float groundY = sim.Locomotion.Ground?.Height(sim.Locomotion.Body.Position.X, sim.Locomotion.Body.Position.Z) ?? 0f;
        float above = pelvis.Y - groundY;
        if (above < 14f * s && _rng.NextFloat() < 30f / rate)
        {
            float a = _rng.NextFloat() * Mathf.Tau, sp = 4f + 4f * _rng.NextFloat();
            _dust.Emit(new Vector3(pelvis.X, groundY + 0.4f, pelvis.Z), new Vector3(Mathf.Cos(a) * sp, 0.6f, Mathf.Sin(a) * sp),
                max: 1.4f, size0: 1.4f * s, grow: 3f, opacity: 0.45f * (1f - above / (14f * s)), drag: 2f);
        }
    }

    /// <summary>One tick of a flamethrower stream: fire puffs thrown along it, smoke and heat where it lands.</summary>
    public void FlameHold(Vector3 from, Vector3 to, bool hitSomething)
    {
        Vector3 dir = (to - from).Normalized();
        float len = from.DistanceTo(to);
        for (int k = 0; k < 3; k++)
        {
            float t = _rng.NextFloat();
            var jitter = new Vector3(_rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.3f, _rng.NextFloat() - 0.5f) * 1.5f;
            _fire.Emit(from + dir * (len * t * 0.8f), dir * 30f + jitter, max: 0.25f + 0.2f * t, size0: 0.8f + 2.2f * t, grow: 1.8f, opacity: 0.9f, drag: 2.5f);
        }
        if (hitSomething && _rng.NextFloat() < 0.3f)
            _smoke.Emit(to, Vector3.Up * 2f, max: 1.6f, size0: 1f, grow: 3f, opacity: 0.35f, drag: 1f);
    }

    /// <summary>A particle bolt leaving the barrel or striking: a hard blue-white flash and a burst of sparks.</summary>
    public void ParticleFlash(Vector3 at, float size)
    {
        for (int k = 0; k < 6; k++)
            _fire.Emit(at, new Vector3(_rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.2f, _rng.NextFloat() - 0.5f) * 14f * size,
                max: 0.12f, size0: 0.5f * size, grow: 1f, opacity: 1f, drag: 4f);
        _flash.LightColor = new Color("9fd0ff");
        Flash(at, 45f * size, 0.12f);
    }

    /// <summary>A shut-down mech vents: smoke out of its back.</summary>
    public void ShutdownVent(MechNode m)
    {
        if (_rng.NextFloat() > 0.25f) return;
        Vector3 c = m.Sim.Pose.TorsoWorldPosition.ToGodot();
        _smoke.Emit(c + new Vector3(_rng.NextFloat() - 0.5f, 1.5f, _rng.NextFloat() - 0.5f), new Vector3(0f, 3f, 0f),
            max: 2f, size0: 0.9f, grow: 2.5f, opacity: 0.4f, drag: 0.5f);
    }

    /// <summary>A missile leaving its tube: a small flash of exhaust and a puff of smoke.</summary>
    public void MissileLaunch(Vector3 at, Vector3 dir)
    {
        _fire.Emit(at, dir * 6f, max: 0.08f, size0: 0.7f, grow: 1.2f, opacity: 1f, drag: 3f);
        _smoke.Emit(at - dir * 0.5f, -dir * 3f + Vector3.Up, max: 1.2f, size0: 0.6f, grow: 2.5f, opacity: 0.35f, drag: 2f);
    }

    /// <summary>One tick of a missile's flight: its motor glow and, every other tick, a puff of exhaust smoke left behind.</summary>
    public void MissileTrail(Vector3 at, Vector3 vel)
    {
        if (_rng.NextFloat() < 0.5f)
            _smoke.Emit(at, vel * 0.02f + Vector3.Up * 0.3f, max: 1.4f + _rng.NextFloat() * 0.6f, size0: 0.45f, grow: 3f, opacity: 0.3f, drag: 1.5f);
    }

    /// <summary>A point-defense turret's tracer burst to a missile it kills, and the missile popping.</summary>
    public void PointDefenseShot(Vector3 from, Vector3 to)
    {
        BeamShot(from, to, 0.08f, new Color("ffe28a"), 0.25f);
        _fire.Emit(to, Vector3.Zero, max: 0.15f, size0: 0.9f, grow: 1.5f, opacity: 1f, drag: 0f);
        _smoke.Emit(to, Vector3.Up, max: 1f, size0: 0.6f, grow: 2.5f, opacity: 0.4f, drag: 1f);
    }

    /// <summary>Cannon muzzle blast: fire puffs along the barrel, a dust puff and a flash.</summary>
    /// <param name="weight">Visual weight relative to the cannon (1); a siege cannon is ~2.3, an autocannon ~0.5.</param>
    public void MuzzleBlast(Vector3 at, Vector3 dir, float weight = 1f)
    {
        for (int k = 0; k < 3; k++)
            _fire.Emit(at + dir * (k * 0.5f * weight), Vector3.Zero, max: 0.09f * weight, size0: (1.6f - k * 0.3f) * weight, grow: 1.2f, opacity: 1f, drag: 0f);
        _dust.Emit(at, new Vector3(dir.X * 3f, 0.6f, dir.Z * 3f), max: 1.2f, size0: 0.8f * weight, grow: 2.5f, opacity: 0.35f, drag: 2.2f);
        Flash(at, 30f * weight, 0.07f);
    }

    /// <summary>Prototype sizes: 0 laser hit, 1 shell, 1.5 legs, 2 arm, 3 mech destroyed.</summary>
    public void Explosion(Vector3 at, float size)
    {
        int fire = 3 + Mathf.RoundToInt(size * 3);
        for (int k = 0; k < fire; k++)
        {
            var jitter = new Vector3(_rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.5f, _rng.NextFloat() - 0.5f) * size;
            _fire.Emit(at + jitter, new Vector3((_rng.NextFloat() - 0.5f) * 4f * size, _rng.NextFloat() * 3f, (_rng.NextFloat() - 0.5f) * 4f * size),
                max: 0.3f + _rng.NextFloat() * 0.35f, size0: 0.8f + size, grow: 1.6f, opacity: 1f, drag: 3f);
        }
        int dust = 1 + Mathf.RoundToInt(size * 2);
        for (int k = 0; k < dust; k++)
        {
            float a = _rng.NextFloat() * Mathf.Tau;
            _dust.Emit(at, new Vector3(Mathf.Cos(a) * 3f, 1f + _rng.NextFloat() * 2f, Mathf.Sin(a) * 3f),
                max: 1.6f + _rng.NextFloat(), size0: 0.6f + size * 0.6f, grow: 3f, opacity: 0.55f, drag: 2.2f);
        }
        Flash(at, 15f + size * 25f, 0.08f + size * 0.03f);
    }

    /// <summary>Visual reaction to a hit that destroyed something.</summary>
    public void OnDamaged(MechNode mech, in DamageReport r, Vector3 at)
    {
        if (!r.SectionDestroyed) return;
        if (r.Applied != MechSection.Cockpit) Sparks(at, 14);
        Vector3 torso = mech.Sim.Pose.HitVolumes[(int)MechSection.Torso].Center.ToGodot();
        // A torso section or a leg tears: its armour stays on, burnt, and fragments fly.
        if (r.Applied is not (MechSection.ArmLeft or MechSection.ArmRight or MechSection.Cockpit) && Battlefield?.Battle.Map is { } map)
        {
            var body = mech.Locomotion.Body;
            Vector3 carried = body.V * new Vector3(-Mathf.Sin(body.Psi), 0f, -Mathf.Cos(body.Psi));
            Vector3 centre = mech.Sim.Pose.HitVolumes[(int)r.Applied].Center.ToGodot();
            Fragments(centre, torso, carried, r.Applied == MechSection.Torso ? 26 : 14, 0.55f * mech.Sim.Chassis.Scale, p => map.Height(p.X, p.Z));
        }
        switch (r.Applied)
        {
            case MechSection.ArmLeft or MechSection.ArmRight: Explosion(at, 2f); break;
            case MechSection.TorsoLeft or MechSection.TorsoRight:
                Explosion(at, 2.5f);
                if (r.ArmLost is { } arm) _delayed.Add((_time + 0.15f, mech.Sim.Pose.HitVolumes[(int)arm].Center.ToGodot(), 1.6f));
                break;
            case MechSection.LegLeft or MechSection.LegRight: Explosion(at, 1.5f); break;
            case MechSection.Cockpit: Explosion(at, 0.3f); break; // canopy burst; the frame stays intact
            case MechSection.Torso:
                Explosion(torso, 3f);
                _delayed.Add((_time + 0.25f, torso, 2f));
                break;
        }
    }

    /// <param name="glow">Beam glow colour (team accent); default red.</param>
    public void BeamShot(Vector3 from, Vector3 to, float duration, Color? glow = null, float weight = 1f)
    {
        var b = _beams[_nextBeam++ % _beams.Length];
        ((StandardMaterial3D)b.Glow.MaterialOverride).AlbedoColor = glow?.Lightened(0.15f) ?? new Color("ff2a1a");
        var seg = GodotConv.Segment(from, to);
        float wgt = Mathf.Clamp(weight, 0.5f, 2f);
        b.Core.Transform = new Transform3D(seg.Basis * Basis.FromScale(new Vector3(wgt, 1f, wgt)), seg.Origin);
        b.Glow.Transform = b.Core.Transform;
        b.Core.Visible = b.Glow.Visible = true;
        b.T = b.Duration = duration;
        b.Held = false;
        Flash(from, 20f * Mathf.Clamp(weight, 0.5f, 1.5f), 0.12f);
    }

    /// <summary>
    /// One tick of a burning beam, keyed per shooter weapon: keeps the same beam lit and tracking the muzzle, with a
    /// slight width flicker, and throws sparks (or dust off the ground) where it touches.
    /// </summary>
    public void BeamHold(int key, Vector3 from, Vector3 to, bool start, bool hitMech, bool hitGround, Color? glow = null, float weight = 1f)
    {
        if (start || !_held.TryGetValue(key, out var b) || !b.Held)
        {
            b = _beams[_nextBeam++ % _beams.Length];
            foreach (var (k, v) in _held) if (v == b) { _held.Remove(k); break; }
            _held[key] = b;
            ((StandardMaterial3D)b.Glow.MaterialOverride).AlbedoColor = glow?.Lightened(0.15f) ?? new Color("ff2a1a");
            b.Held = true;
            if (start) Flash(from, 25f * Mathf.Clamp(weight, 0.5f, 1.5f), 0.15f);
        }
        var seg = GodotConv.Segment(from, to);
        float wgt = Mathf.Clamp(weight, 0.5f, 2f) * (0.85f + 0.3f * _rng.NextFloat());
        b.Core.Transform = new Transform3D(seg.Basis * Basis.FromScale(new Vector3(wgt, 1f, wgt)), seg.Origin);
        b.Glow.Transform = b.Core.Transform;
        b.Core.Visible = b.Glow.Visible = true;
        b.T = b.Duration = HeldFade;

        float rate = Engine.PhysicsTicksPerSecond;
        if (hitMech && _rng.NextFloat() < 40f / rate)
            _fire.Emit(to, new Vector3(_rng.NextFloat() - 0.5f, _rng.NextFloat() + 0.3f, _rng.NextFloat() - 0.5f) * 5f,
                max: 0.15f + _rng.NextFloat() * 0.15f, size0: 0.35f * weight, grow: 0.5f, opacity: 1f, drag: 4f);
        else if (hitGround && _rng.NextFloat() < 15f / rate)
            _dust.Emit(to, new Vector3(_rng.NextFloat() - 0.5f, 1.2f, _rng.NextFloat() - 0.5f) * 1.5f,
                max: 1f, size0: 0.5f * weight, grow: 2.5f, opacity: 0.4f, drag: 2f);
    }

    /// <summary>Intensity uses the prototype's numbers; scaled to Godot light energy here.</summary>
    private void Flash(Vector3 at, float intensity, float duration)
    {
        if (_flashT <= 0f) _flash.LightColor = new Color("ffa040");
        // Don't let a small flash cut off a bigger one that is still bright.
        if (_flashT > 0f && intensity / 6f < _flashEnergy * (_flashT / _flashMax)) return;
        _flash.Position = at;
        _flashEnergy = intensity / 6f;
        _flashT = _flashMax = duration;
    }

    /// <summary>Wrecks smoke heavily and burn for a few seconds; badly damaged torsos trail light smoke.</summary>
    private void DamageSmoke(MechNode m, float dt)
    {
        if (!IsInstanceValid(m)) return;
        var sim = m.Sim;
        bool wreck = sim.Damage.Status == MechStatus.Destroyed;
        bool damaged = sim.Damage.Fraction(MechSection.Torso) < 0.35f;
        if (!wreck && !damaged) return;

        Vector3 c = sim.Pose.HitVolumes[(int)MechSection.Torso].Center.ToGodot();
        if (_rng.NextFloat() < (wreck ? 21f : 7f) * dt)
            _smoke.Emit(c + new Vector3(_rng.NextFloat() - 0.5f, 1f, _rng.NextFloat() - 0.5f),
                new Vector3(-0.6f, 2.2f + _rng.NextFloat(), -0.3f),
                max: 2.5f + _rng.NextFloat() * 1.5f, size0: 1.2f, grow: 3.5f, opacity: wreck ? 0.55f : 0.35f, drag: 0.4f);
        if (wreck && sim.Locomotion.CollapseTime < 3f && _rng.NextFloat() < 15f * dt)
            _fire.Emit(c + new Vector3((_rng.NextFloat() - 0.5f) * 2f, _rng.NextFloat() * 2f, (_rng.NextFloat() - 0.5f) * 2f),
                new Vector3(0f, 2f, 0f), max: 0.4f, size0: 1.2f, grow: 1.5f, opacity: 0.9f, drag: 1f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        for (int i = _delayed.Count - 1; i >= 0; i--)
        {
            if (_delayed[i].At > _time) continue;
            Explosion(_delayed[i].Pos, _delayed[i].Size);
            _delayed.RemoveAt(i);
        }
        if (Battlefield != null)
            foreach (var m in Battlefield.Mechs)
            {
                DamageSmoke(m, dt);
                WoundSmoke(m, dt);
            }
        UpdateDebris(dt);
        _sparks.Update(dt);
        _dust.Update(dt);
        _fire.Update(dt);
        _smoke.Update(dt);

        foreach (var b in _beams)
        {
            if (b.T <= 0f) continue;
            b.T -= dt;
            // Held beams stay fully lit between ticks and only fade once the refreshes stop.
            float o = b.Held ? (b.T > 0f ? 1f : 0f) : Mathf.Max(0f, b.T / b.Duration);
            b.Core.Transparency = 1f - o;
            b.Glow.Transparency = 1f - 0.8f * o;
            if (b.T <= 0f)
            {
                b.Core.Visible = b.Glow.Visible = false;
                b.Held = false;
            }
        }

        if (_flashT > 0f)
        {
            _flashT -= dt;
            _flash.LightEnergy = _flashEnergy * Mathf.Max(0f, _flashT / _flashMax);
        }
        else _flash.LightEnergy = 0f;
    }
}
