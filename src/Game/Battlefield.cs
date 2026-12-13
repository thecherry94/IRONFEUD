using System;
using System.Collections.Generic;
using Godot;
using IronFeud.Audio;
using IronFeud.Core;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Logic.Mech.Weapons;
using IronFeud.Mech;

namespace IronFeud.Game;

/// <summary>What a ray struck: world geometry, or a mech's hit volume.</summary>
public struct BattleHit
{
    public Vector3 Point;
    public float Distance;
    public MechNode? Mech;
    public MechSection Section;
    public Structure? Structure;
}

/// <summary>
/// Godot side of a <see cref="BattleSim"/>: steps it at the physics tick (after the pilots have written their input),
/// poses the mech views, draws shells and turns battle events into effects. All game rules live in the BattleSim.
/// </summary>
public partial class Battlefield : Node3D
{
    public static readonly Color[] TeamAccent = { new("c46a2c"), new("2c7ac4") };

    /// <summary>Base paint per team for modelled mechs: a warm olive drab and a cold slate.</summary>
    public static readonly Color[] TeamBase = { new("5f6652"), new("505c66") };
    public static readonly Color[] TeamColor = { new("ff9a4a"), new("5ab4ff") };
    public static readonly string[] TeamName = { "ALPHA", "BRAVO" };

    public BattleSim Battle { get; private set; } = null!;

    /// <summary>Set before <see cref="Begin"/> when the battle belongs to a mission: the mission is stepped, and steps the battle.</summary>
    public RaidMission? Mission;
    public Effects? Effects;
    public AudioDirector? Audio;

    private readonly List<MechNode> _mechs = new();
    private readonly Dictionary<BattleUnit, MechNode> _nodes = new();
    private readonly Dictionary<int, MeshInstance3D> _shells = new();
    private readonly Stack<MeshInstance3D> _shellPool = new();
    private readonly HashSet<int> _liveShells = new();
    private Mesh _shellMesh = null!;
    private Material _shellMaterial = null!, _boltMaterial = null!, _incendiaryMaterial = null!;

    private HitMarks? _marks;

    public IReadOnlyList<MechNode> Mechs => _mechs;

    /// <summary>A hit was applied: mech, report, world point, attacker (if known).</summary>
    public event Action<MechNode, DamageReport, Vector3, MechNode?>? Damaged;

