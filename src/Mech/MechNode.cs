using System.Collections.Generic;
using Godot;
using IronFeud.Core;
using IronFeud.Logic.AI;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Mech;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Logic.Mech.Weapons;

namespace IronFeud.Mech;

/// <summary>
/// Renders one <see cref="BattleUnit"/>: builds the rig, poses it after every battle tick and shows a name tag.
/// The simulation lives in <see cref="BattleSim"/>; a pilot (player or AI) writes <see cref="PilotInput"/>.
/// The node's own transform tracks the body (ground position + leg heading).
/// </summary>
public partial class MechNode : Node3D
{
    [ExportGroup("Gait feel")]
    [Export(PropertyHint.Range, "0,2,0.01")] public float Sway { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,2,0.01")] public float Bob { get; set; } = 1f;
    [Export(PropertyHint.Range, "0.3,1.6,0.01")] public float Lift { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,2,0.01")] public float Impact { get; set; } = 1f;
    [Export(PropertyHint.Range, "0,2.5,0.01")] public float Jank { get; set; } = 1f;

    /// <summary>Set before the node enters the tree.</summary>
    public BattleUnit Unit = null!;
    public Color Accent = MechRig.DefaultAccent;

    /// <summary>Base paint of the modelled parts (the accent is their pattern colour).</summary>
    public Color BaseColor = MechRig.DefaultBase;

    public MechSim Sim => Unit.Sim;
    public MechLocomotion Locomotion => Sim.Locomotion;
    public MechWeapons Weapons => Sim.Weapons;
    public MechRig Rig { get; private set; } = null!;
    public Label3D Tag { get; private set; } = null!;

    public MechInput PilotInput
    {
        get => Unit.Input;
        set => Unit.Input = value;
    }

    private double _tagTimer;

    public override void _Ready()
    {
        Name = Unit.Name;
        ProcessPhysicsPriority = -10; // after pilots, before the battle tick
        Rig = MechRig.Build(this, Sim.Chassis, Accent, BaseColor);
        PaintNumber();
        SyncSectionVisibility();

        Tag = new Label3D
        {
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            FixedSize = true,
            PixelSize = 0.0011f,
            FontSize = 26,
            OutlineSize = 8,
            Modulate = Accent.Lightened(0.35f),
            Position = new Vector3(0f, 13f * Sim.Chassis.Scale, 0f),
            RenderPriority = 10,
            OutlineRenderPriority = 9,
        };
        AddChild(Tag);
        UpdateTag();

        SyncFromSimulation();
        ResetPhysicsInterpolation();
        Rig.Pelvis.ResetPhysicsInterpolation();
    }

    public override void _PhysicsProcess(double delta)
    {
        var t = Sim.Chassis;
        t.Sway = Sway;
        t.Bob = Bob;
        t.Lift = Lift;
        t.Impact = Impact;
        t.Jank = Jank;
    }

    public override void _Process(double delta)
    {
        _tagTimer -= delta;
        if (_tagTimer > 0) return;
        _tagTimer = 0.15;
        UpdateTag();
    }

    /// <summary>Called by the battlefield after each battle tick.</summary>
    public void SyncFromSimulation()
    {
        var body = Locomotion.Body;
        GlobalTransform = new Transform3D(new Basis(Vector3.Up, body.Psi), body.Position.ToGodot());
        Rig.Apply(Sim.Pose, 1f - Locomotion.CollapseAmount);
        if (Rig.Modelled) Rig.PaintMaterial.SetShaderParameter("feet_y", body.Position.Y); // dust is thick at the feet

    }

    public void OnDamaged(in DamageReport report)
    {
        if (report.SectionDestroyed) SyncSectionVisibility();
        UpdateTag();
    }

    /// <summary>The unit's number in its team (1-based), painted on the hull at the model's marking spots; 0 = none.</summary>
    public int Number;

    /// <summary>The number's paint: an off-white that still reads on the base and the pattern colour.</summary>
    [Export] public Color NumberColor = new(0.86f, 0.85f, 0.8f, 0.9f);

    /// <summary>
    /// Projects the unit number onto the hull at each of the model's marking anchors (Decal__ nodes: -Z out of the
    /// surface, +Y up, scale = height in metres). Shallow, so it never shows through on the far side.
    /// </summary>
    private void PaintNumber()
    {
        if (Number <= 0 || Rig.Decals.Count == 0) return;
        var texture = ProceduralTextures.Number(Number);
        float aspect = (float)texture.GetWidth() / texture.GetHeight();
        foreach (var (name, joint, local) in Rig.Decals)
        {
            float height = local.Basis.Scale.X / Rig.Scale;
            var anchor = new Node3D { Name = "Number_" + name, Transform = new Transform3D(local.Basis.Orthonormalized(), local.Origin) };
            joint.AddChild(anchor);
            anchor.AddChild(new Decal
            {
                // Seen from outside: right is the anchor's -X, the projection runs along its +Z (into the surface).
                Transform = new Transform3D(new Basis(new Vector3(-1, 0, 0), new Vector3(0, 0, -1), new Vector3(0, -1, 0)), Vector3.Zero),
                Size = new Vector3(height * aspect, 0.7f / Rig.Scale, height),
                TextureAlbedo = texture,
                Modulate = NumberColor,
                NormalFade = 0.4f,
                UpperFade = 0.05f,
                LowerFade = 0.05f,
                DistanceFadeEnabled = true,
                DistanceFadeBegin = 180f,
                DistanceFadeLength = 40f,
            });
        }
    }

    private bool[]? _wreckTwin;

    /// <summary>Burnt plate: what the armour of a destroyed section looks like.</summary>
    private static readonly StandardMaterial3D Charred = new() { AlbedoColor = new Color("161412"), Roughness = 1f, Metallic = 0.1f };

    /// <summary>Parts and weapons that just came off a modelled mech (still at their last place): the effects make debris of them.</summary>
    public event System.Action<MechNode, List<Node3D>>? PartsShed;

    /// <summary>
    /// Shows the damage on the body. A modelled mech follows <see cref="SectionVisibility"/> part by part (arms come
    /// off and leave a stump, torsos and legs are stripped to the frame) and drops the weapons of lost sections; a
    /// box-dressed one just loses its arms.
    /// </summary>
    private void SyncSectionVisibility()
    {
        if (!Rig.Modelled)
        {
            Rig.Arms[0].Shoulder.Visible = !Sim.Damage.IsDestroyed(MechSection.ArmLeft);
            Rig.Arms[1].Shoulder.Visible = !Sim.Damage.IsDestroyed(MechSection.ArmRight);
            return;
        }
        var parts = Rig.Parts;
        if (_wreckTwin == null)
        {
            _wreckTwin = new bool[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i].Name;
                if (p.Wreck) continue;
                foreach (var (o, _) in parts)
                    if (o.Wreck && o.Joint == p.Joint && o.Section == p.Section && o.Name == p.Name) _wreckTwin[i] = true;
            }
        }
        List<Node3D>? shed = null;
        void Show(Node3D node, bool visible)
        {
            if (node.Visible && !visible) (shed ??= new()).Add(node);
            node.Visible = visible;
        }
        for (int i = 0; i < parts.Count; i++)
        {
            Show(parts[i].Node, SectionVisibility.Visible(parts[i].Name, _wreckTwin[i], Sim.Damage.IsDestroyed));
            // The armour of a destroyed torso section or leg stays on, burnt black.
            if (parts[i].Node is MeshInstance3D mesh && mesh.MaterialOverride != Charred && SectionVisibility.Charred(parts[i].Name, Sim.Damage.IsDestroyed))
                mesh.MaterialOverride = Charred;
        }
        foreach (var (index, weapon) in Rig.Weapons)
            Show(weapon, !Sim.Damage.IsDestroyed(Sim.Weapons.Mounts[index].Section));
        if (shed != null) PartsShed?.Invoke(this, shed);
    }

    private void UpdateTag()
    {
        var d = Sim.Damage;
        string who = Unit.Ai is { } ai ? $"{Unit.Name} · {ai.Skill.Name} {ai.Personality.Name}" : Unit.Name;
        if (Sim.Chassis.Class != ChassisClass.Medium && Unit.Name != Sim.Chassis.Name) who += $" · {Sim.Chassis.Name}";
        string state = d.Status switch
        {
            MechStatus.Destroyed => "DESTROYED",
            MechStatus.PilotKilled => "PILOT KILLED",
            _ when Sim.Shutdown => "SHUTDOWN",
            _ when Sim.Staggered => "STAGGERED",
            _ => Unit.Ai is { } a ? AiPilot.Name(a.Action) + (a.TwistingAway ? " · twist-away" : "") : "",
        };
        int bars = Mathf.CeilToInt(d.Fraction(MechSection.Torso) * 10f);
        Tag.Text = $"{who}\n{new string('▮', bars)}{new string('▯', 10 - bars)}\n{state}";
        Tag.Modulate = d.IsOut ? new Color(0.6f, 0.6f, 0.6f, 0.7f) : Accent.Lightened(0.35f);
    }
}
