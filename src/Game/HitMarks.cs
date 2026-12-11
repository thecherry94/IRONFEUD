using System.Collections.Generic;
using Godot;
using IronFeud.Core;
using IronFeud.Logic.Battle;
using IronFeud.Logic.Core;
using IronFeud.Logic.Mech.Damage;
using IronFeud.Mech;

namespace IronFeud.Game;

/// <summary>
/// Scars on the armour: every hit stamps a decal onto the part it struck, riding that part's joint. Beams leave a
/// molten track that glows and cools over seconds (<see cref="HitMark.HeatAfter"/>), rounds leave holes, warheads
/// blast marks. A sweeping beam re-heats the mark under it instead of stacking new ones. Each mech keeps its newest
/// <see cref="PerMech"/> marks.
/// </summary>
public partial class HitMarks : Node
{
    public const int PerMech = 36;

    /// <summary>Emission energy of a white-hot mark; and how deep (m) a mark projects along the shot.</summary>
    [Export] public float GlowEnergy = 6f;
    [Export] public float Depth = 2.4f;

    private const int Variants = 3;

    private sealed class Mark
    {
        public Decal Node = null!;
        public MechSection Section;
        public MarkKind Kind;
        public float Heat, Age, Size;
    }

    private readonly Dictionary<MechNode, List<Mark>> _marks = new();
    private readonly Dictionary<(MarkKind, int), (ImageTexture Albedo, ImageTexture Emission)> _textures = new();
    private readonly DeterministicRng _rng = new(1717);

    private (ImageTexture Albedo, ImageTexture Emission) Texture(MarkKind kind)
    {
        var key = (kind, (int)(_rng.NextFloat() * Variants) % Variants);
        if (!_textures.TryGetValue(key, out var t)) _textures[key] = t = ProceduralTextures.Scar(kind, (uint)(31 * (int)kind + key.Item2 + 5));
        return t;
    }

    public void Add(MechNode mech, in HitMark hit)
    {
        if (!IsInstanceValid(mech)) return;
        if (!_marks.TryGetValue(mech, out var list)) _marks[mech] = list = new List<Mark>();
        Vector3 at = hit.Point.ToGodot();

        // A beam dwelling or sweeping slowly: keep the metal under it hot instead of stacking marks.
        if (hit.Heat > 0f)
            foreach (var m in list)
                if (m.Kind == hit.Kind && m.Section == hit.Section && m.Node.GlobalPosition.DistanceTo(at) < 0.4f * m.Size)
                {
                    m.Heat = Mathf.Max(HitMark.HeatAfter(m.Heat, m.Age), hit.Heat);
                    m.Age = 0f;
                    return;
                }

        Mark mark;
        if (list.Count >= PerMech)
        {
            mark = list[0];
            list.RemoveAt(0);
            mark.Node.GetParent().RemoveChild(mark.Node);
        }
        else
        {
            mark = new Mark
            {
                Node = new Decal { NormalFade = 0.35f, UpperFade = 0.1f, LowerFade = 0.1f, DistanceFadeEnabled = true, DistanceFadeBegin = 160f, DistanceFadeLength = 40f },
            };
        }
        var (albedo, emission) = Texture(hit.Kind);
        mark.Section = hit.Section;
        mark.Kind = hit.Kind;
        mark.Heat = hit.Heat;
        mark.Age = 0f;
        mark.Size = hit.Size;
        mark.Node.TextureAlbedo = albedo;
        mark.Node.TextureEmission = hit.Heat > 0f ? emission : null;
        mark.Node.EmissionEnergy = GlowEnergy * hit.Heat;
        mark.Node.Size = new Vector3(hit.Size, Depth, hit.Size);

        // The decal projects along its -Y: point that down the shot, with a random spin about it.
        Vector3 travel = hit.Travel.ToGodot();
        if (travel.LengthSquared() < 1e-6f) travel = (mech.Rig.Torso.GlobalPosition - at).Normalized();
        Vector3 y = -travel.Normalized();
        Vector3 x = y.Cross(Mathf.Abs(y.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized().Rotated(y, _rng.NextFloat() * Mathf.Tau);
        Joint(mech.Rig, hit.Section, at).AddChild(mark.Node);
        mark.Node.GlobalTransform = new Transform3D(new Basis(x, y, x.Cross(y)), at);
        list.Add(mark);
    }

    /// <summary>A lost arm takes its scars with it.</summary>
    public void OnDamaged(MechNode mech, in DamageReport r)
    {
        if (!r.SectionDestroyed || !_marks.TryGetValue(mech, out var list)) return;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var s = list[i].Section;
            bool gone = s is MechSection.ArmLeft or MechSection.ArmRight && (s == r.Applied || s == r.ArmLost);
            if (!gone) continue;
            list[i].Node.QueueFree();
            list.RemoveAt(i);
        }
    }

    /// <summary>The joint whose part the point lies on: the bone of the section nearest to it.</summary>
    private static Node3D Joint(MechRig rig, MechSection section, Vector3 at)
    {
        switch (section)
        {
            case MechSection.Cockpit: return rig.Head;
            case MechSection.ArmLeft or MechSection.ArmRight:
                var arm = rig.Arms[section == MechSection.ArmLeft ? 0 : 1];
                Vector3 shoulder = arm.Shoulder.GlobalPosition, elbow = arm.Elbow.GlobalPosition;
                // Past the elbow along the upper arm = the forearm.
                return (at - shoulder).Dot(elbow - shoulder) > (elbow - shoulder).LengthSquared() ? arm.Elbow : NearerBone(at, arm.Shoulder, elbow, arm.Elbow, elbow - arm.Elbow.GlobalBasis.Z);
            case MechSection.LegLeft or MechSection.LegRight:
                var leg = rig.Legs[section == MechSection.LegLeft ? 0 : 1];
                Node3D lower = leg.Hock ?? leg.Ankle;
                Node3D best = NearerBone(at, leg.Hip, leg.Knee.GlobalPosition, leg.Knee, lower.GlobalPosition);
                if (at.Y < leg.Ankle.GlobalPosition.Y) return leg.Ankle;
                if (leg.Hock != null && best == leg.Knee) best = NearerBone(at, leg.Knee, leg.Hock.GlobalPosition, leg.Hock, leg.Ankle.GlobalPosition);
                return best;
            default: return rig.Torso;
        }
    }

    private static Node3D NearerBone(Vector3 p, Node3D a, Vector3 aEnd, Node3D b, Vector3 bEnd) =>
        SegmentDistance(p, a.GlobalPosition, aEnd) <= SegmentDistance(p, b.GlobalPosition, bEnd) ? a : b;

    private static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.LengthSquared() < 1e-8f ? 0f : Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0f, 1f);
        return p.DistanceTo(a + ab * t);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        List<MechNode>? dead = null;
        foreach (var (mech, list) in _marks)
        {
            if (!IsInstanceValid(mech)) { (dead ??= new()).Add(mech); continue; }
            foreach (var m in list)
            {
                if (m.Heat <= 0f) continue;
                m.Age += dt;
                float heat = HitMark.HeatAfter(m.Heat, m.Age);
                if (heat < 0.01f) { m.Heat = 0f; m.Node.EmissionEnergy = 0f; m.Node.TextureEmission = null; }
                else m.Node.EmissionEnergy = GlowEnergy * heat;
            }
        }
        if (dead != null) foreach (var m in dead) _marks.Remove(m);
    }
}