    public override void _Ready()
    {
        _shellMesh = new BoxMesh { Size = new Vector3(0.18f, 0.18f, 6f) };
        _shellMaterial = new StandardMaterial3D { AlbedoColor = new Color("ffd27a"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        _boltMaterial = new StandardMaterial3D { AlbedoColor = new Color("bfe4ff"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        _incendiaryMaterial = new StandardMaterial3D { AlbedoColor = new Color("ff7a2a"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
    }

    /// <summary>Takes over a battle and builds a view for each of its units. Call once, after adding this node.</summary>
    public void Begin(BattleSim battle, bool teamColors = true)
    {
        Battle = battle;
        battle.Damaged += OnDamaged;
        _marks = new HitMarks { Name = "HitMarks" };
        AddChild(_marks);
        battle.Scarred += (unit, mark) => { if (NodeOf(unit) is { } node) _marks.Add(node, mark); };
        _teamColors = teamColors;
        foreach (var u in battle.Units) AddNode(u);
        foreach (var s in battle.Structures) AddStructure(s);
        battle.StructureDamaged += OnStructureDamaged;
    }

    private bool _teamColors;
    private readonly Dictionary<int, int> _perTeam = new();

    /// <summary>A view for one unit: those there at the start, and those that join later (reinforcements).</summary>
    private void AddNode(BattleUnit u)
    {
        _perTeam[u.Team] = _perTeam.GetValueOrDefault(u.Team) + 1;
        var node = new MechNode
        {
            Unit = u,
            Number = _perTeam[u.Team],
            Accent = _teamColors ? TeamAccent[u.Team % 2] : MechRig.DefaultAccent,
            BaseColor = _teamColors ? TeamBase[u.Team % 2] : MechRig.DefaultBase,
        };
        node.PartsShed += (mech, parts) => Effects?.Shed(mech, parts, p => Battle.Map.Height(p.X, p.Z));
        AddChild(node);
        // A pilot sees no name, health bar or intent floating over an enemy: that comes from sensors (scan, HUD).
        if (Mission is { Leader.Ai: null } && u.Team != Mission.Leader.Team) node.Tag.Visible = false;
        _nodes[u] = node;
        _mechs.Add(node);
        Audio?.Attach(node);
    }

    private readonly Dictionary<Structure, Node3D> _structures = new();

    /// <summary>
    /// A structure's view: its box as a concrete block with a lit band in its side's colour, a plant deck and a mast
    /// on top (dressing: only the block takes hits). Shot down, it collapses to a low dark heap.
    /// </summary>
    private void AddStructure(Structure s)
    {
        var root = new Node3D { Name = s.Name.Replace(' ', '_'), Position = s.Box.Center.ToGodot() };
        Vector3 size = s.Box.Size.ToGodot();
        var concrete = new StandardMaterial3D { AlbedoColor = new Color("4c4f52"), Roughness = 0.9f };
        var steel = new StandardMaterial3D { AlbedoColor = new Color("2e3236"), Roughness = 0.6f, Metallic = 0.5f };
        Color accent = TeamColor[s.Team % 2];
        var band = new StandardMaterial3D { AlbedoColor = accent, EmissionEnabled = true, Emission = accent, EmissionEnergyMultiplier = 1.6f };
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = concrete });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(size.X + 0.3f, 0.8f, size.Z + 0.3f) }, MaterialOverride = band, Position = Vector3.Up * (size.Y * 0.28f) });
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(size.X * 0.55f, 3f, size.Z * 0.55f) }, MaterialOverride = steel, Position = Vector3.Up * (size.Y * 0.5f + 1.5f) });
        root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.45f, Height = 16f, RadialSegments = 8 }, MaterialOverride = steel, Position = Vector3.Up * (size.Y * 0.5f + 11f) });
        AddChild(root);
        _structures[s] = root;
    }

    private void OnStructureDamaged(Structure s, float amount, System.Numerics.Vector3 at, BattleUnit? attacker)
    {
        if (!s.Destroyed || !_structures.TryGetValue(s, out var root) || root.Scale.Y < 1f) return;
        root.Scale = new Vector3(1.15f, 0.22f, 1.15f);
        root.Position = new Vector3(root.Position.X, s.Box.Min.Y + 0.11f * s.Box.Size.Y + 1f, root.Position.Z);
        var burnt = new StandardMaterial3D { AlbedoColor = new Color("1d1c1b"), Roughness = 1f };
        foreach (var child in root.GetChildren())
            if (child is MeshInstance3D mesh) mesh.MaterialOverride = burnt;
        if (_silent) return;
        Vector3 c = s.Box.Center.ToGodot();
        Effects?.Explosion(c, 4f);
        Effects?.Explosion(c + new Vector3(4f, 3f, -3f), 2.5f);
        Effects?.Explosion(c + new Vector3(-5f, -2f, 4f), 2.5f);
        Audio?.Impact(WeaponSpec.SiegeCannon, c, true, 1f);
    }

    private bool _silent;

    /// <summary>
    /// Plays the battle forward without showing it (to start watching at a later moment): the same fixed steps the
    /// physics tick would take, with effects and sound held back; lost sections and hit marks are kept.
    /// </summary>
    public void FastForward(float seconds)
    {
        _silent = true;
        float h = 1f / Engine.PhysicsTicksPerSecond;
        while (Battle.Time < seconds - h * 0.5f && !Battle.Over) Step(h);
        _silent = false;
        foreach (var m in _mechs) m.SyncFromSimulation();
    }

    private void Step(float h)
    {
        if (Mission != null) Mission.Step(h);
        else Battle.Step(h);
    }

    public MechNode? NodeOf(BattleUnit? u) => u != null && _nodes.TryGetValue(u, out var n) ? n : null;

    public override void _PhysicsProcess(double delta)
    {
        if (Battle == null) return;
        Step((float)delta);
        while (_mechs.Count < Battle.Units.Count) AddNode(Battle.Units[_mechs.Count]);

        foreach (var m in _mechs)
        {
            m.SyncFromSimulation();
            if (m.Locomotion.JetsBurning) Effects?.JetFlame(m);
            if (m.Sim.Shutdown) Effects?.ShutdownVent(m);
            if (m.Locomotion.WreckImpact > 0f)
            {
                Effects?.WreckFall(m, m.Locomotion.WreckImpact);
                // The hull hitting the ground sounds like a very heavy footfall where it lands.
                var hull = m.Sim.Pose.TorsoWorldPosition;
                Audio?.Footfall(m, new IronFeud.Logic.Mech.Footfall { Position = new System.Numerics.Vector3(hull.X, Battle.Map.Height(hull.X, hull.Z), hull.Z), Strength = 2.5f, SpeedFraction = 1f });
            }
            foreach (var f in m.Locomotion.Footfalls)
            {
                Effects?.Footfall(f, m.Sim.Chassis.Scale);
                Audio?.Footfall(m, f);
            }
        }

        foreach (var e in Battle.Events)
        {
            Vector3 from = e.From.ToGodot(), at = e.Point.ToGodot();
            switch (e.Kind)
            {
                case BattleEventKind.ShellFired when e.Shot.Spec.DisruptTime > 0f:
                    Effects?.ParticleFlash(from, 1f);
                    Audio?.Shot(e.Shot.Spec, from);
                    break;
                case BattleEventKind.ShellFired:
                    Effects?.MuzzleBlast(from, e.Shot.Direction.ToGodot(), Weight(e.Shot.Spec));
                    Audio?.Shot(e.Shot.Spec, from);
                    break;
                case BattleEventKind.Beam when e.Shot.Phase == ShotPhase.Single:
                    Effects?.BeamShot(from, at, e.Shot.Spec.BeamVisualTime, NodeOf(e.Shooter)?.Accent, Weight(e.Shot.Spec));
                    Audio?.Shot(e.Shot.Spec, from);
                    break;
                case BattleEventKind.Beam:
                {
                    int key = e.Shooter.Id * 8 + e.Shot.Weapon;
                    bool start = e.Shot.Phase == ShotPhase.Start;
                    if (e.Shot.Spec.Flame) Effects?.FlameHold(from, at, e.Hit);
                    else Effects?.BeamHold(key, from, at, start, e.Target != null, e.Hit && e.Target == null, NodeOf(e.Shooter)?.Accent, Weight(e.Shot.Spec));
                    Audio?.BeamHold(key, e.Shot.Spec, from, start);
                    break;
                }
                case BattleEventKind.Impact:
                {
                    // Size 1 = the cannon's shell, by the damage the round carried (a pulse, one missile of a salvo);
                    // beams leave smaller scorches.
                    // Missiles land as a barrage: each round at least a third of a shell, or a salvo reads as patter.
                    float share = e.Shot.DamageFraction;
                    float size = Mathf.Sqrt(e.Shot.Spec.Damage * share / WeaponSpec.Cannon.Damage) * (e.Shot.Spec.Kind == WeaponKind.Beam ? 0.35f : 1f);
                    if (e.Shot.Spec.Kind == WeaponKind.Missile) size = Mathf.Max(size, 0.6f);
                    if (e.Shot.Spec.DisruptTime > 0f) Effects?.ParticleFlash(at, 1.2f);
                    Effects?.Explosion(at, size);
                    Audio?.Impact(e.Shot.Spec, at, e.Target != null, Mathf.Max(share, e.Shot.Spec.Kind == WeaponKind.Missile ? 0.35f : 0f));
                    break;
                }
                case BattleEventKind.MissileFired:
                    Effects?.MissileLaunch(from, e.Shot.Direction.ToGodot());
                    Audio?.MissileLaunch(e.Shot.Spec, from);
                    break;
                case BattleEventKind.PointDefense:
                    Effects?.PointDefenseShot(from, at);
                    Audio?.PointDefense(from);
                    break;
            }
        }
        DrawShells();
        DrawMissiles();
    }

    private readonly Dictionary<int, MeshInstance3D> _missiles = new();
    private readonly Stack<MeshInstance3D> _missilePool = new();
    private readonly HashSet<int> _liveMissiles = new();
    private Mesh? _missileMesh;

    /// <summary>Missiles in flight: a slim body pointed along its velocity, with an exhaust trail.</summary>
    private void DrawMissiles()
    {
        _missileMesh ??= new BoxMesh { Size = new Vector3(0.22f, 0.22f, 1.8f) };
        _liveMissiles.Clear();
        foreach (var m in Battle.Missiles)
        {
            _liveMissiles.Add(m.Id);
            bool fresh = !_missiles.TryGetValue(m.Id, out var mesh);
            if (fresh)
            {
                mesh = _missilePool.Count > 0 ? _missilePool.Pop() : NewMissileMesh();
                _missiles[m.Id] = mesh;
                mesh.Visible = true;
            }
            Vector3 pos = m.Position.ToGodot(), vel = m.Velocity.ToGodot(), dir = vel.Normalized();
            Vector3 up = Mathf.Abs(dir.Y) > 0.99f ? Vector3.Right : Vector3.Up;
            mesh!.Transform = new Transform3D(Basis.LookingAt(dir, up), pos);
            if (fresh) mesh.ResetPhysicsInterpolation();
            Effects?.MissileTrail(pos - dir * 1f, vel);
        }
        if (_missiles.Count == _liveMissiles.Count) return;
        foreach (var id in new List<int>(_missiles.Keys))
        {
            if (_liveMissiles.Contains(id)) continue;
            _missiles[id].Visible = false;
            _missilePool.Push(_missiles[id]);
            _missiles.Remove(id);
        }
    }

    private MeshInstance3D NewMissileMesh()
    {
        var mi = new MeshInstance3D { Mesh = _missileMesh, MaterialOverride = _shellMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, TopLevel = true };
        AddChild(mi);
        return mi;
    }

    private void OnDamaged(BattleUnit unit, DamageReport report, System.Numerics.Vector3 at, BattleUnit? attacker)
    {
        var node = NodeOf(unit);
        if (node == null) return;
        node.OnDamaged(report);
        _marks?.OnDamaged(node, report);
        if (_silent) return;
        Effects?.OnDamaged(node, report, at.ToGodot());
        Audio?.OnDamaged(node, report, at.ToGodot());
        Damaged?.Invoke(node, report, at.ToGodot(), NodeOf(attacker));
    }

    private void DrawShells()
    {
        _liveShells.Clear();
        foreach (var s in Battle.Shells)
        {
            _liveShells.Add(s.Id);
            bool fresh = !_shells.TryGetValue(s.Id, out var mesh);
            if (fresh)
            {
                mesh = _shellPool.Count > 0 ? _shellPool.Pop() : NewShellMesh();
                _shells[s.Id] = mesh;
                mesh.Visible = true;
                // Particle bolts glow blue-white, incendiary rounds orange, everything else is a yellow tracer.
                mesh.MaterialOverride = s.State.Spec.DisruptTime > 0f ? _boltMaterial : s.State.Spec.HeatToTarget > 0f ? _incendiaryMaterial : _shellMaterial;
            }
            Vector3 pos = s.State.Position.ToGodot(), dir = s.State.Velocity.ToGodot().Normalized();
            Vector3 up = Mathf.Abs(dir.Y) > 0.99f ? Vector3.Right : Vector3.Up;
            float k = s.State.Spec.Caliber / WeaponSpec.Cannon.Caliber;
            mesh!.Transform = new Transform3D(Basis.LookingAt(dir, up) * Basis.FromScale(new Vector3(k, k, Mathf.Sqrt(k))), pos);
            if (fresh) mesh.ResetPhysicsInterpolation();
        }
        if (_shells.Count == _liveShells.Count) return;
        foreach (var id in new List<int>(_shells.Keys))
        {
            if (_liveShells.Contains(id)) continue;
            _shells[id].Visible = false;
            _shellPool.Push(_shells[id]);
            _shells.Remove(id);
        }
    }

    /// <summary>Visual weight of a weapon relative to the cannon (1): sizes flashes, beams and impacts.</summary>
    private static float Weight(WeaponSpec spec) => Mathf.Sqrt(spec.Damage / WeaponSpec.Cannon.Damage);

    private MeshInstance3D NewShellMesh()
    {
        var mi = new MeshInstance3D { Mesh = _shellMesh, MaterialOverride = _shellMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, TopLevel = true };
        AddChild(mi);
        return mi;
    }

    /// <summary>Nearest hit along a ray (unit direction) against the map and every mech except <paramref name="ignore"/>.</summary>
    public bool Raycast(Vector3 from, Vector3 dir, float maxDistance, MechNode? ignore, out BattleHit hit)
    {
        bool found = Battle.Raycast(from.ToLogic(), dir.ToLogic(), maxDistance, ignore?.Unit, out var h);
        hit = new BattleHit { Point = h.Point.ToGodot(), Distance = h.Distance, Mech = NodeOf(h.Unit), Section = h.Section, Structure = h.Structure };
        return found;
    }
}
